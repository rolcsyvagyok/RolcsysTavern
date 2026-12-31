using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Enums;
using RolcsysBGHelper.Game;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;

namespace BGCompanion;

public class MmrTracker
{
	private class TeamMember
	{
		public int Pid;

		public int Place;

		public int Team;
	}

	private bool isReset = true;

	private bool done;

	private bool failToGetData;

	private bool leaderBoardReady;

	private int nameErrors;

	private Dictionary<string, int> oppDict;

	private Dictionary<string, string> leaderBoard;

	private Dictionary<int, string> idToName = new Dictionary<int, string>();

	private int idScansAfterDone;

	private DateTime scanStarted = DateTime.MinValue;

	private DateTime lastLateScan = DateTime.MinValue;

	private string region = string.Empty;

	private int myMmr = -1;

	private Mirror mirror;

	private HttpClient client;

	private LeaderBoardPanel leaderBoardPanel;

	private TileLabels tileLabels;

	private DateTime lastFastUpdateError = DateTime.MinValue;

	public MmrTracker()
	{
		client = new HttpClient();
		client.DefaultRequestHeaders.Add("User-Agent", "User-Agent-Here");
		client.Timeout = TimeSpan.FromSeconds(15.0);
		mirror = new Mirror();
		leaderBoardPanel = new LeaderBoardPanel();
		tileLabels = new TileLabels();
	}

	public void Clean(bool save)
	{
		ClearMemory();
		client.Dispose();
		leaderBoardPanel.Clean(save);
		tileLabels.Clean();
		tileLabels = null;
		client = null;
		mirror = null;
		leaderBoardPanel = null;
	}

	private void Reset()
	{
		LobbyInfo.Clear();
		done = false;
		failToGetData = false;
		leaderBoardReady = false;
		nameErrors = 0;
		idScansAfterDone = 0;
		idToName = new Dictionary<int, string>();
		oppDict = null;
		myMmr = -1;
		leaderBoardPanel.ResetContent();
		ClearMemory();
		leaderBoardPanel.Visibility = Visibility.Hidden;
		tileLabels.HideAll("new match");
	}

	private void ClearMemory()
	{
		leaderBoard = null;
		mirror.Clean();
	}

	public void OnFastUpdate()
	{
		if (tileLabels == null)
		{
			return;
		}
		try
		{
			bool flag = Core.Game.IsBattlegroundsMatch && !Core.Game.IsInMenu && Core.Game.IsBattlegroundsDuosMatch;
			leaderBoardPanel?.EditPreview(EditMode.Preview("Team MMR") && !flag);
			string text = ((!Core.Game.IsBattlegroundsMatch) ? "not a battlegrounds match" : (Core.Game.IsInMenu ? "in menu" : ((Core.Game.GetTurnNumber() == 0) ? "turn 0" : ((oppDict == null) ? "no player data yet" : null))));
			// The game's Guide (journal) covers the leaderboard: the MMR labels would sit on top of it.
			if (text == null && Memory.GuideOpen())
			{
				text = "guide open";
			}
			if (text == null && OverlayLayout.FriendsListOpen)
			{
				text = "friends list open";
			}
			if (text != null)
			{
				tileLabels.HideAll(text);
			}
			else
			{
				AddFoughtOpponents();
				tileLabels.Update(idToName, oppDict, region, MyRating());
			}
		}
		catch (Exception ex)
		{
			if ((DateTime.Now - lastFastUpdateError).TotalSeconds >= 10.0)
			{
				lastFastUpdateError = DateTime.Now;
				Log.Mmr.Error("Tile badge update failed", ex);
			}
			try
			{
				tileLabels.HideAll("error");
			}
			catch
			{
			}
		}
	}

