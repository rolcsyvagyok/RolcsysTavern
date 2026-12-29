using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;

namespace BGCompanion;

public class Tier7Module : Module
{
	private DateTime nextRead = DateTime.MinValue;

	private string guidesSignature;

	private List<CompGuideInfo> guides;

	private string guidesScope;

	private bool inGame;

	private DateTime gameStart;

	private bool duos;

	private List<BoardMinion> lastBoard = new List<BoardMinion>();

	private List<LobbyComp> lobbyComps;

	private CompsPanel panel;

	private string lastBoardLog;

	private List<BoardMinion> partnerBoard;

	private List<Trinket> myTrinkets;

	private List<Trinket> partnerTrinkets;

	private List<Trinket> combatTrinkets;

	private DateTime partnerBoardSeen;

	private string partnerBoardLog;

	private int lobbyAvg;

	private int lobbyKnown;

	private int myMmr;

	private int partnerMmr;

	private string partnerName;

	private string partnerHeroId;

	private bool wasCombat;

	private DateTime combatStart;

	private List<BoardMinion> combatBoard;

	private string combatHero;

	private string combatName;

	private int combatTurn;

	private int combatPlayerId;

	private int combatMmr;

	private bool combatKnown;

	// Duos: the other enemy of the fight's team. Their board comes from OpponentBoardsModule when the game is saved.
	private int combatMateId;

	private string combatMateHero;

	private (string Name, int Mmr)? combatMateInfo;

	// Health + armor of each hero in this fight, by PLAYER_ID (first and last seen). In Duos the fighting hero changes
	// when a teammate's board comes in: comparing one hero's health with another's recorded ties as wins.
	private readonly Dictionary<int, (int Start, int Last)> myPools = new Dictionary<int, (int, int)>();

	private readonly Dictionary<int, (int Start, int Last)> oppPools = new Dictionary<int, (int, int)>();

	private Tier7Data.CombatOdds combatOdds;

	private readonly List<string> fights = new List<string>();

	private string lastFightLog;

	private DateTime lastReadError = DateTime.MinValue;

	private DateTime lastPanelError = DateTime.MinValue;

	public override string Name => "Tier7";

	public override ModuleLog Log => BGCompanion.Log.Tier7;

	public override bool EnabledInSettings => Settings.Instance.enableTier7;

	protected override void OnStart()
	{
		panel = new CompsPanel();
	}

	protected override void OnStop()
	{
		panel?.Clean();
		panel = null;
	}

	protected override void OnHide()
	{
		panel?.Hide();
	}

	protected override void OnUpdate()
	{
		if (DateTime.Now < nextRead)
		{
			return;
		}
		nextRead = DateTime.Now.AddSeconds(1.0);
		try
		{
			Read();
		}
		catch (Exception ex)
		{
			if ((DateTime.Now - lastReadError).TotalSeconds >= 30.0)
			{
				Log.Error("reading the game failed (comps panel keeps going)", ex);
				lastReadError = DateTime.Now;
			}
		}
		try
		{
			panel?.Update(inGame, guides, guidesScope, lobbyComps, lastBoard);
		}
		catch (Exception ex2)
		{
			if ((DateTime.Now - lastPanelError).TotalSeconds >= 30.0)
			{
				Log.Error("comps panel failed", ex2);
				lastPanelError = DateTime.Now;
			}
			panel?.Hide();
		}
	}

