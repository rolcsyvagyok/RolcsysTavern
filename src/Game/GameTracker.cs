using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using BGCompanion;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Enums;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;

namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// Turns Power.log lines into the game state the overlay reads (Core.Game): entities and their tags,
	/// who the local player is, the game mode, the turn, combat phase, and the end of the game.
	/// Runs on the UI thread, from the overlay's timer.
	/// </summary>
	public class GameTracker
	{
		// Game events come from PowerTaskList, which Hearthstone writes as it shows them on screen (a combat takes
		// seconds there); GameState writes the same events up to 20 s earlier, all at once. Game info (names, type)
		// only comes from GameState.
		private static readonly Regex LineRx = new Regex(@"^D (?<time>[\d:.]+) (?<src>GameState|PowerTaskList)\.(?<kind>DebugPrintPower|DebugPrintGame)\(\) - (?<body>.*)$", RegexOptions.Compiled);

		private static readonly Regex GameEntityRx = new Regex(@"^GameEntity EntityID=(?<id>\d+)", RegexOptions.Compiled);

		private static readonly Regex PlayerRx = new Regex(@"^Player EntityID=(?<id>\d+) PlayerID=(?<pid>\d+) GameAccountId=\[hi=(?<hi>\d+) lo=(?<lo>\d+)\]", RegexOptions.Compiled);

		private static readonly Regex FullEntityRx = new Regex(@"^FULL_ENTITY - (?:Creating ID=(?<id>\d+)|Updating (?<ent>.+?)) CardID=(?<card>\S*)", RegexOptions.Compiled);

		private static readonly Regex ShowEntityRx = new Regex(@"^(?<kind>SHOW_ENTITY|CHANGE_ENTITY) - Updating Entity=(?<ent>.+?) CardID=(?<card>\S*)", RegexOptions.Compiled);

		private static readonly Regex HideEntityRx = new Regex(@"^HIDE_ENTITY - Entity=(?<ent>.+?) tag=(?<tag>\S+) value=(?<value>\S+)", RegexOptions.Compiled);

		private static readonly Regex TagChangeRx = new Regex(@"^TAG_CHANGE Entity=(?<ent>.+?) tag=(?<tag>\S+) value=(?<value>\S+)", RegexOptions.Compiled);

		private static readonly Regex TagRx = new Regex(@"^tag=(?<tag>\S+) value=(?<value>\S+)", RegexOptions.Compiled);

		private static readonly Regex EntityIdRx = new Regex(@"\bid=(?<id>\d+)", RegexOptions.Compiled);

		private static readonly Regex PlayerNameRx = new Regex(@"^PlayerID=(?<pid>\d+), PlayerName=(?<name>.+)$", RegexOptions.Compiled);

		private static readonly Regex GameTypeRx = new Regex(@"^GameType=(?<type>\S+)", RegexOptions.Compiled);

		private static readonly Dictionary<GameTag, System.Type> TagEnums = new Dictionary<GameTag, System.Type>
		{
			{ GameTag.ZONE, typeof(Zone) },
			{ GameTag.CARDTYPE, typeof(CardType) },
			{ GameTag.STEP, typeof(Step) },
			{ GameTag.NEXT_STEP, typeof(Step) },
			{ GameTag.STATE, typeof(State) },
			{ GameTag.PLAYSTATE, typeof(PlayState) },
			{ GameTag.MULLIGAN_STATE, typeof(Mulligan) },
			{ GameTag.CLASS, typeof(CardClass) },
			{ GameTag.FACTION, typeof(Faction) },
			{ GameTag.RARITY, typeof(Rarity) },
			{ GameTag.CARDRACE, typeof(Race) },
			{ GameTag.CARD_SET, typeof(CardSet) }
		};

		private static readonly System.Type[] FallbackEnums = { typeof(Zone), typeof(CardType), typeof(Step), typeof(State), typeof(PlayState), typeof(Mulligan), typeof(Race), typeof(CardClass), typeof(Rarity), typeof(Faction), typeof(CardSet) };

		private readonly PowerLogReader reader;

		private readonly PowerLogReader screens;

		private static readonly Regex SceneRx = new Regex(@"currMode=(?<mode>[A-Z_]+)", RegexOptions.Compiled);

		private readonly Dictionary<string, int> playerNameToEntity = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

		private readonly Dictionary<int, string> playerIdToName = new Dictionary<int, string>();

		private readonly Dictionary<int, (long hi, long lo)> accounts = new Dictionary<int, (long, long)>();

		private Entity current;

		private GameType pendingType = GameType.GT_UNKNOWN;

		private DateTime lastLineTime = DateTime.MinValue;

		private DateTime gameOverAt = DateTime.MinValue;

		private bool gameOver;

		private bool liveGame;

		/// <summary>
		/// Opponents' names by PLAYER_ID, learned in fights: Bob's side of the board takes the current opponent's
		/// BattleTag ("TAG_CHANGE Entity=Name tag=BACON_CURRENT_COMBAT_PLAYER_ID value=8").
		/// </summary>
		public static Dictionary<int, string> OpponentNames { get; } = new Dictionary<int, string>();

		private string lastUnknownName;

		public event Action GameStarted;

		/// <summary>
		/// Raised (while the line is being applied) when a fight's boards are on the table and nothing has happened yet:
		/// the moment the game moves to MAIN_START in combat, before start-of-combat effects and the first attack.
		/// Only for live fights, never for ones replayed from an old log.
		/// </summary>
		public static event Action CombatBoardsReady;

		/// <summary>True while the app is still reading old lines (after a start or restart), not following the game live.</summary>
		public static bool CatchingUp { get; private set; }

		private bool combatReadyRaised;

		// Places that changed in the middle of a shop, by hero entity id: the game's leaderboard does not reorder until the shop ends.
		private static readonly Dictionary<int, int> heldPlaces = new Dictionary<int, int>();

		/// <summary>The place a hero's portrait is at on the screen (its PLAYER_LEADERBOARD_PLACE can be ahead of that).</summary>
		public static int ScreenPlace(Entity hero) => heldPlaces.TryGetValue(hero.Id, out int place) ? place : hero.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE);

		/// <summary>Raised once per game when it ends, with the log time of the end.</summary>
		public event Action<DateTime> GameEnded;

		public GameTracker(PowerLogReader reader, PowerLogReader screens)
		{
			this.reader = reader;
			this.screens = screens;
		}

		private static GameV2 Game => Core.Game;

		/// <summary>Applies queued lines. Call often (every ~100 ms).</summary>
		public void Update()
		{
			int budget = 20000;
			while (budget-- > 0 && reader.TryDequeue(out string line))
			{
				try
				{
					Handle(line);
				}
				catch (Exception ex)
				{
					Log.Core.Debug("log line failed: " + ex.Message + " | " + line);
				}
			}
			while (screens != null && screens.TryDequeue(out string sceneLine))
			{
				var sm = SceneRx.Match(sceneLine);
				if (sm.Success && sceneLine.IndexOf("OnSceneLoaded", StringComparison.Ordinal) >= 0)
				{
					string mode = sm.Groups["mode"].Value;
					if (mode != Game.CurrentMode)
					{
						Game.CurrentMode = mode;
						Log.Core.Debug("screen: " + mode);
					}
					if (mode != "GAMEPLAY" && !Game.IsInMenu && gameOver)
					{
						Game.IsInMenu = true;
						Game.IsRunning = false;
					}
				}
			}
			if (!Hearthstone.IsRunning)
			{
				Game.CurrentMode = null;
			}
			if (gameOver && !Game.IsInMenu && (DateTime.Now - gameOverAt).TotalSeconds > 3)
			{
				Game.IsInMenu = true;
				Game.IsRunning = false;
			}
			if (!Hearthstone.IsRunning && !Game.IsInMenu)
			{
				Game.IsInMenu = true;
				Game.IsRunning = false;
			}
		}

		internal void Handle(string line)
		{
			var m = LineRx.Match(line);
			if (!m.Success)
			{
				return;
			}
			lastLineTime = LogTime(m.Groups["time"].Value);
			CatchingUp = (DateTime.Now - lastLineTime).TotalSeconds > 15;
			string body = m.Groups["body"].Value;
			if (m.Groups["kind"].Value == "DebugPrintGame")
			{
				HandleGameInfo(body.Trim());
				return;
			}
			string trimmed = body.TrimStart();
			if (m.Groups["src"].Value == "GameState")
			{
				// A new game: forget the last game's names before its game info arrives.
				if (trimmed.StartsWith("CREATE_GAME", StringComparison.Ordinal))
				{
					playerIdToName.Clear();
					pendingType = GameType.GT_UNKNOWN;
				}
				return;
			}
			if (trimmed.StartsWith("CREATE_GAME", StringComparison.Ordinal))
			{
				StartGame();
				return;
			}
			Match x;
			if ((x = TagRx.Match(trimmed)).Success && body.StartsWith(" ", StringComparison.Ordinal))
			{
				if (current != null)
				{
					SetTag(current, x.Groups["tag"].Value, x.Groups["value"].Value, false);
				}
				return;
			}
			if ((x = TagChangeRx.Match(trimmed)).Success)
			{
				current = null;
				var e = Resolve(x.Groups["ent"].Value);
				if (e != null)
				{
					SetTag(e, x.Groups["tag"].Value, x.Groups["value"].Value, true);
				}
				return;
			}
			if ((x = FullEntityRx.Match(trimmed)).Success)
			{
				Entity e = x.Groups["id"].Success ? GetOrCreate(int.Parse(x.Groups["id"].Value)) : Resolve(x.Groups["ent"].Value);
				if (e != null && x.Groups["card"].Value.Length > 0)
				{
					e.CardId = x.Groups["card"].Value;
				}
				current = e;
				return;
			}
			if ((x = ShowEntityRx.Match(trimmed)).Success)
			{
				var e = Resolve(x.Groups["ent"].Value);
				if (e != null && x.Groups["card"].Value.Length > 0)
				{
					e.CardId = x.Groups["card"].Value;
				}
				current = e;
				return;
			}
			if ((x = HideEntityRx.Match(trimmed)).Success)
			{
				current = null;
				var e = Resolve(x.Groups["ent"].Value);
				if (e != null)
				{
					SetTag(e, x.Groups["tag"].Value, x.Groups["value"].Value, true);
				}
				return;
			}
			if ((x = GameEntityRx.Match(trimmed)).Success)
			{
				Game.GameEntityId = int.Parse(x.Groups["id"].Value);
				current = GetOrCreate(Game.GameEntityId);
				current.LogName = "GameEntity";
				return;
			}
			if ((x = PlayerRx.Match(trimmed)).Success)
			{
				int id = int.Parse(x.Groups["id"].Value);
				int pid = int.Parse(x.Groups["pid"].Value);
				long.TryParse(x.Groups["hi"].Value, out long hi);
				long.TryParse(x.Groups["lo"].Value, out long lo);
				current = GetOrCreate(id);
				current.SetTag(GameTag.PLAYER_ID, pid);
				current.SetTag(GameTag.CARDTYPE, (int)CardType.PLAYER);
				accounts[pid] = (hi, lo);
				if (hi != 0 && Game.Player.Id == 0)
				{
					Game.Player.Id = pid;
					Game.CurrentRegion = (Region)(int)((hi >> 32) & 0xFF);
				}
				else if (hi == 0 && Game.Opponent.Id == 0)
				{
					Game.Opponent.Id = pid;
				}
				if (playerIdToName.TryGetValue(pid, out string name))
				{
					NamePlayer(current, name);
					if (pid == Game.Player.Id)
					{
						Game.Player.Name = name;
					}
					else if (pid == Game.Opponent.Id)
					{
						Game.Opponent.Name = name;
					}
				}
				return;
			}
			if (trimmed.StartsWith("BLOCK_", StringComparison.Ordinal) || trimmed.StartsWith("META_DATA", StringComparison.Ordinal) || trimmed.StartsWith("SUB_SPELL", StringComparison.Ordinal))
			{
				current = null;
				// Fallback in case MAIN_START was missed: the first attack of the fight.
				if (trimmed.StartsWith("BLOCK_START BlockType=ATTACK", StringComparison.Ordinal))
				{
					RaiseCombatReady();
				}
			}
		}

		private void HandleGameInfo(string body)
		{
			Match x;
			if ((x = GameTypeRx.Match(body)).Success)
			{
				if (Enum.TryParse(x.Groups["type"].Value, out GameType type))
				{
					pendingType = type;
					Game.CurrentGameType = type;
					Log.Core.Info("game type: " + type);
				}
				return;
			}
			if ((x = PlayerNameRx.Match(body)).Success)
			{
				int pid = int.Parse(x.Groups["pid"].Value);
				string name = x.Groups["name"].Value.Trim();
				playerIdToName[pid] = name;
				var player = Game.Entities.Values.FirstOrDefault(e => e.IsPlayer && e.GetTag(GameTag.PLAYER_ID) == pid);
				if (player != null)
				{
					NamePlayer(player, name);
				}
				if (pid == Game.Player.Id)
				{
					Game.Player.Name = name;
				}
				else if (pid == Game.Opponent.Id)
				{
					Game.Opponent.Name = name;
				}
			}
		}

		private void NamePlayer(Entity player, string name)
		{
			player.LogName = name;
			playerNameToEntity[name] = player.Id;
			int hash = name.IndexOf('#');
			if (hash > 0)
			{
				playerNameToEntity[name.Substring(0, hash)] = player.Id;
			}
		}

		private void StartGame()
		{
			Game.Reset();
			// The game type and player names were printed (by GameState) just before this.
			Game.CurrentGameType = pendingType;
			playerNameToEntity.Clear();
			accounts.Clear();
			OpponentNames.Clear();
			heldPlaces.Clear();
			lastUnknownName = null;
			current = null;
			gameOver = false;
			Game.IsInMenu = false;
			Game.IsRunning = true;
			Game.StartTime = lastLineTime;
			liveGame = (DateTime.Now - lastLineTime).TotalMinutes < 2;
			Log.Core.Info($"game started at {lastLineTime:HH:mm:ss}" + (liveGame ? "" : " (replaying an earlier game from the log)"));
			GameStarted?.Invoke();
		}

		private Entity GetOrCreate(int id)
		{
			if (!Game.Entities.TryGetValue(id, out var e))
			{
				e = new Entity(id);
				Game.Entities[id] = e;
			}
			return e;
		}

		private Entity Resolve(string text)
		{
			text = text.Trim();
			if (text.StartsWith("[", StringComparison.Ordinal))
			{
				var m = EntityIdRx.Match(text);
				return m.Success ? GetOrCreate(int.Parse(m.Groups["id"].Value)) : null;
			}
			if (int.TryParse(text, out int id))
			{
				return GetOrCreate(id);
			}
			if (text == "GameEntity")
			{
				return GetOrCreate(Game.GameEntityId);
			}
			if (playerNameToEntity.TryGetValue(text, out int pe))
			{
				return GetOrCreate(pe);
			}
			// "UNKNOWN HUMAN PLAYER" before the names are printed: that is the local player.
			if (text.IndexOf("UNKNOWN HUMAN PLAYER", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return Game.PlayerEntity;
			}
			// Any other unknown name is the opponent side, which takes the name of whoever you are fighting.
			var opponent = Game.OpponentEntity;
			if (opponent != null)
			{
				lastUnknownName = text;
				opponent.LogName = text;
				Game.Opponent.Name = text;
				playerNameToEntity[text] = opponent.Id;
				return opponent;
			}
			return null;
		}

		private void SetTag(Entity e, string tagText, string valueText, bool change)
		{
			if (!ParseTag(tagText, out GameTag tag))
			{
				return;
			}
			int value = ParseValue(tag, valueText);
			int previous = e.GetTag(tag);
			if (tag == GameTag.BACON_CURRENT_COMBAT_PLAYER_ID && e.IsPlayer && e.Id == Game.OpponentEntity?.Id && value > 0)
			{
				string name = e.LogName ?? lastUnknownName;
				if (!string.IsNullOrEmpty(name) && (!OpponentNames.TryGetValue(value, out string known) || known != name))
				{
					OpponentNames[value] = name;
					Log.Mmr.Info($"opponent player {value} is {name}");
				}
			}
			e.SetTag(tag, value);
			if (!change || previous == value)
			{
				return;
			}
			if (tag == GameTag.PLAYER_LEADERBOARD_PLACE && previous > 0 && !heldPlaces.ContainsKey(e.Id)
				&& Game.GameEntity?.GetTag(GameTag.STEP) == (int)Step.MAIN_ACTION && !Game.IsBattlegroundsCombatPhase)
			{
				heldPlaces[e.Id] = previous;
				Log.Mmr.Info($"player {e.GetTag(GameTag.PLAYER_ID)} went from place {previous} to {value} in the shop, portrait stays at {previous} until it ends");
			}
			if (e.Id == Game.GameEntityId && tag == GameTag.STEP)
			{
				heldPlaces.Clear();
			}
			if (tag == GameTag.ZONE && value == (int)Zone.SECRET)
			{
				BattleCapture.OnSecretPlaced(e);
			}
			if (tag == GameTag.BACON_CURRENT_COMBAT_PLAYER_ID && e.IsPlayer && value > 0)
			{
				BattleCapture.OnFighterChanged();
				BGCompanion.OpponentBoardsModule.OnFighterChanged();
			}
			if (tag == GameTag.STATE && value == (int)State.COMPLETE && e.Id == Game.GameEntity?.Id)
			{
				EndGame();
			}
			if (e.Id == Game.GameEntityId && tag == GameTag.BOARD_VISUAL_STATE)
			{
				combatReadyRaised = false;
			}
			if (e.Id == Game.GameEntityId && tag == GameTag.STEP && value == (int)Step.MAIN_START)
			{
				RaiseCombatReady();
			}
		}

		private void RaiseCombatReady()
		{
			if (combatReadyRaised || !Game.IsBattlegroundsCombatPhase || (DateTime.Now - lastLineTime).TotalSeconds > 60)
			{
				return;
			}
			combatReadyRaised = true;
			try
			{
				CombatBoardsReady?.Invoke();
			}
			catch (Exception ex)
			{
				Log.Core.Error("combat start handling failed", ex);
			}
		}

		private void EndGame()
		{
			if (gameOver)
			{
				return;
			}
			gameOver = true;
			gameOverAt = DateTime.Now;
			Log.Core.Info($"game over at {lastLineTime:HH:mm:ss}");
			if (liveGame || (DateTime.Now - lastLineTime).TotalMinutes < 2)
			{
				try
				{
					GameEnded?.Invoke(lastLineTime);
				}
				catch (Exception ex)
				{
					Log.Core.Error("game end handling failed", ex);
				}
			}
		}

		private static bool ParseTag(string text, out GameTag tag)
		{
			if (int.TryParse(text, out int n))
			{
				tag = (GameTag)n;
				return true;
			}
			if (Enum.TryParse(text, out tag))
			{
				return true;
			}
			// Tags newer than our list (the game names them in the log): keep them under an id of our own.
			if (text.Length > 0 && char.IsLetter(text[0]))
			{
				tag = (GameTag)TagId(text);
				return true;
			}
			return false;
		}

		private static readonly Dictionary<string, int> extraTags = new Dictionary<string, int>();

		/// <summary>The id the app uses for a tag by its log name (also for tags newer than its list).</summary>
		public static int TagId(string name)
		{
			if (Enum.TryParse(name, out GameTag known))
			{
				return (int)known;
			}
			lock (extraTags)
			{
				if (!extraTags.TryGetValue(name, out int id))
				{
					extraTags[name] = id = 1_000_000 + extraTags.Count;
				}
				return id;
			}
		}

		private static int ParseValue(GameTag tag, string text)
		{
			if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
			{
				return n;
			}
			if (TagEnums.TryGetValue(tag, out System.Type type) && Enum.IsDefined(type, text))
			{
				return Convert.ToInt32(Enum.Parse(type, text));
			}
			foreach (System.Type t in FallbackEnums)
			{
				if (Enum.IsDefined(t, text))
				{
					return Convert.ToInt32(Enum.Parse(t, text));
				}
			}
			return 0;
		}

		private static DateTime LogTime(string text)
		{
			if (TimeSpan.TryParse(text.Length > 15 ? text.Substring(0, 15) : text, CultureInfo.InvariantCulture, out var time))
			{
				var at = DateTime.Today + time;
				if (at > DateTime.Now.AddMinutes(5))
				{
					at = at.AddDays(-1);
				}
				return at;
			}
			return DateTime.Now;
		}
	}
}