	public void OnUpdate()
	{
		if (Core.Game.IsInMenu)
		{
			if (!isReset)
			{
				Reset();
				isReset = true;
			}
		}
		else
		{
			if (!Core.Game.IsBattlegroundsMatch)
			{
				return;
			}
			if (isReset)
			{
				Reset();
				isReset = false;
				oppDict = new Dictionary<string, int>();
				region = GetRegionStr();
				leaderBoard = new Dictionary<string, string>();
				GetLeaderBoard();
			}
			if (Core.Game.GetTurnNumber() == 0)
			{
				return;
			}
			if (done)
			{
				ScanPlayerIds();
				RefreshPanel();
				UpdateLobbyInfo();
			}
			else if (failToGetData)
			{
				if (Core.Game.IsBattlegroundsDuosMatch)
				{
					leaderBoardPanel.DisplayMessage("Failed to get leaderboard data.\nCheck the log for details.");
				}
				ClearMemory();
				done = true;
				idScansAfterDone = int.MaxValue;
			}
			else
			{
				if (!leaderBoardReady)
				{
					return;
				}
				if (myMmr < 0 && leaderBoard != null && MyName != null)
				{
					myMmr = ((leaderBoard.TryGetValue(MyName, out var value) && int.TryParse(value, out var result)) ? result : 0);
				}
				List<string> lobbyNames = GetLobbyNames();
				int num = lobbyNames?.Count() ?? 0;
				if (num == 0)
				{
					return;
				}
				List<string> tileNames = GetTileNames();
				if (tileNames == null)
				{
					return;
				}
				List<string> list = new List<string>();
				foreach (string item in lobbyNames)
				{
					if (item != string.Empty && !list.Contains(item))
					{
						list.Add(item);
					}
				}
				foreach (string item2 in tileNames)
				{
					if (item2 != string.Empty && !list.Contains(item2))
					{
						list.Add(item2);
					}
				}
				bool flag = false;
				foreach (string item3 in list)
				{
					if (!(item3 != MyName) || oppDict.ContainsKey(item3))
					{
						continue;
					}
					flag = true;
					if (leaderBoard.TryGetValue(item3, out var value2))
					{
						if (int.TryParse(value2, out var result2))
						{
							oppDict.Add(item3, result2);
							continue;
						}
						Log.Mmr.Warn("Parse MMR failed, set MMR as 0. player:'" + item3 + "' MMR:'" + value2 + "'");
						oppDict.Add(item3, 0);
					}
					else
					{
						oppDict.Add(item3, 0);
					}
				}
				if (flag)
				{
					RefreshPanel();
					if (!lobbyNames.Contains(string.Empty) || !tileNames.Contains(string.Empty) || list.Count >= num)
					{
						Log.Mmr.Info("All names found, finishing player id scan.");
						done = true;
					}
				}
			}
		}
	}

