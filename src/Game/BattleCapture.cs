using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using HearthDb.Enums;

namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// Takes the boards off the table when a fight starts and asks the simulator for the odds. Built for Duos first:
	/// your board and your teammate's against both opponents'. A board that is not on the table yet is taken from the
	/// last time it was seen in a fight (and <see cref="PartnerNote"/> says how old it is). No UI here.
	/// </summary>
	public static class BattleCapture
	{
		/// <summary>One player's board as the simulator wants it.</summary>
		public class SideBoard
		{
			public int PlayerId;

			public string HeroCardId;

			public int Turn;

			public int Minions;

			public Dictionary<string, object> Info;
		}

		/// <summary>Last board seen per PLAYER_ID this game.</summary>
		private static readonly Dictionary<int, SideBoard> lastBoards = new Dictionary<int, SideBoard>();

		/// <summary>Odds of the current (or last) fight.</summary>
		public static SimResult Current { get; private set; }

		/// <summary>Raised on the UI thread when <see cref="Current"/> changes.</summary>
		public static event Action Updated;

		public static string PartnerNote { get; private set; }

		public static string TheirPartnerNote { get; private set; }

		/// <summary>
		/// Duos: your teammate's board (or yours) was not known, so it was simulated as empty. The real odds are then
		/// at least the shown win chance (an empty friendly board can only make things worse).
		/// </summary>
		public static bool PartnerUnknown { get; private set; }

		/// <summary>
		/// Duos: the other team's second board was not known (simulated as empty), so the real win chance is at most
		/// the shown one. This is how a "100%" can be lost.
		/// </summary>
		public static bool TheirPartnerUnknown { get; private set; }

		private static int currentFight;

		private static DateTime gameStart;

		private static int friendlyFighter;

		private static int enemyFighter;

		private static int pendingSide;

		private static DateTime pendingSince;

		private static int pendingCount;

		// Who fought first this fight, and who comes second on each side (Duos).
		private static int firstFriendly, firstEnemy, secondFriendly, secondEnemy;

		static BattleCapture()
		{
			GameTracker.CombatBoardsReady += OnCombatBoardsReady;
		}

		/// <summary>Hooks the fight-start event (the static constructor does it; this just makes sure it has run).</summary>
		public static void Init()
		{
		}

		/// <summary>Call every tick: forgets the last game's boards and follows Duos hand-offs.</summary>
		public static void Tick()
		{
			var game = Core.Game;
			if (game.StartTime != gameStart)
			{
				gameStart = game.StartTime;
				lastBoards.Clear();
				Current = null;
				PartnerNote = TheirPartnerNote = null;
				BGCompanion.MatchState.RestoreSim(gameStart);
			}
			if (game.IsBattlegroundsMatch && !game.IsInMenu && game.IsBattlegroundsCombatPhase && !GameTracker.CatchingUp)
			{
				WatchHandoff();
			}
		}

		/// <summary>The boards seen this game, for saving across a restart.</summary>
		public static List<(int PlayerId, string HeroCardId, int Turn, int Minions, string InfoJson)> Export()
		{
			return lastBoards.Values.Select(b =>
			{
				var sb = new StringBuilder();
				BGCompanion.Json.Write(sb, b.Info, 30);
				return (b.PlayerId, b.HeroCardId, b.Turn, b.Minions, sb.ToString());
			}).ToList();
		}

		public static void Import(IEnumerable<(int PlayerId, string HeroCardId, int Turn, int Minions, string InfoJson)> boards, SimResult odds, string partnerNote, string theirNote)
		{
			foreach (var b in boards)
			{
				if (BGCompanion.MiniJson.Parse(b.InfoJson) is Dictionary<string, object> info)
				{
					lastBoards[b.PlayerId] = new SideBoard { PlayerId = b.PlayerId, HeroCardId = b.HeroCardId, Turn = b.Turn, Minions = b.Minions, Info = info };
				}
			}
			if (odds != null)
			{
				Current = odds;
				PartnerNote = partnerNote;
				TheirPartnerNote = theirNote;
			}
		}

		private static List<Entity> LeaderboardHeroes()
		{
			return Core.Game.Entities.Values
				.Where(e => e.IsHero && e.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE) > 0 && e.GetTag(GameTag.PLAYER_ID) > 0)
				.GroupBy(e => e.GetTag(GameTag.PLAYER_ID))
				.Select(g => g.OrderByDescending(e => e.Id).First())
				.ToList();
		}


		internal static void OnCombatBoardsReady()
		{
			var game = Core.Game;
			if (!game.IsBattlegroundsMatch || !BGCompanion.Settings.Instance.showBattleSim)
			{
				return;
			}
			try
			{
				int turn = game.GetTurnNumber();
				var friendly = CaptureSide(game.Player.Id, true, turn);
				var enemy = CaptureSide(game.Opponent.Id, false, turn);
				if (friendly == null || enemy == null)
				{
					BGCompanion.Log.Tier7.Debug("battle sim: boards not readable at combat start");
					return;
				}
				friendlyFighter = firstFriendly = friendly.PlayerId;
				enemyFighter = firstEnemy = enemy.PlayerId;
				secondFriendly = secondEnemy = 0;
				pendingSide = 0;
				Remember(friendly);
				Remember(enemy);
				SideBoard partner = null;
				SideBoard theirPartner = null;
				PartnerNote = TheirPartnerNote = null;
				PartnerUnknown = TheirPartnerUnknown = false;
				if (game.IsBattlegroundsDuosMatch)
				{
					// The board fighting now is either yours or your teammate's; the other one comes next.
					int me = game.Player.Id;
					int mate = TeammateOf(me);
					int otherFriendly = friendly.PlayerId == me ? mate : me;
					partner = Known(otherFriendly, turn, out string pn, friendly.PlayerId == me ? "Teammate" : "You");
					PartnerNote = pn;
					// A board from an earlier turn has grown since: the odds are only a bound until it comes in.
					PartnerUnknown = partner == null || partner.Turn < turn;
					secondFriendly = otherFriendly;
					int theirs = TeammateOf(enemy.PlayerId);
					if (theirs <= 0)
					{
						theirs = (game.PlayerEntity?.GetTag(GameTag.NEXT_OPPONENT_TEAMMATE_PLAYER_ID) ?? 0);
					}
					theirPartner = Known(theirs, turn, out string tpn, "Their teammate");
					TheirPartnerNote = tpn;
					TheirPartnerUnknown = theirPartner == null || theirPartner.Turn < turn;
					secondEnemy = theirs;
				}
				Run(BattleJson(friendly, partner, enemy, theirPartner, turn), turn);
			}
			catch (Exception ex)
			{
				BGCompanion.Log.Tier7.Error("battle sim capture failed", ex);
			}
		}

		/// <summary>
		/// The most damage a hero can take in this fight, or 0 when there is no cap.
		/// Solo: turns 1-3 at most 5, turns 4-7 at most 10, from turn 8 at most 15, no cap once only four players are left.
		/// Duos: at most 15 until only two teams are left.
		/// </summary>
		public static int DamageCap(int turn)
		{
			var heroes = Core.Game.Entities.Values.Where(e => e.IsHero && e.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE) > 0).ToList();
			if (heroes.Count == 0)
			{
				return 0;
			}
			bool Dead(Entity h) => h.GetTag(GameTag.HEALTH) > 0 && h.GetTag(GameTag.HEALTH) + h.GetTag(GameTag.ARMOR) - h.GetTag(GameTag.DAMAGE) <= 0;
			// Players still in the game, by player id (teammates can share a leaderboard place).
			int alive = heroes.Where(h => !Dead(h)).Select(h => h.GetTag(GameTag.PLAYER_ID)).Where(id => id > 0).Distinct().Count();
			if (Core.Game.IsBattlegroundsDuosMatch)
			{
				return (alive + 1) / 2 > 2 ? 15 : 0;
			}
			if (alive <= 4)
			{
				return 0;
			}
			return turn <= 3 ? 5 : turn <= 7 ? 10 : 15;
		}

		/// <summary>The cap used for the odds on show (0 = none).</summary>
		public static int CurrentCap { get; private set; }

		private static int HeroHp(int controller)
		{
			Entity hero = FightingHero(controller);
			return hero == null ? int.MaxValue : hero.GetTag(GameTag.HEALTH) + hero.GetTag(GameTag.ARMOR) - hero.GetTag(GameTag.DAMAGE);
		}

		private static void Run(string json, int turn)
		{
			int fight = ++currentFight;
			Current = new SimResult();
			Updated?.Invoke();
			SaveForDebugging(turn, json);
			// The simulator does not know the damage cap: with it, a fight can only be lethal to a hero with
			// no more health than the cap.
			int cap = DamageCap(turn);
			CurrentCap = cap;
			int myHp = HeroHp(Core.Game.Player.Id);
			int theirHp = HeroHp(Core.Game.Opponent.Id);
			Simulator.Simulate(json, LobbyTribes.Seen, r =>
			{
				if (r != null && cap > 0)
				{
					if (theirHp > cap)
					{
						r.WinLethal = 0.0;
					}
					if (myHp > cap)
					{
						r.LossLethal = 0.0;
					}
					r.DamageWon = Math.Min(r.DamageWon, cap);
					r.DamageLost = Math.Min(r.DamageLost, cap);
					r.Capped = true;
				}
				if (fight == currentFight)
				{
					Current = r;
					Updated?.Invoke();
				}
			});
		}

		/// <summary>
		/// Duos: a board that was not known came into the fight. Simulate again from what is on the table now
		/// (survivors as they are, the new board, and whichever board is still to come).
		/// </summary>
		private static void Resimulate(int turn, int side, int pid)
		{
			var game = Core.Game;
			var friendly = CaptureSide(game.Player.Id, true, turn);
			var enemy = CaptureSide(game.Opponent.Id, false, turn);
			if (friendly == null || enemy == null)
			{
				return;
			}
			SideBoard partner = null;
			SideBoard theirPartner = null;
			bool friendlyLeft = friendlyFighter == firstFriendly && secondFriendly > 0;
			bool enemyLeft = enemyFighter == firstEnemy && secondEnemy > 0;
			if (friendlyLeft)
			{
				lastBoards.TryGetValue(secondFriendly, out partner);
			}
			if (enemyLeft)
			{
				lastBoards.TryGetValue(secondEnemy, out theirPartner);
			}
			PartnerUnknown = friendlyLeft && (partner == null || partner.Turn < turn);
			TheirPartnerUnknown = enemyLeft && (theirPartner == null || theirPartner.Turn < turn);
			string who = side == 1 ? "Your team's second board" : "Their second board";
			if (side == 1)
			{
				PartnerNote = who + " came in: odds updated";
			}
			else
			{
				TheirPartnerNote = who + " came in: odds updated";
			}
			BGCompanion.Log.Tier7.Info($"battle sim: {who.ToLowerInvariant()} (player {pid}) was not known, simulating again");
			Run(BattleJson(friendly, partner, enemy, theirPartner, turn), turn);
		}

		private static void Remember(SideBoard b)
		{
			if (b != null && b.PlayerId > 0)
			{
				lastBoards[b.PlayerId] = b;
			}
		}

		private static SideBoard Known(int pid, int turn, out string note, string who)
		{
			if (pid <= 0)
			{
				note = who + ": not known (counted as an empty board)";
				return null;
			}
			if (!lastBoards.TryGetValue(pid, out var b))
			{
				note = who + ": board not seen yet (counted as empty)";
				return null;
			}
			int ago = turn - b.Turn;
			note = who + ": board from " + (ago <= 0 ? "this turn" : ago == 1 ? "last turn" : $"{ago} turns ago") + (ago > 0 ? ", odds update when it comes in" : "");
			return b;
		}

		/// <summary>
		/// Duos: when a side's first board is beaten, the other teammate's board is put on the table. Remember it,
		/// so next turn's odds use the newest version of that board.
		/// </summary>
		public static void WatchHandoff()
		{
			var game = Core.Game;
			if (!game.IsBattlegroundsDuosMatch)
			{
				return;
			}
			int turn = game.GetTurnNumber();
			foreach (int side in new[] { 1, 2 })
			{
				int controller = side == 1 ? game.Player.Id : game.Opponent.Id;
				Entity hero = FightingHero(controller);
				int pid = hero == null ? 0 : PlayerIdOf(hero, side == 1);
				int was = side == 1 ? friendlyFighter : enemyFighter;
				if (pid <= 0 || pid == was)
				{
					continue;
				}
				int count = Minions(controller).Count;
				if (pendingSide != side || count != pendingCount)
				{
					pendingSide = side;
					pendingCount = count;
					pendingSince = DateTime.Now;
					continue;
				}
				// Same board for a moment: it has finished arriving.
				if ((DateTime.Now - pendingSince).TotalMilliseconds >= 300)
				{
					var b = CaptureSide(controller, side == 1, turn);
					if (b != null && b.PlayerId == pid)
					{
						Remember(b);
						BGCompanion.Log.Tier7.Debug($"battle sim: second board of the fight, player {pid}, {b.Minions} minions");
					}
					if (side == 1)
					{
						friendlyFighter = pid;
					}
					else
					{
						enemyFighter = pid;
					}
					pendingSide = 0;
					// The odds assumed this board was empty: work them out again now that it is on the table.
					if ((side == 1 && PartnerUnknown) || (side == 2 && TheirPartnerUnknown))
					{
						Resimulate(turn, side, pid);
					}
				}
			}
		}

		private static Entity FightingHero(int controller)
		{
			return Core.Game.Entities.Values
				.Where(e => e.IsHero && e.IsInPlay && e.Controller == controller && !(e.CardId ?? "").StartsWith("TB_BaconShopBob", StringComparison.Ordinal))
				.OrderByDescending(e => e.Id)
				.FirstOrDefault();
		}

		private static int PlayerIdOf(Entity hero, bool friendly)
		{
			int pid = hero.GetTag(GameTag.PLAYER_ID);
			if (pid <= 0 && friendly)
			{
				pid = Core.Game.Player.Id;
			}
			return pid;
		}

		private static List<Entity> Minions(int controller)
		{
			return Core.Game.Entities.Values
				.Where(e => e.IsMinion && e.IsInPlay && e.Controller == controller)
				.OrderBy(e => e.ZonePosition)
				.ToList();
		}

		private static int TeammateOf(int pid)
		{
			var game = Core.Game;
			if (pid <= 0)
			{
				return 0;
			}
			if (pid == game.Player.Id)
			{
				int t = game.PlayerEntity?.GetTag(GameTag.BACON_DUO_TEAMMATE_PLAYER_ID) ?? 0;
				if (t > 0)
				{
					return t;
				}
			}
			var heroes = LeaderboardHeroes();
			foreach (var h in heroes.Where(h => h.GetTag(GameTag.PLAYER_ID) == pid))
			{
				int t = h.GetTag(GameTag.BACON_DUO_TEAMMATE_PLAYER_ID);
				if (t > 0)
				{
					return t;
				}
			}
			// Teammates share a leaderboard place.
			var mine = heroes.FirstOrDefault(h => h.GetTag(GameTag.PLAYER_ID) == pid);
			if (mine != null)
			{
				int place = mine.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE);
				var other = heroes.FirstOrDefault(h => h.GetTag(GameTag.PLAYER_ID) != pid && h.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE) == place);
				if (other != null)
				{
					return other.GetTag(GameTag.PLAYER_ID);
				}
			}
			return 0;
		}

		private static SideBoard CaptureSide(int controller, bool friendly, int turn)
		{
			var game = Core.Game;
			if (controller <= 0)
			{
				return null;
			}
			Entity hero = FightingHero(controller);
			if (hero == null)
			{
				return null;
			}
			var all = game.Entities.Values.ToList();
			var minions = Minions(controller);
			var board = minions.Select(m => (object)MinionJson(m, all, friendly)).ToList();
			var heroPowers = all.Where(e => e.IsInPlay && e.Controller == controller && e.GetTag(GameTag.CARDTYPE) == (int)CardType.HERO_POWER)
				.OrderBy(e => e.Id)
				.Select(e => (object)new Dictionary<string, object>
				{
					["cardId"] = e.CardId ?? "",
					["entityId"] = e.Id,
					["used"] = e.GetTag(GameTag.EXHAUSTED) > 0,
					["info"] = 0,
					["info2"] = 0,
					["info3"] = 0,
					["info4"] = 0,
					["info5"] = 0,
					["info6"] = 0,
					["scoreValue1"] = 0,
					["scoreValue2"] = 0,
					["scoreValue3"] = 0,
					["locked"] = false
				}).ToList();
			var trinkets = all.Where(e => e.IsInPlay && e.Controller == controller && e.GetTag(GameTag.CARDTYPE) == (int)CardType.BATTLEGROUND_TRINKET)
				.OrderBy(e => e.Id)
				.Select(e => (object)new Dictionary<string, object>
				{
					["cardId"] = e.CardId ?? "",
					["entityId"] = e.Id,
					["scriptDataNum1"] = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1),
					["scriptDataNum6"] = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_6)
				}).ToList();
			var questRewards = all.Where(e => e.IsInPlay && e.Controller == controller && e.GetTag(GameTag.CARDTYPE) == (int)CardType.BATTLEGROUND_QUEST_REWARD)
				.Select(e => (object)(e.CardId ?? "")).ToList();
			Entity player = all.FirstOrDefault(e => e.IsPlayer && e.GetTag(GameTag.PLAYER_ID) == controller);
			int health = hero.GetTag(GameTag.HEALTH) + hero.GetTag(GameTag.ARMOR) - hero.GetTag(GameTag.DAMAGE);
			int tier = hero.GetTag(GameTag.PLAYER_TECH_LEVEL);
			int pid = PlayerIdOf(hero, friendly);
			if (tier <= 0)
			{
				tier = LeaderboardTag(pid, GameTag.PLAYER_TECH_LEVEL);
			}
			var info = new Dictionary<string, object>
			{
				["player"] = new Dictionary<string, object>
				{
					["tavernTier"] = Math.Max(1, tier),
					["hpLeft"] = Math.Max(1, health),
					["cardId"] = hero.CardId ?? "",
					["entityId"] = hero.Id,
					["friendly"] = friendly,
					["heroPowers"] = heroPowers,
					["questRewards"] = questRewards,
					["questRewardEntities"] = new List<object>(),
					["questEntities"] = new List<object>(),
					// Our own hand (the opponent's is hidden): Choral / Timewarped Mrrrglr take its stats, Diremuck
					// Forager summons from it, and so on. Only minions; their stats include every hand buff.
					["hand"] = friendly
						? all.Where(e => e.IsInHand && e.Controller == controller && e.GetTag(GameTag.CARDTYPE) == (int)CardType.MINION)
							.OrderBy(e => e.ZonePosition)
							.Select(e => (object)MinionJson(e, all, friendly, true))
							.ToList()
						: new List<object>(),
					["trinkets"] = trinkets,
					["secrets"] = new List<object>(),
					["globalInfo"] = GlobalInfo(player)
				},
				["board"] = board,
				["secrets"] = new List<object>()
			};
			return new SideBoard { PlayerId = pid, HeroCardId = hero.CardId, Turn = turn, Minions = minions.Count, Info = info };
		}

		private static int LeaderboardTag(int pid, GameTag tag)
		{
			var h = LeaderboardHeroes().FirstOrDefault(x => x.GetTag(GameTag.PLAYER_ID) == pid);
			return h?.GetTag(tag) ?? 0;
		}

		private static readonly string[] GlobalNames =
		{
			"EternalKnightsDeadThisGame", "TavernSpellsCastThisGame", "SpellsCastThisGame", "PiratesPlayedThisGame",
			"PiratesSummonedThisGame", "BeastsSummonedThisGame", "MagnetizedThisGame", "UndeadAttackBonus",
			"HauntedCarapaceAttackBonus", "HauntedCarapaceHealthBonus", "DeepBluesPlayed", "VolumizerAttackBuff",
			"VolumizerHealthBuff", "WhelpAttackBuff", "WhelpHealthBuff", "GoldrinnBuffAtk", "GoldrinnBuffHealth",
			"ChoralAttackBuff", "ChoralHealthBuff", "FrostlingBonus", "AstralAutomatonsSummonedThisGame",
			"BloodGemAttackBonus", "BloodGemHealthBonus", "BeetleAttackBuff", "BeetleHealthBuff", "ElementalAttackBuff",
			"ElementalHealthBuff", "TavernSpellHealthBuff", "TavernSpellAttackBuff", "BattlecriesTriggeredThisGame",
			"GoldSpentThisGame", "SanlaynScribesDeadThisGame", "FriendlyMinionsDeadLastCombat"
		};

		/// <summary>Game-long counters the simulator uses. The ones the log shows on the player are filled in, the rest are 0.</summary>
		private static Dictionary<string, object> GlobalInfo(Entity player)
		{
			var d = GlobalNames.ToDictionary(n => n, n => (object)0);
			if (player != null)
			{
				d["BloodGemAttackBonus"] = player.GetTag(GameTag.BACON_BLOODGEMBUFFATKVALUE);
				d["BloodGemHealthBonus"] = player.GetTag(GameTag.BACON_BLOODGEMBUFFHEALTHVALUE);
				d["ElementalAttackBuff"] = player.GetTag(GameTag.BACON_ELEMENTAL_BUFFATKVALUE);
				d["ElementalHealthBuff"] = player.GetTag(GameTag.BACON_ELEMENTAL_BUFFHEALTHVALUE);
				d["TavernSpellAttackBuff"] = player.GetTag(GameTag.TAVERN_SPELL_ATTACK_INCREASE);
				d["TavernSpellHealthBuff"] = player.GetTag(GameTag.TAVERN_SPELL_HEALTH_INCREASE);
				// "Spirit of the Beast" (Goldrinn / Elder Moonbeast): kept on a player enchantment.
				var beast = BGCompanion.CountersModule.SpiritOfTheBeast(player);
				d["GoldrinnBuffAtk"] = beast.Atk;
				d["GoldrinnBuffHealth"] = beast.Hp;
			}
			return d;
		}

		private static Dictionary<string, object> MinionJson(Entity m, List<Entity> all, bool friendly, bool inHand = false)
		{
			int T(GameTag t) => m.GetTag(t);
			// (Enchantments on a card in hand sit in the hand zone too.)
			var enchantments = all.Where(e => e.GetTag(GameTag.ATTACHED) == m.Id && (e.IsInPlay || inHand && e.IsInHand) && e.GetTag(GameTag.CARDTYPE) == (int)CardType.ENCHANTMENT)
				.OrderBy(e => e.Id)
				.Select(e => (object)new Dictionary<string, object>
				{
					["originEntityId"] = e.Id,
					["cardId"] = e.CardId ?? "",
					["tagScriptDataNum1"] = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1),
					["tagScriptDataNum2"] = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2),
					["timing"] = 0
				}).ToList();
			return new Dictionary<string, object>
			{
				["cardId"] = m.CardId ?? "",
				["entityId"] = m.Id,
				["attack"] = T(GameTag.ATK),
				["health"] = T(GameTag.HEALTH) - T(GameTag.DAMAGE),
				["maxHealth"] = T(GameTag.HEALTH),
				["divineShield"] = T(GameTag.DIVINE_SHIELD) == 1,
				["poisonous"] = T(GameTag.POISONOUS) == 1,
				["venomous"] = T(GameTag.VENOMOUS) == 1,
				["reborn"] = T(GameTag.REBORN) == 1,
				["taunt"] = T(GameTag.TAUNT) == 1,
				["stealth"] = T(GameTag.STEALTH) == 1,
				["windfury"] = T(GameTag.WINDFURY) == 1 || T(GameTag.MEGA_WINDFURY) == 1 || T(GameTag.WINDFURY) == 3,
				["scriptDataNum1"] = T(GameTag.TAG_SCRIPT_DATA_NUM_1),
				["scriptDataNum2"] = T(GameTag.TAG_SCRIPT_DATA_NUM_2),
				["scriptDataNum3"] = T(GameTag.TAG_SCRIPT_DATA_NUM_3),
				["scriptDataNum4"] = T(GameTag.TAG_SCRIPT_DATA_NUM_4),
				["scriptDataNum5"] = T(GameTag.TAG_SCRIPT_DATA_NUM_5),
				["scriptDataNum6"] = T(GameTag.TAG_SCRIPT_DATA_NUM_6),
				["locked"] = T(GameTag.UNPLAYABLE_VISUALS) == 1 || T(GameTag.LITERALLY_UNPLAYABLE) == 1,
				["friendly"] = friendly,
				["definitelyDead"] = false,
				["immuneWhenAttackCharges"] = 0,
				["tags"] = new Dictionary<string, object>(),
				["enchantments"] = enchantments
			};
		}

		private static string BattleJson(SideBoard player, SideBoard playerMate, SideBoard opponent, SideBoard opponentMate, int turn)
		{
			var anomalies = new List<object>();
			int anomalyDbf = Core.Game.GameEntity?.GetTag(GameTag.BACON_GLOBAL_ANOMALY_DBID) ?? 0;
			if (anomalyDbf > 0 && Database.GetCardFromDbfId(anomalyDbf, false) is Card anomaly)
			{
				anomalies.Add(anomaly.Id);
			}
			var battle = new Dictionary<string, object>
			{
				["playerBoard"] = Friendly(player.Info, true),
				["playerTeammateBoard"] = playerMate == null ? null : Friendly(playerMate.Info, true),
				["opponentBoard"] = Friendly(opponent.Info, false),
				["opponentTeammateBoard"] = opponentMate == null ? null : Friendly(opponentMate.Info, false),
				["options"] = new Dictionary<string, object>
				{
					["numberOfSimulations"] = Math.Max(500, BGCompanion.Settings.Instance.battleSimCount),
					["maxAcceptableDuration"] = 4000,
					["skipInfoLogs"] = true
				},
				["gameState"] = new Dictionary<string, object>
				{
					["currentTurn"] = turn,
					["anomalies"] = anomalies
				}
			};
			var sb = new StringBuilder();
			BGCompanion.Json.Write(sb, battle, 30);
			return sb.ToString();
		}

		/// <summary>A remembered board may have been taken on the other side of the table: set whose side it is now.</summary>
		private static Dictionary<string, object> Friendly(Dictionary<string, object> info, bool friendly)
		{
			var copy = new Dictionary<string, object>(info);
			var player = new Dictionary<string, object>((Dictionary<string, object>)info["player"]) { ["friendly"] = friendly };
			copy["player"] = player;
			copy["board"] = ((System.Collections.IEnumerable)info["board"]).Cast<object>().Select(o => (object)new Dictionary<string, object>((Dictionary<string, object>)o) { ["friendly"] = friendly }).ToList();
			return copy;
		}

		private static void SaveForDebugging(int turn, string json)
		{
			try
			{
				string dir = Path.Combine(SimRuntime.Folder, "battles");
				Directory.CreateDirectory(dir);
				foreach (var old in new DirectoryInfo(dir).GetFiles("*.json").OrderByDescending(f => f.Name).Skip(40))
				{
					old.Delete();
				}
				File.WriteAllText(Path.Combine(dir, $"{DateTime.Now:yyyyMMdd-HHmmss}-turn{turn}.json"), json);
				File.WriteAllText(Path.Combine(dir, $"{DateTime.Now:yyyyMMdd-HHmmss}-turn{turn}.entities.txt"), EntityReport());
			}
			catch
			{
			}
		}

		/// <summary>Everything on the table at fight start, to check the Duos board handling against real games.</summary>
		private static string EntityReport()
		{
			var game = Core.Game;
			var sb = new StringBuilder();
			sb.AppendLine($"me={game.Player.Id} opponentSide={game.Opponent.Id} duos={game.IsBattlegroundsDuosMatch} turn={game.GetTurnNumber()}");
			foreach (var p in game.Entities.Values.Where(e => e.IsPlayer))
			{
				sb.AppendLine($"player entity {p.Id}: PLAYER_ID={p.GetTag(GameTag.PLAYER_ID)} teammate={p.GetTag(GameTag.BACON_DUO_TEAMMATE_PLAYER_ID)} nextOpp={p.GetTag(GameTag.NEXT_OPPONENT_PLAYER_ID)} nextOppMate={p.GetTag(GameTag.NEXT_OPPONENT_TEAMMATE_PLAYER_ID)} fightsFirst={p.GetTag(GameTag.BACON_DUO_PLAYER_FIGHTS_FIRST_NEXT_COMBAT)}");
			}
			foreach (var e in game.Entities.Values.Where(e => (e.IsHero || e.IsMinion) && (e.IsInPlay || e.IsInSetAside || e.IsInHand && e.IsMinion)).OrderBy(e => e.Id))
			{
				sb.AppendLine($"{e.Id} {e.CardId} {(e.IsHero ? "hero" : "minion")} zone={e.Zone} ctrl={e.Controller} PLAYER_ID={e.GetTag(GameTag.PLAYER_ID)} place={e.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE)} teammate={e.GetTag(GameTag.BACON_DUO_TEAMMATE_PLAYER_ID)} fightsFirst={e.GetTag(GameTag.BACON_DUO_PLAYER_FIGHTS_FIRST_NEXT_COMBAT)} pos={e.ZonePosition} {e.Attack}/{e.Health}");
			}
			return sb.ToString();
		}

	}
}