	private void Read()
	{
		ReadGuides();
		GameV2 game = Core.Game;
		bool flag = game != null && game.IsBattlegroundsMatch && !game.IsInMenu;
		if (flag && !inGame)
		{
			OnGameStart(game.IsBattlegroundsDuosMatch);
		}
		else if (!flag && inGame)
		{
			OnGameEnd();
		}
		inGame = flag;
		if (!inGame)
		{
			return;
		}
		if (lobbyComps == null)
		{
			lobbyComps = Tier7Data.ReadLobbyComps();
			if (lobbyComps != null)
			{
				Log.Info($"lobby comp stats read: {lobbyComps.Count} comps");
			}
		}
		if (LobbyInfo.UpdatedAt > gameStart)
		{
			lobbyAvg = LobbyInfo.AvgOpponentMmr;
			lobbyKnown = LobbyInfo.OpponentsKnown;
			myMmr = LobbyInfo.MyMmr;
			if (LobbyInfo.PartnerHeroId != null)
			{
				partnerHeroId = LobbyInfo.PartnerHeroId;
				partnerName = LobbyInfo.PartnerName;
				partnerMmr = LobbyInfo.PartnerMmr;
			}
		}
		if (duos)
		{
			List<Trinket> list = Tier7Data.ReadPartnerTrinkets();
			if (list != null && list.Count > 0)
			{
				partnerTrinkets = list;
			}
			List<BoardMinion> list2 = Tier7Data.ReadPartnerBoard();
			if (list2 != null && list2.Count > 0)
			{
				partnerBoard = list2;
				partnerBoardSeen = DateTime.Now;
				string text = string.Join(", ", list2.ConvertAll((BoardMinion m) => m.Name + (m.Golden ? "*" : "")));
				if (text != partnerBoardLog)
				{
					partnerBoardLog = text;
					Log.Debug("partner board: " + text);
				}
			}
		}
		try
		{
			TrackCombat(game);
		}
		catch (Exception ex)
		{
			Log.Debug("combat tracking failed: " + ex.Message);
		}
		if (Tier7Data.TeammateFighting())
		{
			// Your side of the table holds your teammate's board now: it is theirs (seen without opening it), not yours.
			List<BoardMinion> mate = Tier7Data.ReadBoard();
			// A bigger board only in the fight's first seconds (minions still being placed): later it holds tokens
			// summoned mid-fight, with the dead gone (seen: four Aberrant Tentacles replacing the real board).
			if (mate.Count > 0 && (partnerBoard == null || partnerBoardSeen < combatStart || (mate.Count > partnerBoard.Count && (DateTime.Now - combatStart).TotalSeconds < 3.0)))
			{
				partnerBoard = mate;
				partnerBoardSeen = DateTime.Now;
				string text3 = string.Join(", ", mate.ConvertAll((BoardMinion m) => m.Name + (m.Golden ? "*" : "")));
				if (text3 != partnerBoardLog)
				{
					partnerBoardLog = text3;
					Log.Debug("partner board (their fight): " + text3);
				}
			}
			return;
		}
		List<Trinket> list3 = Tier7Data.ReadMyTrinkets();
		if (list3.Count > 0)
		{
			myTrinkets = list3;
		}
		if (Tier7Data.InCombat())
		{
			// Your board (and so the comp shown) only changes in the shop: in a fight it fills with summons, loses
			// the dead, and in Duos is sometimes your teammate's.
			return;
		}
		List<BoardMinion> list4 = Tier7Data.ReadBoard();
		if (list4.Count > 0)
		{
			lastBoard = list4;
			string text2 = string.Join(", ", list4.ConvertAll((BoardMinion m) => m.Name + (m.Golden ? "*" : "")));
			if (text2 != lastBoardLog)
			{
				lastBoardLog = text2;
				Log.Debug("board: " + text2);
			}
		}
	}

	private void ReadGuides()
	{
		string scope;
		List<CompGuideInfo> list = Tier7Data.ReadGuides(out scope);
		if (list == null)
		{
			return;
		}
		if (!inGame || !(scope == "all") || !(guidesScope == "lobby"))
		{
			guides = list;
			guidesScope = scope;
		}
		try
		{
			if (Tier7Data.SaveGuides(list, scope, ref guidesSignature))
			{
				Log.Info($"comp guides saved: {list.Count} comps, scope {scope}");
				StatsPage.Write();
			}
		}
		catch (Exception ex)
		{
			Log.Error("could not save comp guides", ex);
		}
	}

