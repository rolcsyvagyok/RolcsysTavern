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

		/// <summary>Turn of the last fight whose first boards were read (hand-offs are only followed after that).</summary>
		private static int readyTurn;

		private static DateTime pendingSince;

		/// <summary>A fight whose boards could not be read at its start: read again until retryUntil.</summary>
		private static int retryTurn;

		private static DateTime retryUntil;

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
				seenSecrets.Clear();
				Current = null;
				PartnerNote = TheirPartnerNote = null;
				retryTurn = 0;
				BGCompanion.MatchState.RestoreSim(gameStart);
			}
			if (game.IsBattlegroundsMatch && !game.IsInMenu && game.IsBattlegroundsCombatPhase && !GameTracker.CatchingUp)
			{
				if (retryTurn == game.GetTurnNumber() && readyTurn != retryTurn && DateTime.Now < retryUntil)
				{
					OnCombatBoardsReady();
				}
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
					// Never leave last fight's odds and notes up as if they were this one's; Tick tries again briefly.
					if (retryTurn != turn)
					{
						BGCompanion.Log.Tier7.Debug("battle sim: boards not readable at combat start, trying again");
						retryTurn = turn;
						retryUntil = DateTime.Now.AddSeconds(2.0);
						Current = null;
						PartnerNote = TheirPartnerNote = null;
						PartnerUnknown = TheirPartnerUnknown = false;
					}
					return;
				}
				friendlyFighter = firstFriendly = friendly.PlayerId;
				readyTurn = turn;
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
			int alive = PlayersAlive();
			if (alive == 0)
			{
				return 0;
			}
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

		/// <summary>Players still in the game, by player id (teammates can share a leaderboard place); 0 = not known.</summary>
		private static int PlayersAlive()
		{
			bool Dead(Entity h) => h.GetTag(GameTag.HEALTH) > 0 && h.GetTag(GameTag.HEALTH) + h.GetTag(GameTag.ARMOR) - h.GetTag(GameTag.DAMAGE) <= 0;
			return Core.Game.Entities.Values.Where(e => e.IsHero && e.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE) > 0 && !Dead(e))
				.Select(h => h.GetTag(GameTag.PLAYER_ID)).Where(id => id > 0).Distinct().Count();
		}

		/// <summary>The cap used for the odds on show (0 = none).</summary>
		public static int CurrentCap { get; private set; }

		private static void Run(string json, int turn)
		{
			int fight = ++currentFight;
			Current = new SimResult();
			Updated?.Invoke();
			SaveForDebugging(turn, json);
			// The simulator applies the cap to each fight itself (options.applyDamageCap in BattleJson).
			int cap = DamageCap(turn);
			CurrentCap = cap;
			Simulator.Simulate(json, LobbyTribes.Seen, r =>
			{
				if (r != null && cap > 0)
				{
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
		/// Duos: a board that was not known came into the fight. Simulate the whole fight again from its start, each
		/// board as it was when it came in (as HDT does). Simulating from the survivors mid-fight gave live odds
		/// instead (95% win shown for a fight HDT put at 48%).
		/// </summary>
		private static void Resimulate(int turn, int side, int pid)
		{
			if (!lastBoards.TryGetValue(firstFriendly, out var friendly) || !lastBoards.TryGetValue(firstEnemy, out var enemy))
			{
				return;
			}
			SideBoard partner = null;
			SideBoard theirPartner = null;
			if (secondFriendly > 0)
			{
				lastBoards.TryGetValue(secondFriendly, out partner);
			}
			if (secondEnemy > 0)
			{
				lastBoards.TryGetValue(secondEnemy, out theirPartner);
			}
			PartnerUnknown = secondFriendly > 0 && (partner == null || partner.Turn < turn);
			TheirPartnerUnknown = secondEnemy > 0 && (theirPartner == null || theirPartner.Turn < turn);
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
		/// Called by the log reader when the game names a new fighter (BACON_CURRENT_COMBAT_PLAYER_ID). In Duos that
		/// is the moment the second board is on the table, secrets placed, before its first attack. The game logs a
		/// whole fight at once, so waiting for the board to settle (the old way) could find it already beaten: a turn
		/// 2 Akazamzarak board (1 minion, 2 secrets) was never read and the odds stayed at an empty-board "100%".
		/// </summary>
		internal static void OnFighterChanged()
		{
			var game = Core.Game;
			if (game == null || !game.IsBattlegroundsDuosMatch || !game.IsBattlegroundsCombatPhase || GameTracker.CatchingUp
				|| readyTurn != game.GetTurnNumber() || !BGCompanion.Settings.Instance.showBattleSim)
			{
				return;
			}
			try
			{
				WatchHandoff(true);
			}
			catch (Exception ex)
			{
				BGCompanion.Log.Tier7.Debug("battle sim: hand-off not read: " + ex.Message);
			}
		}

		/// <summary>
		/// Duos: when a side's first board is beaten, the other teammate's board is put on the table. Remember it,
		/// so next turn's odds use the newest version of that board.
		/// </summary>
		public static void WatchHandoff(bool now = false)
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
				if (!now && (pendingSide != side || count != pendingCount))
				{
					pendingSide = side;
					pendingCount = count;
					pendingSince = DateTime.Now;
					continue;
				}
				// Same board for a moment: it has finished arriving (or the game just said it is the fighter now).
				if (now || (DateTime.Now - pendingSince).TotalMilliseconds >= 300)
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
				.Select(e => (object)HeroPowerJson(e, all, friendly)).ToList();
			var trinkets = all.Where(e => e.IsInPlay && e.Controller == controller && e.GetTag(GameTag.CARDTYPE) == (int)CardType.BATTLEGROUND_TRINKET)
				// In the order the game shows them (script data 6), as Firestone sends them.
				.OrderBy(e => e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_6)).ThenBy(e => e.Id)
				.Select(e => (object)new Dictionary<string, object>
				{
					["cardId"] = e.CardId ?? "",
					["entityId"] = e.Id,
					["scriptDataNum1"] = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1),
					["scriptDataNum2"] = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2),
					["scriptDataNum6"] = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_6)
				}).ToList();
			var rewardEntities = all.Where(e => e.IsInPlay && e.Controller == controller && e.GetTag(GameTag.CARDTYPE) == (int)CardType.BATTLEGROUND_QUEST_REWARD)
				.OrderBy(e => e.Id).ToList();
			var questRewards = rewardEntities.Select(e => (object)(e.CardId ?? "")).ToList();
			// Quest rewards with their counter (script data 1), and quests still in progress (they can finish mid-fight).
			var questRewardEntities = rewardEntities.Select(e => (object)new Dictionary<string, object>
			{
				["cardId"] = e.CardId ?? "",
				["entityId"] = e.Id,
				["scriptDataNum1"] = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1)
			}).ToList();
			var inSecretZone = all.Where(e => e.Controller == controller && e.GetTag(GameTag.ZONE) == (int)Zone.SECRET).OrderBy(e => e.Id).ToList();
			var questEntities = inSecretZone.Where(e => e.GetTag(GameTag.QUEST) == 1 && e.GetTag(GameTag.CARDTYPE) == (int)CardType.SPELL)
				.Select(e => (object)new Dictionary<string, object>
				{
					["CardId"] = e.CardId ?? "",
					["RewardDbfId"] = e.GetTag(GameTag.QUEST_REWARD_DATABASE_ID),
					["ProgressCurrent"] = e.GetTag(GameTag.QUEST_PROGRESS),
					["ProgressTotal"] = e.GetTag(GameTag.QUEST_PROGRESS_TOTAL)
				}).ToList();
			Entity player = all.FirstOrDefault(e => e.IsPlayer && e.GetTag(GameTag.PLAYER_ID) == controller);
			int health = hero.GetTag(GameTag.HEALTH) + hero.GetTag(GameTag.ARMOR) - hero.GetTag(GameTag.DAMAGE);
			int tier = hero.GetTag(GameTag.PLAYER_TECH_LEVEL);
			int pid = PlayerIdOf(hero, friendly);
			// Secrets on the table now, plus those placed earlier in this fight (they are in play only while the
			// fight is being logged: used up before the board is read, as Akazamzarak's were in a lost "100%").
			var secrets = SecretsJson(inSecretZone.Where(e => e.GetTag(GameTag.QUEST) != 1 && !string.IsNullOrEmpty(e.CardId)).ToList(), player);
			if (seenSecrets.TryGetValue(pid, out var seen) && seen.Turn == turn)
			{
				var have = new HashSet<int>(secrets.Select(s => (int)((Dictionary<string, object>)s)["entityId"]));
				bool hasDeity = secrets.Any(s => (string)((Dictionary<string, object>)s)["cardId"] == SecretDeity);
				secrets.AddRange(seen.Secrets.Where(s => !have.Contains((int)((Dictionary<string, object>)s)["entityId"])
					&& !(hasDeity && (string)((Dictionary<string, object>)s)["cardId"] == SecretDeity)));
			}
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
					["questRewardEntities"] = questRewardEntities,
					["questEntities"] = questEntities,
					// Our own hand (the opponent's is hidden): Choral / Timewarped Mrrrglr take its stats, Diremuck
					// Forager summons from it, and so on. Only minions; their stats include every hand buff.
					["hand"] = friendly
						? all.Where(e => e.IsInHand && e.Controller == controller && e.GetTag(GameTag.CARDTYPE) == (int)CardType.MINION)
							.OrderBy(e => e.ZonePosition)
							.Select(e => (object)MinionJson(e, all, friendly, true))
							.ToList()
						: new List<object>(),
					["trinkets"] = trinkets,
					["secrets"] = secrets,
					["globalInfo"] = GlobalInfo(player, minions)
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

		/// <summary>
		/// Player enchantments → the simulator's globalInfo fields (script data 1 → first field, 2 → second).
		/// Checked in the owner's logs: Undead (3, 6, 9... = the Undead Attack bonus) and Astral Automaton (count).
		/// The others follow the same pattern (Firestone reads them the same way).
		/// </summary>
		private static readonly (string[] Ids, string Atk, string Hp)[] PlayerEnchantFields =
		{
			(new[] { "BG25_011pe" }, "UndeadAttackBonus", null),
			(new[] { "BG25_008pe", "BG36_MagicItem_216pe" }, "EternalKnightsDeadThisGame", null),
			(new[] { "BG31_808pe" }, "BeetleAttackBuff", "BeetleHealthBuff"),
			// Volumizer and Frostling: older games kept these on enchantments; the player tags below win when set.
			(new[] { "BG34_170pe" }, "VolumizerAttackBuff", "VolumizerHealthBuff"),
			(new[] { "BG34_402pe" }, "WhelpAttackBuff", "WhelpHealthBuff"),
			(new[] { "BG_TTN_401pe" }, "AstralAutomatonsSummonedThisGame", null),
			(new[] { "BG26_537pe" }, "FrostlingBonus", null),
			(new[] { "BG33_112pe" }, "HauntedCarapaceAttackBonus", "HauntedCarapaceHealthBonus"),
			(new[] { "BGDUO31_208pe" }, "SanlaynScribesDeadThisGame", null),
			(new[] { "BG26_502pe" }, "DeepBluesPlayed", null),
		};

		/// <summary>Script data 1/2 of the player's enchantment with one of these card ids (the live one if there are several).</summary>
		private static (int Num1, int Num2) PlayerEnchant(Entity player, string[] ids)
		{
			try
			{
				var mine = Core.Game.Entities.Values.Where(e => ids.Contains(e.CardId) && e.GetTag(GameTag.ATTACHED) == player.Id).ToList();
				if (mine.Count == 0)
				{
					return (0, 0);
				}
				var live = mine.Where(e => e.IsInPlay).ToList();
				var from = live.Count > 0 ? live : mine;
				return (from.Max(e => e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1)), from.Max(e => e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2)));
			}
			catch (InvalidOperationException)
			{
				return (0, 0);
			}
		}

		/// <summary>Player tag: cards discarded this game (no name in HearthDb yet).</summary>
		private const int CardsDiscardedTag = 4898;

		// Player tags with no HearthDb name yet (numbers from Firestone's tag list, hs-reference-data game-tags.ts).
		private const int PiratesPlayedTag = 2358, FriendlyDiedLastTurnTag = 2717, ElementalsPlayedTag = 2878, TavernSpellsPlayedTag = 3088,
			MagnetizedTag = 3670, PiratesSummonedTag = 3685, BattlecriesTriggeredTag = 3873, BeastsSummonedTag = 3962, BaconGoldSpentTag = 4212,
			VolumizerAttackTag = 4468, VolumizerHealthTag = 4469, SpellsPlayedThisTurnTag = 3491, DeathrattlesTriggeredTag = 4639,
			MrrgltonsPlayedTag = 4652, BackToBackCastTag = 4665, GoldenPlayedTag = 4799, TastyLobsterTag = 4803;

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
		private static Dictionary<string, object> GlobalInfo(Entity player, List<Entity> board)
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
				// "Spirit of the Beast" (Timewarped Goldrinn / Elder Moonbeast): kept on a player enchantment (added
				// to Goldrinn's own one further down).
				var beast = BGCompanion.CountersModule.SpiritOfTheBeast(player);
				// Aberrations: cards discarded this game (player tag 4898, +1 per discard; seen in the owner's Power.log,
				// it reached 31). Tainted Tormentor (+3 Attack x (1 + discards) per summoned Aberration), Timewarped
				// Converter and Parasitic Fleshling scale with it; it was 0, so the odds underrated those boards.
				d["CardsDiscardedThisGame"] = player.GetTag((GameTag)CardsDiscardedTag);
				// Growing Ooze: the next discard's buff (+2/+1 more per one discarded). Left out before the first
				// discard: the sim then reads it from the Growing Oozes in hand.
				var ooze = BGCompanion.CountersModule.GrowingOoze(Core.Game, player);
				if (ooze.Discarded > 0)
				{
					d["GrowingOozeAttackBuff"] = 2 * (ooze.Discarded + 1);
					d["GrowingOozeHealthBuff"] = ooze.Discarded + 1;
				}
				// Spells cast this game (Faceless Converter, Spellbound Soul, Abyssal Bruiser... scale with it). In
				// Battlegrounds every spell is a tavern spell.
				int spells = player.GetTag(GameTag.NUM_SPELLS_PLAYED_THIS_GAME);
				d["SpellsCastThisGame"] = spells;
				d["TavernSpellsCastThisGame"] = spells;
				// Pirate buffs give extra stats, like the Elemental ones above (Shore Marauder...).
				d["PirateAttackBuff"] = player.GetTag(GameTag.BACON_PIRATE_BUFFATKVALUE);
				d["PirateHealthBuff"] = player.GetTag(GameTag.BACON_PIRATE_BUFFHEALTHVALUE);
				// Gold spent this game (Malorne), the Battlegrounds count (the general "resources spent" tag is not it).
				d["GoldSpentThisGame"] = player.GetTag((GameTag)BaconGoldSpentTag);
				// Tavern spells, kept apart from all spells.
				int tavernSpells = player.GetTag((GameTag)TavernSpellsPlayedTag);
				if (tavernSpells > 0)
				{
					d["TavernSpellsCastThisGame"] = tavernSpells;
				}
				// Rarer game-long counters the game keeps as player tags (numbers from Firestone's tag list; HearthDb
				// has no names for them yet).
				d["PiratesPlayedThisGame"] = player.GetTag((GameTag)PiratesPlayedTag);
				d["PiratesSummonedThisGame"] = player.GetTag((GameTag)PiratesSummonedTag);
				d["BeastsSummonedThisGame"] = player.GetTag((GameTag)BeastsSummonedTag);
				d["MagnetizedThisGame"] = player.GetTag((GameTag)MagnetizedTag);
				d["BattlecriesTriggeredThisGame"] = player.GetTag((GameTag)BattlecriesTriggeredTag);
				d["FriendlyMinionsDeadLastCombat"] = player.GetTag((GameTag)FriendlyDiedLastTurnTag);
				d["DeathrattlesTriggeredThisGame"] = player.GetTag((GameTag)DeathrattlesTriggeredTag);
				d["GoldenMinionsPlayedThisGame"] = player.GetTag((GameTag)GoldenPlayedTag);
				d["MrrgltonsPlayedThisGame"] = player.GetTag((GameTag)MrrgltonsPlayedTag);
				d["BackToBackCastThisGame"] = player.GetTag((GameTag)BackToBackCastTag);
				d["TastyLobstersBuff"] = player.GetTag((GameTag)TastyLobsterTag);
				// This turn's plays (the fight closes the turn, so they are still set when it starts).
				d["TavernSpellsCastThisTurn"] = player.GetTag((GameTag)SpellsPlayedThisTurnTag);
				d["CardsPlayedThisTurn"] = player.GetTag(GameTag.NUM_CARDS_PLAYED_THIS_TURN);
				// Game-long counters the game keeps on player enchantments ("... Player Enchant"), script data 1/2.
				// All of them were 0 before 2.6.35: minions these summon in combat (Undead, Beetles, Whelps...) came
				// out without their bonus.
				foreach (var (ids, atk, hp) in PlayerEnchantFields)
				{
					var v = PlayerEnchant(player, ids);
					if (v.Num1 > 0 || v.Num2 > 0)
					{
						d[atk] = v.Num1;
						if (hp != null)
						{
							d[hp] = v.Num2;
						}
					}
				}
				// Player tags that replaced older enchantments: they win when set.
				int frost = player.GetTag((GameTag)ElementalsPlayedTag);
				if (frost > 0)
				{
					d["FrostlingBonus"] = frost;
				}
				int volAtk = player.GetTag((GameTag)VolumizerAttackTag), volHp = player.GetTag((GameTag)VolumizerHealthTag);
				if (volAtk > 0 || volHp > 0)
				{
					d["VolumizerAttackBuff"] = volAtk;
					d["VolumizerHealthBuff"] = volHp;
				}
				// Goldrinn's own player enchant (the Timewarped one is in SpiritOfTheBeast above): both add up.
				var goldrinn = PlayerEnchant(player, new[] { "BGS_018pe" });
				d["GoldrinnBuffAtk"] = beast.Atk + goldrinn.Num1;
				d["GoldrinnBuffHealth"] = beast.Hp + goldrinn.Num2;
				// Choral Mrrrglr: its chorus enchantment on a board minion holds the stats it took from the hand
				// (doubled on a golden Choral, so halved back).
				var boardIds = new HashSet<int>(board.Select(m => m.Id));
				var chorus = Core.Game.Entities.Values.FirstOrDefault(e => e.CardId == "BG26_354e" && boardIds.Contains(e.GetTag(GameTag.ATTACHED)));
				if (chorus != null)
				{
					var source = Core.Game.Entities.TryGetValue(chorus.GetTag(GameTag.CREATOR), out var c) ? c : null;
					int div = source != null && source.GetTag(GameTag.PREMIUM) == 1 ? 2 : 1;
					d["ChoralAttackBuff"] = chorus.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1) / div;
					d["ChoralHealthBuff"] = chorus.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2) / div;
				}
			}
			return d;
		}

		private const string SecretDeity = "BG_OldGod";

		/// <summary>Secrets placed this fight, by the PLAYER_ID they belong to (with the turn they were seen).</summary>
		private static readonly Dictionary<int, (int Turn, List<object> Secrets)> seenSecrets = new Dictionary<int, (int, List<object>)>();

		/// <summary>
		/// Called by the log reader when an entity moves into the secret zone. A fight's copy of a player is built as
		/// its hero, hero power, then secrets, all made by the same creator: the nearest hero before the secret with
		/// that creator says whose secret it is. Kept for the turn, so the capture has it even once it is used up.
		/// </summary>
		internal static void OnSecretPlaced(Entity e)
		{
			try
			{
				var game = Core.Game;
				if (game == null || !game.IsBattlegroundsMatch || string.IsNullOrEmpty(e.CardId)
					|| e.GetTag(GameTag.QUEST) == 1 || e.GetTag(GameTag.CARDTYPE) != (int)CardType.SPELL)
				{
					return;
				}
				int creator = e.GetTag(GameTag.CREATOR);
				var owner = game.Entities.Values
					.Where(h => h.IsHero && h.Id < e.Id && h.GetTag(GameTag.PLAYER_ID) > 0 && (creator <= 0 || h.GetTag(GameTag.CREATOR) == creator))
					.OrderByDescending(h => h.Id).FirstOrDefault();
				int pid = owner?.GetTag(GameTag.PLAYER_ID) ?? 0;
				if (pid <= 0)
				{
					return;
				}
				int turn = game.GetTurnNumber();
				if (!seenSecrets.TryGetValue(pid, out var seen) || seen.Turn != turn)
				{
					seen = (turn, new List<object>());
					seenSecrets[pid] = seen;
				}
				var player = game.Entities.Values.FirstOrDefault(p => p.IsPlayer && p.GetTag(GameTag.PLAYER_ID) == e.GetTag(GameTag.CONTROLLER));
				seen.Secrets.RemoveAll(s => (int)((Dictionary<string, object>)s)["entityId"] == e.Id);
				seen.Secrets.AddRange(SecretsJson(new List<Entity> { e }, player));
				BGCompanion.Log.Tier7.Debug($"battle sim: secret {e.CardId} for player {pid}");
			}
			catch (Exception ex)
			{
				BGCompanion.Log.Tier7.Debug("battle sim: secret not read: " + ex.Message);
			}
		}

		/// <summary>
		/// The player's secrets for the simulator; this season that is the "Secret Deity" every player has. Its script
		/// data 1 counts down the Aberration deaths left before the deity wakes mid-fight (4 → 0, back to full in the
		/// shop). The deity's stored stats are on the player (BACON_OLD_GOD_ATTACK/HEALTH) and which deity it is on the
		/// game entity (BACON_GLOBAL_OLD_GOD_DBID); the simulator reads them from the secret, so they go there. Only the
		/// newest secret of each card (old fight copies can linger). Before 2.6.36 no secrets were sent: no deity ever woke.
		/// </summary>
		private static List<object> SecretsJson(List<Entity> secrets, Entity player)
		{
			int dbf = Core.Game.GameEntity?.GetTag(GameTag.BACON_GLOBAL_OLD_GOD_DBID) ?? 0;
			return secrets.GroupBy(e => e.CardId).Select(g => g.OrderBy(e => e.Id).Last()).OrderBy(e => e.Id)
				.Select(e =>
				{
					var tags = new Dictionary<string, object>();
					int sd2 = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2), sd3 = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_3), sd6 = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_6);
					if (e.CardId == SecretDeity)
					{
						int atk = player?.GetTag(GameTag.BACON_OLD_GOD_ATTACK) ?? 0, hp = player?.GetTag(GameTag.BACON_OLD_GOD_HEALTH) ?? 0;
						if (atk > 0 || hp > 0)
						{
							sd2 = atk;
							sd3 = hp;
							tags[((int)GameTag.BACON_OLD_GOD_ATTACK).ToString()] = atk;
							tags[((int)GameTag.BACON_OLD_GOD_HEALTH).ToString()] = hp;
						}
						if (dbf > 0)
						{
							sd6 = dbf;
							tags[((int)GameTag.BACON_GLOBAL_OLD_GOD_DBID).ToString()] = dbf;
						}
					}
					return (object)new Dictionary<string, object>
					{
						["entityId"] = e.Id,
						["cardId"] = e.CardId,
						["triggered"] = false,
						["scriptDataNum1"] = e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1),
						["scriptDataNum2"] = sd2,
						["scriptDataNum3"] = sd3,
						["scriptDataNum6"] = sd6,
						["tags"] = tags
					};
				}).ToList();
		}

		private const string EmbraceYourRage ="TB_BaconShop_HP_103", RebornRites = "TB_BaconShop_HP_024", LockAndLoad = "BG22_HERO_000p_Alt";

		/// <summary>
		/// A hero power for the simulator, read the way Firestone reads it: used = activated this turn, info..info6 =
		/// its script data, score values and the lock. Before 2.6.35 all of these were 0, so hero powers that act in
		/// combat (Embrace Your Rage, Reborn Rites, Lock and Load, and the ones counting in script data) did nothing.
		/// Three keep their target elsewhere: Embrace Your Rage (the minion it made → card id), Reborn Rites (its
		/// target → entity id) and Lock and Load (the minion it made → the whole minion).
		/// </summary>
		private static Dictionary<string, object> HeroPowerJson(Entity hp, List<Entity> all, bool friendly)
		{
			int T(GameTag t) => hp.GetTag(t);
			bool used = T(GameTag.BACON_HERO_POWER_ACTIVATED) == 1;
			object info = T(GameTag.TAG_SCRIPT_DATA_NUM_1);
			if (used && (hp.CardId == EmbraceYourRage || hp.CardId == LockAndLoad))
			{
				var made = all.Where(e => e.GetTag(GameTag.CREATOR) == hp.Id && e.GetTag(GameTag.CARDTYPE) == (int)CardType.MINION)
					.OrderBy(e => e.Id).LastOrDefault();
				if (made != null && !string.IsNullOrEmpty(made.CardId))
				{
					info = hp.CardId == EmbraceYourRage ? made.CardId : (object)MinionJson(made, all, friendly, made.IsInHand);
				}
			}
			else if (used && hp.CardId == RebornRites && (int)info <= 0 && T(GameTag.CARD_TARGET) > 0)
			{
				info = T(GameTag.CARD_TARGET);
			}
			return new Dictionary<string, object>
			{
				["cardId"] = hp.CardId ?? "",
				["entityId"] = hp.Id,
				["used"] = used,
				["info"] = info,
				["info2"] = T(GameTag.TAG_SCRIPT_DATA_NUM_2),
				["info3"] = T(GameTag.TAG_SCRIPT_DATA_NUM_3),
				["info4"] = T(GameTag.TAG_SCRIPT_DATA_NUM_4),
				["info5"] = T(GameTag.TAG_SCRIPT_DATA_NUM_5),
				["info6"] = T(GameTag.TAG_SCRIPT_DATA_NUM_6),
				["scoreValue1"] = T(GameTag.SCORE_VALUE_1),
				["scoreValue2"] = T(GameTag.SCORE_VALUE_2),
				["scoreValue3"] = T(GameTag.SCORE_VALUE_3),
				["locked"] = T(GameTag.LOCK_VISUAL)
			};
		}

		/// <summary>
		/// A minion's enchantments, magnetics stacked on magnetics included. A Magnetic minion leaves a MAGNETIC
		/// enchantment on its target whose CREATOR is the magnetic minion; anything magnetized onto that minion
		/// earlier stays attached to it (now off the board), so its effects (Deathrattles, Divine Shield...) were
		/// lost. Followed recursively like Firestone does, skipping ones the game already copied onto the target.
		/// </summary>
		private static List<Entity> EnchantmentsOf(Entity m, List<Entity> all, bool inHand)
		{
			bool IsEnchant(Entity e) => e.GetTag(GameTag.CARDTYPE) == (int)CardType.ENCHANTMENT;
			var result = all.Where(e => e.GetTag(GameTag.ATTACHED) == m.Id && (e.IsInPlay || inHand && e.IsInHand) && IsEnchant(e))
				.OrderBy(e => e.Id).ToList();
			var seen = new HashSet<int>(result.Select(e => e.Id));
			foreach (var e in result)
			{
				int copied = e.GetTag(GameTag.COPIED_FROM_ENTITY_ID);
				if (copied > 0)
				{
					seen.Add(copied);
				}
			}
			var visited = new HashSet<int> { m.Id };
			var queue = new Queue<Entity>(result.Where(e => e.GetTag(GameTag.MAGNETIC) == 1));
			while (queue.Count > 0)
			{
				int creator = queue.Dequeue().GetTag(GameTag.CREATOR);
				if (creator <= 0 || !visited.Add(creator))
				{
					continue;
				}
				foreach (var sub in all.Where(e => e.GetTag(GameTag.ATTACHED) == creator && IsEnchant(e) && e.GetTag(GameTag.MAGNETIC) == 1
					&& e.GetTag(GameTag.ZONE) != (int)Zone.REMOVEDFROMGAME).OrderBy(e => e.Id))
				{
					// Already on the target (the same entity, or a copy the game made of it)?
					if (!seen.Add(sub.Id) || result.Any(r => r.CardId == sub.CardId && r.GetTag(GameTag.CREATOR) == sub.GetTag(GameTag.CREATOR)))
					{
						continue;
					}
					result.Add(sub);
					queue.Enqueue(sub);
				}
			}
			return result;
		}

		private static Dictionary<string, object> MinionJson(Entity m, List<Entity> all, bool friendly, bool inHand = false)
		{
			int T(GameTag t) => m.GetTag(t);
			// (Enchantments on a card in hand sit in the hand zone too.)
			var enchantments = EnchantmentsOf(m, all, inHand)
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
					["skipInfoLogs"] = true,
					// Caps each simulated fight's damage (same rule as DamageCap), so averages and lethal odds are right.
					["applyDamageCap"] = true
				},
				["gameState"] = new Dictionary<string, object>
				{
					["currentTurn"] = turn,
					["anomalies"] = anomalies
				}
			};
			int alive = PlayersAlive();
			if (alive > 0)
			{
				((Dictionary<string, object>)battle["gameState"])["numberOfPlayersAlive"] = alive;
			}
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
				// each fight leaves a .json and an .entities.txt: keep the newest 40 of each
				foreach (string pattern in new[] { "*.json", "*.entities.txt" })
				{
					foreach (var old in new DirectoryInfo(dir).GetFiles(pattern).OrderByDescending(f => f.Name).Skip(40))
					{
						old.Delete();
					}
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