	private async Task GetLeaderBoard()
	{
		string regionStr = GetRegionStr();
		if (regionStr == "UNKNOWN")
		{
			Log.Mmr.Warn("Failed to get your server region, no data for this match");
			failToGetData = true;
			return;
		}
		int num_tries = 0;
		int max_tries = 3;
		string path;
		string url;
		if (Core.Game.IsBattlegroundsSoloMatch)
		{
			path = Path.Combine(Settings.Folder, "LeaderBoard_" + regionStr + ".txt");
			url = "https://bgrank.fly.dev/" + regionStr + "/";
		}
		else
		{
			path = Path.Combine(Settings.Folder, "LeaderBoard_" + regionStr + "_duo.txt");
			url = "https://bgrank.fly.dev/" + regionStr + "_duo/";
		}
		while (num_tries < max_tries && !leaderBoardReady)
		{
			num_tries++;
			try
			{
				Log.Mmr.Info($"Try to get the leaderboard from {url} (try {num_tries}/{max_tries})");
				string text = await client.GetStringAsync(url);
				if (string.IsNullOrWhiteSpace(text))
				{
					if (num_tries < max_tries)
					{
						await Task.Delay(5000);
					}
					continue;
				}
				string[] array = text.Split(new string[1] { "\n<br />" }, StringSplitOptions.RemoveEmptyEntries);
				for (int i = 0; i < array.Length; i++)
				{
					string[] array2 = array[i].Split(new char[1] { ' ' });
					if (array2.Length == 2)
					{
						string text2 = array2[0];
						string value = array2[1];
						if (!string.IsNullOrWhiteSpace(text2) && !string.IsNullOrWhiteSpace(value) && !leaderBoard.ContainsKey(text2))
						{
							leaderBoard.Add(text2, value);
						}
					}
				}
				if (leaderBoard.Count != 0)
				{
					Log.Mmr.Info("Success to get the leaderboard from " + url);
					await CheckSeason(regionStr, !Core.Game.IsBattlegroundsSoloMatch);
					leaderBoardReady = true;
					PublishBoard();
				}
			}
			catch (Exception ex)
			{
				Log.Mmr.Error("Failed to get the leaderboard from " + url, ex);
				if (num_tries < max_tries)
				{
					await Task.Delay(5000);
				}
			}
		}
		if (leaderBoardReady)
		{
			try
			{
				using StreamWriter streamWriter = new StreamWriter(path);
				foreach (KeyValuePair<string, string> item in leaderBoard)
				{
					streamWriter.WriteLine(item.Key + " " + item.Value);
				}
			}
			catch (Exception ex2)
			{
				Log.Mmr.Error("Failed to save the leaderboard to local", ex2);
			}
		}
		else
		{
			Log.Mmr.Info("Failed to get the leaderboard from web, try to get it from local...");
			if (File.Exists(path))
			{
				try
				{
					using StreamReader streamReader = new StreamReader(path);
					string text3;
					while ((text3 = streamReader.ReadLine()) != null)
					{
						string[] array3 = text3.Split(new char[1] { ' ' });
						leaderBoard.Add(array3[0], array3[1]);
					}
					if (leaderBoard.Count != 0)
					{
						Log.Mmr.Info("Success to get the leaderboard from local!");
						leaderBoardReady = true;
						PublishBoard();
					PublishBoard();
					}
					else
					{
						failToGetData = true;
					}
				}
				catch (Exception ex3)
				{
					Log.Mmr.Error("Failed to read the local file", ex3);
					failToGetData = true;
				}
			}
			else
			{
				Log.Mmr.Warn("Local file not exist");
				failToGetData = true;
			}
		}
		if (failToGetData)
		{
			Log.Mmr.Warn("Failed to get the leaderboard, no data for this match");
		}
	}

	private void UpdateLobbyInfo()
	{
		if (oppDict == null || oppDict.Count == 0)
		{
			return;
		}
		try
		{
			string partnerName = null;
			int num = 0;
			string text = null;
			if (Core.Game.IsBattlegroundsDuosMatch)
			{
				int myPlayerId = Core.Game.Player.Id;
				Entity playerEntity = Core.Game.PlayerEntity;
				int myTeam = ((playerEntity != null) ? TileLabels.Tag(playerEntity, "BACON_DUO_TEAM_ID") : 0);
				List<Entity> source = TileLabels.LeaderboardHeroes();
				Entity val = ((IEnumerable<Entity>)source).FirstOrDefault((Func<Entity, bool>)((Entity h) => TileLabels.Tag(h, "PLAYER_ID") == myPlayerId));
				int myPlace = ((val != null) ? TileLabels.Tag(val, "PLAYER_LEADERBOARD_PLACE") : 0);
				Entity val2 = ((IEnumerable<Entity>)source).FirstOrDefault((Func<Entity, bool>)((Entity h) => TileLabels.Tag(h, "PLAYER_ID") != myPlayerId && myTeam > 0 && TileLabels.Tag(h, "BACON_DUO_TEAM_ID") == myTeam)) ?? ((IEnumerable<Entity>)source).FirstOrDefault((Func<Entity, bool>)((Entity h) => TileLabels.Tag(h, "PLAYER_ID") != myPlayerId && myPlace > 0 && TileLabels.Tag(h, "PLAYER_LEADERBOARD_PLACE") == myPlace));
				if (val2 != null)
				{
					num = TileLabels.Tag(val2, "PLAYER_ID");
					text = val2.CardId;
					idToName.TryGetValue(num, out partnerName);
				}
			}
			bool cn = region == "CN";
			List<int> list = (from kv in oppDict
				where kv.Key != partnerName && (kv.Value > 0 || !cn)
				select (kv.Value <= 0) ? 8000 : kv.Value).ToList();
			int num2 = ((list.Count > 0) ? ((int)Math.Round(list.Average())) : 0);
			int value;
			int num3 = ((partnerName != null && oppDict.TryGetValue(partnerName, out value)) ? value : 0);
			bool flag = num2 != LobbyInfo.AvgOpponentMmr || text != LobbyInfo.PartnerHeroId || partnerName != LobbyInfo.PartnerName;
			foreach (KeyValuePair<int, string> item in idToName)
			{
				LobbyInfo.SetPlayer(item.Key, item.Value, oppDict.TryGetValue(item.Value, out var value2) ? value2 : 0);
			}
			LobbyInfo.AvgOpponentMmr = num2;
			LobbyInfo.OpponentsKnown = list.Count;
			LobbyInfo.MyMmr = MyRating();
			LobbyInfo.PartnerName = partnerName;
			LobbyInfo.PartnerMmr = num3;
			LobbyInfo.PartnerHeroId = text;
			LobbyInfo.UpdatedAt = DateTime.Now;
			if (flag)
			{
				Log.Mmr.Debug($"lobby: {list.Count} opponents avg {num2}" + ((text != null) ? string.Format(", partner {0} ({1}) on {2}", partnerName ?? "?", num3, text) : ""));
			}
		}
		catch (Exception ex)
		{
			Log.Mmr.Error("could not work out the lobby strength", ex);
		}
	}