	private void TrackCombat(GameV2 game)
	{
		bool flag = Tier7Data.InCombat();
		if (flag)
		{
			if (!wasCombat)
			{
				combatStart = DateTime.Now;
				combatBoard = null;
				combatHero = Tier7Data.OpponentHeroId();
				combatName = null;
				combatPlayerId = 0;
				combatMateId = 0;
				combatMateHero = null;
				combatMateInfo = null;
				combatMmr = 0;
				combatKnown = false;
				this.combatOdds = null;
				combatTrinkets = null;
				combatTurn = game.GetTurnNumber();
				myPools.Clear();
				oppPools.Clear();
			}
			NotePool(myPools, Tier7Data.FightingHero(game.Player?.Id ?? 0));
			NotePool(oppPools, Tier7Data.OpponentHero());
			if ((DateTime.Now - combatStart).TotalSeconds >= 1.5)
			{
				Tier7Data.CombatOdds combatOdds = Tier7Data.ReadBobsBuddy();
				if (combatOdds != null)
				{
					this.combatOdds = combatOdds;
				}
			}
			if (combatHero == null)
			{
				combatHero = Tier7Data.OpponentHeroId();
			}
			if (!combatKnown)
			{
				if (combatPlayerId == 0)
				{
					combatPlayerId = Tier7Data.OpponentPlayerId();
				}
				if (combatPlayerId > 0)
				{
					(string, int)? tuple = LobbyInfo.Player(combatPlayerId);
					if (tuple.HasValue)
					{
						combatName = tuple.Value.Item1;
						combatMmr = tuple.Value.Item2;
						combatKnown = true;
					}
				}
			}
			if (duos && combatPlayerId > 0)
			{
				if (combatMateId == 0)
				{
					combatMateId = RolcsysBGHelper.Game.BattleCapture.TeammateOf(combatPlayerId);
					combatMateHero = TileLabels.LeaderboardHeroes().Find(h => TileLabels.Tag(h, "PLAYER_ID") == combatMateId)?.CardId;
				}
				combatMateInfo = LobbyInfo.Player(combatMateId) ?? combatMateInfo;
			}
			if (combatTrinkets == null || combatTrinkets.Count == 0)
			{
				combatTrinkets = Tier7Data.ReadOpponentTrinkets();
			}
			List<BoardMinion> list = Tier7Data.ReadOpponentBoard();
			if (list.Count > 0 && (combatBoard == null || (list.Count > combatBoard.Count && (DateTime.Now - combatStart).TotalSeconds < 3.0)))
			{
				combatBoard = list;
				string text = string.Format("turn {0} vs {1}: ", combatTurn, Tier7Data.HeroName(combatHero) ?? combatHero ?? "?") + string.Join(", ", list.ConvertAll((BoardMinion m) => m.Name + (m.Golden ? "*" : "")));
				if (text != lastFightLog)
				{
					lastFightLog = text;
					Log.Debug("combat: " + text);
				}
			}
		}
		if (!flag && wasCombat)
		{
			fights.Add(FightJson(CombatResult()));
		}
		wasCombat = flag;
	}

	private static void NotePool(Dictionary<int, (int Start, int Last)> pools, Hearthstone_Deck_Tracker.Hearthstone.Entities.Entity hero)
	{
		if (hero == null)
		{
			return;
		}
		int pid = TileLabels.Tag(hero, "PLAYER_ID");
		int pool = hero.Health + TileLabels.TagById(hero, 292);
		if (pid <= 0)
		{
			return;
		}
		if (pools.TryGetValue(pid, out var p))
		{
			pools[pid] = (p.Start, pool);
		}
		else if (pool > 0)
		{
			// a copy read before its tags are set shows 0: start only from a living hero
			pools[pid] = (pool, pool);
		}
	}

	private string CombatResult() => CombatResult(myPools, oppPools);