	private void RefreshPanel()
	{
		if (oppDict == null || oppDict.Count == 0 || !Core.Game.IsBattlegroundsDuosMatch)
		{
			return;
		}
		try
		{
			List<PanelEntry> list = BuildTeams();
			if (list != null)
			{
				leaderBoardPanel.DisplayEntries(list, region, teams: true);
			}
		}
		catch (Exception ex)
		{
			Log.Mmr.Error("Failed to build teams", ex);
		}
	}

	private int MyRating()
	{
		try
		{
			int? currentBattlegroundsRating = Core.Game.CurrentBattlegroundsRating;
			if (currentBattlegroundsRating.HasValue && currentBattlegroundsRating.Value > 0)
			{
				return currentBattlegroundsRating.Value;
			}
		}
		catch
		{
		}
		return Math.Max(myMmr, 0);
	}

	private List<PanelEntry> BuildTeams()
	{
		int myPlayerId = Core.Game.Player.Id;
		Entity playerEntity = Core.Game.PlayerEntity;
		int team = ((playerEntity != null) ? TileLabels.Tag(playerEntity, "BACON_DUO_TEAM_ID") : 0);
		List<TeamMember> heroes = (from entity in TileLabels.LeaderboardHeroes()
			select new TeamMember
			{
				Pid = TileLabels.Tag(entity, "PLAYER_ID"),
				Place = TileLabels.Tag(entity, "PLAYER_LEADERBOARD_PLACE"),
				Team = TileLabels.Tag(entity, "BACON_DUO_TEAM_ID")
			}).ToList();
		foreach (TeamMember item in heroes.Where((TeamMember teamMember2) => teamMember2.Team <= 0 && teamMember2.Pid == myPlayerId))
		{
			item.Team = team;
		}
		foreach (TeamMember h in heroes.Where((TeamMember teamMember2) => teamMember2.Team <= 0))
		{
			TeamMember teamMember = heroes.FirstOrDefault((TeamMember o) => o != h && o.Team > 0 && o.Place == h.Place && heroes.Count((TeamMember x) => x.Team == o.Team) == 1);
			h.Team = teamMember?.Team ?? (-h.Place);
		}
		List<IGrouping<int, TeamMember>> list = (from teamMember2 in heroes
			where teamMember2.Team != 0
			group teamMember2 by teamMember2.Team).ToList();
		if (list.Count < 2 || list.Any((IGrouping<int, TeamMember> t) => t.Count() > 2))
		{
			return null;
		}
		List<PanelEntry> list2 = new List<PanelEntry>();
		foreach (IGrouping<int, TeamMember> item2 in list)
		{
			List<(string, int)> list3 = new List<(string, int)>();
			foreach (TeamMember item3 in item2)
			{
				string value;
				if (item3.Pid == myPlayerId)
				{
					list3.Add(("You", MyRating()));
				}
				else if (idToName.TryGetValue(item3.Pid, out value))
				{
					list3.Add((value, oppDict.TryGetValue(value, out var value2) ? value2 : 0));
				}
				else
				{
					list3.Add(("?", 0));
				}
			}
			list3 = list3.OrderByDescending<(string, int), int>(((string Name, int Mmr) x) => x.Mmr).ToList();
			list2.Add(new PanelEntry
			{
				Name = string.Join(" · ", list3.Select<(string, int), string>(((string Name, int Mmr) x) => x.Name).Distinct()),
				Mmr = list3.Max<(string, int)>(((string Name, int Mmr) x) => x.Mmr),
				IsMine = item2.Any((TeamMember x) => x.Pid == myPlayerId)
			});
		}
		return list2;
	}

	private string GetRegionStr()
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Expected I4, but got Unknown
		switch (Core.Game.CurrentRegion)
		{
		case Region.US:
			return "US";
		case Region.EU:
			return "EU";
		case Region.ASIA:
			return "AP";
		case Region.CHINA:
			return "CN";
		default:
			return "UNKNOWN";
		}	}

	/// <summary>
	/// Opponents you have fought: their names come from the game log, their MMR from the leaderboard.
	/// (Without memory reading, players you have not fought yet have no name.)
	/// </summary>
	private void AddFoughtOpponents()
	{
		// Power.log names only fill ids the memory scan left unnamed, once it is over: they can be wrong (the ghost
		// "Kel'Thuzad", or in Duos the same name on two ids) and used to block the right name from memory.
		// shortcut: the ghost is matched by its English name, add other client languages if they show up in logs.
		if (idScansAfterDone == int.MaxValue)
		{
			foreach (KeyValuePair<int, string> item in RolcsysBGHelper.Game.GameTracker.OpponentNames)
			{
				if (!idToName.ContainsKey(item.Key) && item.Value != "Kel'Thuzad" && !idToName.ContainsValue(item.Value))
				{
					idToName[item.Key] = item.Value;
				}
			}
		}
		// Every named player gets a rating (0 shows "<8000"), else the tile is left on "?".
		// Not before the leaderboard is in: a 0 then would stick as "<8000" for the whole game.
		if (!leaderBoardReady)
		{
			return;
		}
		var board = leaderBoard ?? LastBoard;
		foreach (KeyValuePair<int, string> item in idToName.ToList())
		{
			if (oppDict != null && !oppDict.ContainsKey(item.Value))
			{
				int mmr = (board != null && board.TryGetValue(item.Value, out var text) && int.TryParse(text, out var r)) ? r : 0;
				oppDict[item.Value] = mmr;
				LobbyInfo.SetPlayer(item.Key, item.Value, mmr);
				Log.Mmr.Info($"{item.Value} (player {item.Key}): " + ((mmr > 0) ? mmr.ToString("N0") : "not on the leaderboard"));
			}
		}
	}

	/// <summary>The player's own name: from Hearthstone's memory when available, otherwise from the game log.</summary>
	private string MyName => mirror.MyName ?? RolcsysBGHelper.Game.ClientInfo.BattleTagName();

	/// <summary>The last downloaded leaderboard (name -> rating), for the player's own rating.</summary>
	public static Dictionary<string, string> LastBoard { get; private set; }

	public static bool LastBoardDuos { get; private set; }

	public static DateTime LastBoardAt { get; private set; }

	/// <summary>
	/// True at the start of a season: Blizzard's leaderboard for the current season (only players above about 8000
	/// are listed) has hardly anyone yet, so the ratings shown are last season's.
	/// </summary>
	public static bool OldSeason { get; private set; }

	private static DateTime seasonCheckedAt;

	private static string seasonCheckedFor;

	/// <summary>Asks Blizzard's own leaderboard which season is current and how many players it lists so far.</summary>
	private async Task CheckSeason(string regionStr, bool duos)
	{
		string key = regionStr + (duos ? "duo" : "solo");
		if (regionStr == "CN" || key == seasonCheckedFor && (DateTime.Now - seasonCheckedAt).TotalHours < 3)
		{
			return;
		}
		try
		{
			string Url(string board, string season) => $"https://hearthstone.blizzard.com/en-us/api/community/leaderboardsData?region={regionStr}&leaderboardId={board}" + (season == null ? "" : "&seasonId=" + season);
			// The solo board's default season is the current one (the duos default can lag behind).
			string solo = await client.GetStringAsync(Url("battlegrounds", null));
			var m = System.Text.RegularExpressions.Regex.Match(solo, "\"seasonId\"\\s*:\\s*(\\d+)");
			if (!m.Success)
			{
				return;
			}
			string json = duos ? await client.GetStringAsync(Url("battlegroundsduo", m.Groups[1].Value)) : solo;
			var size = System.Text.RegularExpressions.Regex.Match(json, "\"totalSize\"\\s*:\\s*(\\d+)");
			int listed = size.Success ? int.Parse(size.Groups[1].Value) : 0;
			OldSeason = listed < 100;
			seasonCheckedFor = key;
			seasonCheckedAt = DateTime.Now;
			Log.Mmr.Info($"season {m.Groups[1].Value}: {listed} {(duos ? "Duos" : "Solo")} players on Blizzard's leaderboard so far" + (OldSeason ? " - showing last season's ratings" : ""));
		}
		catch (Exception ex)
		{
			Log.Mmr.Debug("season check failed: " + ex.Message);
		}
	}

	private void PublishBoard()
	{
		LastBoard = leaderBoard;
		LastBoardDuos = Core.Game.IsBattlegroundsDuosMatch;
		LastBoardAt = DateTime.Now;
	}

	private void ScanPlayerIds()
	{
		if (idScansAfterDone != int.MaxValue)
		{
			// Done when every opponent on the leaderboard has a name. (It used to count only the names seen so far:
			// a player whose name had not loaded yet was never noticed, the scan stopped and their tile had no MMR.)
			var pids = TileLabels.LeaderboardHeroes().Select(h => h.GetTag(HearthDb.Enums.GameTag.PLAYER_ID)).Where(p => p > 0).Distinct().ToList();
			int num = Math.Max(oppDict?.Count ?? 0, pids.Count - 1);
			int num2 = Math.Max(idToName.Values.Count((string n) => oppDict != null && oppDict.ContainsKey(n)), pids.Count(p => idToName.ContainsKey(p)));
			// Names can load late: keep looking for up to 5 minutes, every few seconds after the first minute.
			bool late = idScansAfterDone >= 60;
			if (num2 >= num || (late && DateTime.Now - scanStarted > TimeSpan.FromMinutes(5.0)))
			{
				Log.Mmr.Info($"Player id scan finished ({num2}/{num}), stop reading memory until next match." + (num2 < num ? " Unnamed: player " + string.Join(", ", pids.Where(p => !idToName.ContainsKey(p))) : ""));
				ClearMemory();
				idScansAfterDone = int.MaxValue;
			}
			else
			{
				if (idScansAfterDone == 0)
				{
					scanStarted = DateTime.Now;
				}
				idScansAfterDone++;
				if (late && DateTime.Now - lastLateScan < TimeSpan.FromSeconds(3.0))
				{
					return;
				}
				lastLateScan = DateTime.Now;
				GetLobbyNames();
				// Names found now (after the lobby was read) still need their MMR.
				foreach (var kv in idToName.ToList())
				{
					if (oppDict != null && !oppDict.ContainsKey(kv.Value))
					{
						int mmr = (leaderBoard != null && leaderBoard.TryGetValue(kv.Value, out var t) && int.TryParse(t, out var r)) ? r : 0;
						oppDict[kv.Value] = mmr;
						LobbyInfo.SetPlayer(kv.Key, kv.Value, mmr);
						Log.Mmr.Info($"{kv.Value} (player {kv.Key}) found late: " + ((mmr > 0) ? mmr.ToString("N0") : "not on the leaderboard"));
					}
				}
			}
		}
	}

	private List<string> GetLobbyNames()
	{
		try
		{
			dynamic root = mirror.Root;
			object obj;
			if (root == null)
			{
				obj = null;
			}
			else
			{
				dynamic val = root["GameState"];
				obj = ((val != null) ? val["s_instance"] : null);
			}
			dynamic val2 = obj;
			if (val2 == null)
			{
				return null;
			}
			dynamic val3 = val2["m_playerInfoMap"];
			dynamic val4 = val3?["valueSlots"];
			if (val4 == null)
			{
				return null;
			}
			dynamic val5 = null;
			try
			{
				val5 = val3["keySlots"];
			}
			catch
			{
			}
			List<string> list = new List<string>();
			for (uint num = 0u; num < val4.size(); num++)
			{
				dynamic val6 = val4[num];
				if (val6 == null)
				{
					continue;
				}
				string text = val6["m_name"] ?? string.Empty;
				list.Add(text);
				if (!(text != string.Empty) || !(text != MyName))
				{
					continue;
				}
				int num2 = 0;
				if (val5 != null)
				{
					try
					{
						num2 = Convert.ToInt32((object?)val5[num]);
					}
					catch
					{
					}
				}
				if (num2 > 0 && !idToName.ContainsKey(num2))
				{
					idToName[num2] = text;
					Log.Mmr.Info($"Mapped player id {num2} -> '{text}'");
				}
			}
			return list;
		}
		catch (Exception ex)
		{
			nameErrors++;
			if (nameErrors < 5)
			{
				Log.Mmr.Error("Fail to get opponent name from lobby", ex);
			}
			else if (nameErrors == 5)
			{
				Log.Mmr.Error("Fail to get opponent name from lobby, further errors will be suppressed", ex);
			}
			return null;
		}
	}

	private List<string> GetTileNames()
	{
		try
		{
			dynamic root = mirror.Root;
			object obj;
			if (root == null)
			{
				obj = null;
			}
			else
			{
				dynamic val = root["PlayerLeaderboardManager"];
				obj = ((val != null) ? val["s_instance"] : null);
			}
			dynamic val2 = obj;
			if (val2 == null)
			{
				return null;
			}
			object[] array = GetPlayerTiles(val2);
			int num = ((array != null) ? array.Length : 0);
			if (num == 0)
			{
				return null;
			}
			List<string> list = new List<string>();
			for (int i = 0; i < num; i++)
			{
				string item = ((dynamic)array[i])?["m_overlay"]?["m_heroActor"]?["m_playerNameText"]?["m_Text"] ?? string.Empty;
				list.Add(item);
			}
			return list;
		}
		catch (Exception ex)
		{
			nameErrors++;
			if (nameErrors < 5)
			{
				Log.Mmr.Error("Fail to get opponent name", ex);
			}
			else if (nameErrors == 5)
			{
				Log.Mmr.Error("Fail to get opponent name, further errors will be suppressed", ex);
			}
			return null;
		}
	}

	private dynamic[] GetPlayerTiles(dynamic leaderboardMgr)
	{
		List<object> list = new List<object>();
		dynamic val = leaderboardMgr["m_teams"]?["_items"];
		for (uint num = 0u; num < val.size(); num++)
		{
			dynamic val2 = val[num];
			if (!((val2 == null) ? true : false))
			{
				dynamic val3 = val2["m_playerLeaderboardCards"]?["_items"];
				for (uint num2 = 0u; num2 < val3.size(); num2++)
				{
					list.Add(val3[num2]);
				}
			}
		}
		return list.ToArray();
	}
}