	/// <summary>loss = one of your side's heroes lost health, win = one of theirs did, tie = both sides seen and nobody did, null = not known.</summary>
	internal static string CombatResult(Dictionary<int, (int Start, int Last)> mine, Dictionary<int, (int Start, int Last)> theirs)
	{
		if (mine.Values.Any(p => p.Last < p.Start))
		{
			return "loss";
		}
		if (theirs.Values.Any(p => p.Last < p.Start))
		{
			return "win";
		}
		return (mine.Count > 0 && theirs.Count > 0) ? "tie" : null;
	}

	private string FightJson(string result = null)
	{
		return "{\"turn\":" + combatTurn + ",\"result\":" + Json.Str(result) + ",\"name\":" + Json.Str(combatKnown ? combatName : null) + ",\"mmr\":" + (combatKnown ? combatMmr.ToString() : "null") + ",\"hero\":" + Json.Str(Tier7Data.HeroName(combatHero)) + ",\"odds\":" + ((combatOdds != null) ? combatOdds.Json() : "null") + "}";
	}

	private string LastFightJson()
	{
		if (combatHero == null && combatBoard == null)
		{
			return "";
		}
		return ",\"lastFight\":{\"name\":" + Json.Str(combatName) + ",\"heroId\":" + Json.Str(combatHero) + ",\"hero\":" + Json.Str(Tier7Data.HeroName(combatHero)) + ",\"turn\":" + combatTurn + ",\"mmr\":" + (combatKnown ? combatMmr.ToString() : "null") + ",\"known\":" + (combatKnown ? "true" : "false") + ",\"board\":" + ((combatBoard != null) ? Tier7Data.BoardJson(combatBoard) : "null") + ",\"odds\":" + ((combatOdds != null) ? combatOdds.Json() : "null") + ",\"trinkets\":" + Trinket.ListJson((combatTrinkets != null && combatTrinkets.Count > 0) ? combatTrinkets : null) + MateJson() + "}";
	}

	private string MateJson()
	{
		if (combatMateId <= 0)
		{
			return "";
		}
		OpponentBoardsModule.ByPlayer.TryGetValue(combatMateId, out var seen);
		return MateJson(combatMateInfo, seen?.HeroId ?? combatMateHero, seen);
	}

	/// <summary>The other enemy of the last fight, with their last seen board: from an earlier turn when it did not come in.</summary>
	internal static string MateJson((string Name, int Mmr)? info, string heroId, OpponentBoardsModule.Snapshot seen)
	{
		return ",\"mate\":{\"name\":" + Json.Str(info?.Name) + ",\"heroId\":" + Json.Str(heroId) + ",\"hero\":" + Json.Str(Tier7Data.HeroName(heroId)) + ",\"turn\":" + (seen?.Turn ?? 0) + ",\"mmr\":" + (info?.Mmr.ToString() ?? "null") + ",\"known\":" + (info.HasValue ? "true" : "false") + ",\"board\":" + ((seen != null) ? Tier7Data.BoardJson(seen.Board) : "null") + ",\"trinkets\":" + Trinket.ListJson((seen != null && seen.Trinkets.Count > 0) ? seen.Trinkets : null) + "}";
	}

	private void OnGameStart(bool isDuos)
	{
		wasCombat = false;
		combatBoard = null;
		combatHero = (combatName = null);
		combatTurn = (combatPlayerId = (combatMateId = (combatMmr = 0)));
		combatKnown = false;
		combatOdds = null;
		fights.Clear();
		lastFightLog = null;
		// the game's own start, not "now": the app can be (re)started in the middle of a game
		gameStart = Core.Game.StartTime;
		duos = isDuos;
		lastBoard = new List<BoardMinion>();
		lobbyComps = null;
		lastBoardLog = null;
		partnerBoard = null;
		partnerBoardLog = null;
		myTrinkets = (partnerTrinkets = (combatTrinkets = null));
		lobbyAvg = (lobbyKnown = (myMmr = (partnerMmr = 0)));
		partnerName = (partnerHeroId = null);
		Log.Info((duos ? "duos" : "solo") + " game started");
	}

	private string PartnerJson()
	{
		string text = partnerHeroId;
		return ",\"partner\":{\"name\":" + Json.Str(partnerName) + ",\"mmr\":" + ((partnerMmr > 0) ? partnerMmr.ToString() : "null") + ",\"heroId\":" + Json.Str(text) + ",\"hero\":" + Json.Str(Tier7Data.HeroName(text)) + ",\"board\":" + ((partnerBoard != null) ? Tier7Data.BoardJson(partnerBoard) : "null") + ",\"boardSeen\":" + ((partnerBoard != null) ? Json.Str(partnerBoardSeen.ToString("o")) : "null") + ",\"trinkets\":" + Trinket.ListJson(partnerTrinkets) + "}";
	}

	private void OnGameEnd()
	{
		if (Tier7Data.LoadExtras().Any(x => x.Duos == duos && Math.Abs((x.StartUtc - gameStart.ToUniversalTime()).TotalSeconds) < 90.0))
		{
			Log.Info("game ended again (read from the log after a restart), already saved");
			return;
		}
		if (lastBoard.Count == 0 && lobbyAvg == 0 && partnerHeroId == null)
		{
			Log.Info("game ended without a board or lobby info, nothing saved");
			return;
		}
		int score;
		CompGuideInfo compGuideInfo = Tier7Data.Classify(lastBoard, guides, out score);
		Log.Info($"lobby avg {lobbyAvg} ({lobbyKnown} opponents), you {myMmr}" + (duos ? string.Format(", partner {0} on {1} ({2}), partner board {3}", partnerName ?? "?", partnerHeroId ?? "?", partnerMmr, (partnerBoard != null) ? (partnerBoard.Count + " minions") : "not seen") : ""));
		Log.Info(string.Format("game ended: final board {0} minions, comp {1} (score {2}, {3} guides, scope {4})", lastBoard.Count, compGuideInfo?.Name ?? "unknown", score, guides?.Count ?? 0, guidesScope ?? "none"));
		string[] obj = new string[28]
		{
			"{\"start\":",
			Json.Str(gameStart.ToString("o")),
			",\"end\":",
			Json.Str(DateTime.Now.ToString("o")),
			",\"mode\":",
			Json.Str(duos ? "duos" : "solo"),
			",\"comp\":",
			Json.Str(compGuideInfo?.Name),
			",\"compTier\":",
			Json.Str(compGuideInfo?.Letter),
			",\"compScore\":",
			score.ToString(),
			",\"board\":",
			Tier7Data.BoardJson(lastBoard),
			",\"trinkets\":",
			Trinket.ListJson(myTrinkets),
			",\"lobbyComps\":",
			Tier7Data.LobbyCompsJson(lobbyComps),
			",\"lobbyAvg\":",
			(lobbyAvg > 0) ? lobbyAvg.ToString() : "null",
			",\"lobbyKnown\":",
			lobbyKnown.ToString(),
			",\"myMmr\":",
			(myMmr > 0) ? myMmr.ToString() : "null",
			duos ? PartnerJson() : "",
			LastFightJson(),
			null,
			null
		};
		object obj2;
		if (fights.Count <= 0 && !wasCombat)
		{
			obj2 = "";
		}
		else
		{
			IEnumerable<string> values;
			if (!wasCombat)
			{
				IEnumerable<string> enumerable = fights;
				values = enumerable;
			}
			else
			{
				// a "tie" here only means the last hit was not seen: leave it open
				string last = CombatResult();
				values = fights.Concat(new string[1] { FightJson(last == "tie" ? null : last) });
			}
			obj2 = ",\"fights\":[" + string.Join(",", values) + "]";
		}
		obj[26] = (string)obj2;
		obj[27] = "}";
		string json = string.Concat(obj);
		try
		{
			Tier7Data.AppendExtra(json);
			StatsPage.Write();
		}
		catch (Exception ex)
		{
			Log.Error("could not save the game's board", ex);
		}
	}
}
