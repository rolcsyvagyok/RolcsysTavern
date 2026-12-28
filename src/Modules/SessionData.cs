using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.API;

namespace BGCompanion;

public class SessionData
{
	public class SavedGame
	{
		public string Key;

		public DateTime Start;

		public bool Duos;

		public string Hero;

		public int Placement;

		public int? Delta;

		public int? RatingAfter;
	}

	private DateTime lastFileWrite = DateTime.MinValue;

	private List<SessionGame> allGames = new List<SessionGame>();

	private static DateTime lastModeRead = DateTime.MinValue;

	private static bool? menuDuos;

	private static bool modeErrorLogged;

	private static MethodInfo getCardFromId;

	private static readonly Dictionary<string, string> heroNames = new Dictionary<string, string>();

	private static int removals;

	private int seenRemovals;

	/// <summary>Games HDT recorded before the switch to this app (read only).</summary>
	private static string HdtGamesPath => Path.Combine(Config.OldPluginPath, "BgsLastGames.xml");

	public static string HistoryPath => Path.Combine(Settings.Folder, "MatchHistory.json");

	public bool Duos { get; private set; }

	/// <summary>The mode the panel is showing right now (for the switch button).</summary>
	public static bool CurrentDuos { get; private set; }

	public int RatingStart { get; private set; }

	public int RatingCurrent { get; private set; }

	/// <summary>Whether the rating is actually known (a rating of 0, e.g. at the start of a season, is a real value).</summary>
	public bool RatingKnown { get; private set; }

	public List<SessionGame> SessionGames { get; private set; } = new List<SessionGame>();

	public string Signature { get; private set; } = "";

	/// <summary>
	/// Solo/Duos picked with the panel's switch button. The game log does not say which mode is picked in the
	/// menu, so outside a game the panel shows the last game's mode until the player switches it. Cleared when a game starts.
	/// </summary>
	public static bool? ManualDuos { get; set; }

	public static string RemovedPath => Path.Combine(Settings.Folder, "RemovedGames.txt");

	public static bool IsRatingReset(int before, int after)
	{
		if (after < 500)
		{
			return after - before < -500;
		}
		return false;
	}

	public bool Refresh()
	{
		if (seenRemovals != removals)
		{
			seenRemovals = removals;
			lastFileWrite = DateTime.MinValue;
		}
		ReadHdtGames();
		bool inGame = Core.Game.IsBattlegroundsMatch && !Core.Game.IsInMenu;
		if (inGame)
		{
			ManualDuos = null;
		}
		bool duos = (inGame ? Core.Game.IsBattlegroundsDuosMatch : (ManualDuos ?? MenuDuos() ?? allGames.OrderByDescending((SessionGame g) => g.End).FirstOrDefault()?.Duos ?? false));
		CurrentDuos = duos;
		string player = allGames.OrderByDescending((SessionGame g) => g.End).FirstOrDefault((SessionGame g) => g.Player != null)?.Player;
		List<SessionGame> list = (from g in allGames
			where g.Duos == duos && SamePlayer(g.Player, player)
			orderby g.Start
			select g).ToList();
		(int? Rating, DateTime? CachedAt) tuple = ClientRating(duos);
		int? item = tuple.Rating;
		DateTime? item2 = tuple.CachedAt;
		List<SessionGame> sessionGames = GetSessionGames(list, item);
		SessionGame sessionGame = sessionGames.FirstOrDefault();
		SessionGame sessionGame2 = sessionGames.LastOrDefault() ?? list.LastOrDefault();
		int? num = sessionGame2?.RatingAfter;
		int num2;
		if (num.HasValue)
		{
			int valueOrDefault = num.GetValueOrDefault();
			if (!item2.HasValue || sessionGame2.End > item2.Value)
			{
				num2 = valueOrDefault;
				goto IL_01df;
			}
		}
		num2 = item.GetValueOrDefault();
		goto IL_01df;
		IL_01df:
		int num3 = num2;
		int num4 = ((sessionGame == null) ? num3 : ((!sessionGame.SeasonReset) ? sessionGame.Rating : 0));
		if (num3 == 0)
		{
			num3 = num4;
		}
		bool known = item.HasValue || sessionGames.Count > 0 || num3 > 0;
		string text = string.Format("{0}|{1}|{2}|{3}|{4}|{5}", duos, num4, num3, known, RolcsysBGHelper.Game.GameRecorder.WaitingForRating, string.Join(",", sessionGames.Select((SessionGame g) => g.Start.Ticks + ":" + g.HeroName + ":" + g.RatingAfter)));
		bool num5 = text != Signature;
		if (num5)
		{
			Duos = duos;
			RatingStart = num4;
			RatingCurrent = num3;
			RatingKnown = known;
			SessionGames = sessionGames;
			Signature = text;
			Log.Session.Info(string.Format("{0} session: start {1:N0}, current {2:N0} ", duos ? "Duos" : "Solo", num4, num3) + string.Format("({0}{1}), {2} game(s)", (num3 - num4 >= 0) ? "+" : "", num3 - num4, sessionGames.Count));
		}
		return num5;
	}

	private static bool? MenuDuos()
	{
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		if (!EditMode.InBattlegrounds())
		{
			return null;
		}
		if ((DateTime.Now - lastModeRead).TotalSeconds < 1.0)
		{
			return menuDuos;
		}
		lastModeRead = DateTime.Now;
		try
		{
			string text = RolcsysBGHelper.Game.ClientInfo.SelectedBattlegroundsMode();
			bool? flag = ((text == "DUOS") ? new bool?(true) : ((text == "SOLO") ? new bool?(false) : ((bool?)null)));
			if (flag.HasValue && flag != menuDuos)
			{
				Log.Session.Info("Battlegrounds menu: " + text + " picked");
				// Picking a mode in the game wins over the panel's manual switch.
				if (menuDuos.HasValue)
				{
					ManualDuos = null;
				}
			}
			if (flag.HasValue)
			{
				menuDuos = flag;
			}
		}
		catch (Exception ex)
		{
			if (!modeErrorLogged)
			{
				Log.Session.Warn("could not read the Solo/Duos choice in the menu: " + ex.Message);
				modeErrorLogged = true;
			}
		}
		return menuDuos;
	}

	private static List<SessionGame> GetSessionGames(List<SessionGame> sorted, int? clientRating)
	{
		DateTime? sessionStart = null;
		SessionGame sessionGame = null;
		foreach (SessionGame item in sorted)
		{
			if (sessionGame != null && ((item.Start - sessionGame.End).TotalHours >= 2.0 || IsRatingReset(sessionGame.RatingAfterOrCarriedForward, item.Rating)))
			{
				sessionStart = item.Start;
			}
			sessionGame = item;
		}
		List<SessionGame> list = ((!sessionStart.HasValue) ? sorted : sorted.Where((SessionGame g) => g.Start >= sessionStart.Value).ToList());
		if (list.Count > 0)
		{
			SessionGame sessionGame2 = list.Last();
			int num;
			if (clientRating.HasValue)
			{
				int valueOrDefault = clientRating.GetValueOrDefault();
				num = (IsRatingReset(sessionGame2.RatingAfterOrCarriedForward, valueOrDefault) ? 1 : 0);
			}
			else
			{
				num = 0;
			}
			bool flag = (byte)num != 0;
			if ((DateTime.Now - sessionGame2.End).TotalHours >= 2.0 || flag)
			{
				return new List<SessionGame>();
			}
		}
		return list;
	}

	private static IEnumerable<string> GamePaths => new[] { HdtGamesPath, RolcsysBGHelper.Game.GameRecorder.FilePath };

	private void ReadHdtGames()
	{
		try
		{
			DateTime stamp = DateTime.MinValue;
			foreach (string path in GamePaths)
			{
				if (File.Exists(path))
				{
					DateTime t = File.GetLastWriteTimeUtc(path);
					if (t > stamp)
					{
						stamp = t;
					}
				}
			}
			if (stamp == DateTime.MinValue || stamp == lastFileWrite)
			{
				return;
			}
			lastFileWrite = stamp;
			List<SessionGame> list = new List<SessionGame>();
			HashSet<string> hashSet = LoadRemoved();
			foreach (string path in GamePaths)
			{
				if (!File.Exists(path))
				{
					continue;
				}
				XDocument xDocument;
				using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				{
					xDocument = XDocument.Load((Stream)stream);
				}
				foreach (XElement item in xDocument.Root?.Elements("Game") ?? Enumerable.Empty<XElement>())
				{
					if (TryDate((string?)item.Attribute("StartTime"), out var value) && TryDate((string?)item.Attribute("EndTime"), out var value2) && !hashSet.Contains(string.Format("{0:o}|{1}", value, Bool(item, "Duos") ? "duos" : "solo")))
					{
						// HDT may still be running and saving the same game: keep one copy.
						bool duosGame = Bool(item, "Duos");
						if (list.Any((SessionGame g) => g.Duos == duosGame && Math.Abs((g.Start - value).TotalSeconds) < 90.0))
						{
							continue;
						}
						int num = Int(item, "RatingAfter");
						string text = (string?)item.Attribute("Hero");
						list.Add(new SessionGame
						{
							Start = value,
							End = value2,
							HeroId = text,
							HeroName = HeroName(text),
							Rating = Int(item, "Rating"),
							RatingAfter = ((num > 0) ? new int?(num) : ((int?)null)),
							Placement = Int(item, "Placemenent"),
							Duos = duosGame,
							Friendly = Bool(item, "FriendlyGame"),
							Player = (string?)item.Attribute("Player")
						});
					}
				}
			}
			list = list.OrderBy((SessionGame g) => g.Start).ToList();
			FillRatings(list);
			allGames = list;
			Log.Session.Debug($"read {list.Count} game(s) from the game files");
			if (list.Any((SessionGame g) => !string.IsNullOrEmpty(g.HeroId) && g.HeroName == g.HeroId))
			{
				lastFileWrite = DateTime.MinValue;
			}
			SaveHistory(list);
		}
		catch (Exception ex)
		{
			Log.Session.Error("could not read the game files", ex);
		}
	}

	/// <summary>
	/// A new rating that never reached us (app closed too soon) was saved as "no change", or as the rating from a game
	/// earlier: the next game's rating before tells what it really became. Games must be sorted by start.
	/// </summary>
	internal static void FillRatings(List<SessionGame> games)
	{
		foreach (var mode in games.Where(g => !g.Friendly).GroupBy(g => g.Duos))
		{
			var list = mode.ToList();
			for (int i = 0; i < list.Count - 1; i++)
			{
				SessionGame g = list[i], next = list[i + 1];
				bool unsure = g.RatingAfter == null || g.RatingAfter == g.Rating || (i > 0 && g.RatingAfter == list[i - 1].Rating)
					|| Math.Abs(g.RatingAfter.Value - g.Rating) > 500; // no game is worth that much: last season's rating
				// shortcut: a bigger jump means games we never saw (or a new season); a small one is taken as this game's
				if (unsure && g.Rating > 0 && next.Rating > 0 && SamePlayer(g.Player, next.Player) && Math.Abs(next.Rating - g.Rating) <= 300)
				{
					g.RatingAfter = next.Rating;
				}
			}
		}
	}

	private static bool SamePlayer(string a, string b)
	{
		if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
		{
			return true;
		}
		return string.Equals(a.Split('#')[0], b.Split('#')[0], StringComparison.OrdinalIgnoreCase);
	}

	private static bool TryDate(string s, out DateTime value)
	{
		if (!DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out value))
		{
			return DateTime.TryParse(s, out value);
		}
		return true;
	}

	private static int Int(XElement e, string name)
	{
		if (!int.TryParse((string?)e.Attribute(name), out var result))
		{
			return 0;
		}
		return result;
	}

	private static bool Bool(XElement e, string name)
	{
		bool result;
		return bool.TryParse((string?)e.Attribute(name), out result) && result;
	}

	private static (int? Rating, DateTime? CachedAt) ClientRating(bool duos)
	{
		try
		{
			object game = Core.Game;
			object obj = game.GetType().GetProperty("BattlegroundsRatingInfo")?.GetValue(game);
			int? item = null;
			if (obj != null && obj.GetType().GetProperty(duos ? "DuosRating" : "Rating")?.GetValue(obj) is int num)
			{
				// 0 is a real rating when the other mode's rating was read (so the reading worked): a new season.
				bool otherRead = obj.GetType().GetProperty(duos ? "Rating" : "DuosRating")?.GetValue(obj) is int other && other > 0;
				if (num > 0 || num == 0 && otherRead)
				{
					item = num;
				}
			}
			DateTime? item2 = game.GetType().GetProperty("BattlegroundsRatingInfoCachedAt")?.GetValue(game) as DateTime?;
			return (Rating: item, CachedAt: item2);
		}
		catch (Exception ex)
		{
			Log.Session.Debug("client rating not available: " + ex.GetBaseException().Message);
			return (Rating: null, CachedAt: null);
		}
	}

	private static string HeroName(string cardId)
	{
		if (string.IsNullOrEmpty(cardId))
		{
			return "Unknown";
		}
		if (heroNames.TryGetValue(cardId, out var value))
		{
			return value;
		}
		string text = cardId;
		try
		{
			if (getCardFromId == null)
			{
				getCardFromId = typeof(Core).Assembly.GetType("Hearthstone_Deck_Tracker.Hearthstone.Database")?.GetMethods(BindingFlags.Static | BindingFlags.Public).FirstOrDefault((MethodInfo m) => m.Name == "GetCardFromId" && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(string));
			}
			if (getCardFromId != null)
			{
				int num = cardId.IndexOf("_SKIN_", StringComparison.Ordinal);
				text = ((num > 0) ? CardName(cardId.Substring(0, num)) : null);
				if (text == null)
				{
					text = CardName(cardId);
				}
				if (text == null)
				{
					text = cardId;
				}
			}
		}
		catch
		{
		}
		if (text == cardId)
		{
			// Brand-new heroes: the battle simulator's card list usually has them sooner.
			text = Tier7Data.HeroName(cardId) ?? cardId;
		}
		if (text != cardId)
		{
			heroNames[cardId] = text;
		}
		return text;
	}

	private static string CardName(string id)
	{
		try
		{
			ParameterInfo[] parameters = getCardFromId.GetParameters();
			object[] array = new object[parameters.Length];
			array[0] = id;
			for (int i = 1; i < array.Length; i++)
			{
				array[i] = (parameters[i].HasDefaultValue ? parameters[i].DefaultValue : null);
			}
			object obj = getCardFromId.Invoke(null, array);
			string text = (obj?.GetType().GetProperty("LocalizedName")?.GetValue(obj) as string) ?? (obj?.GetType().GetProperty("Name")?.GetValue(obj) as string);
			return (string.IsNullOrWhiteSpace(text) || text.Equals("UNKNOWN", StringComparison.OrdinalIgnoreCase) || text == id) ? null : text;
		}
		catch
		{
			return null;
		}
	}

	internal static void SaveHistory(List<SessionGame> games)
	{
		try
		{
			HashSet<string> known = LoadHistoryKeys();
			// HDT saves the same game with a start up to a minute off: not a new game (same rule as ReadHdtGames)
			var starts = known.Select(k => k.Split('|')).Where(p => TryDate(p[0], out _)).Select(p => { TryDate(p[0], out var at); return (At: at, Duos: p[1] == "duos"); }).ToList();
			List<SessionGame> list = (from g in games
				where !starts.Any(x => x.Duos == g.Duos && Math.Abs((x.At - g.Start).TotalSeconds) < 90.0) && (string.IsNullOrEmpty(g.HeroId) || g.HeroName != g.HeroId)
				orderby g.Start
				select g).ToList();
			// The new rating can reach the client minutes after a game is saved (GameRecorder then fills it in):
			// games already in the history whose rating after has come in since get their line rewritten.
			Dictionary<string, SessionGame> late = (from g in games
				where known.Contains(Key(g)) && g.RatingAfter.HasValue && (string.IsNullOrEmpty(g.HeroId) || g.HeroName != g.HeroId)
				group g by Key(g)).ToDictionary(k => k.Key, k => k.First());
			List<string> list2 = (from l in File.Exists(HistoryPath) ? File.ReadAllLines(HistoryPath).ToList() : new List<string>()
				where l.TrimStart(Array.Empty<char>()).StartsWith("{")
				select l.TrimEnd(Array.Empty<char>()).TrimEnd(new char[1] { ',' })).ToList();
			int updated = 0;
			for (int i = 0; i < list2.Count; i++)
			{
				if (late.TryGetValue(Field(list2[i], "start") + "|" + Field(list2[i], "mode"), out var g) && Number(list2[i], "ratingAfter") != g.RatingAfter)
				{
					list2[i] = ToJson(g);
					updated++;
				}
			}
			if (list.Count != 0 || updated != 0)
			{
				Directory.CreateDirectory(Settings.Folder);
				list2.AddRange(list.Select(ToJson));
				Json.WriteLines(HistoryPath, list2);
				Log.Session.Info($"match history: added {list.Count} game(s), new rating for {updated}, {list2.Count} in total ({HistoryPath})");
				StatsPage.Write();
			}
		}
		catch (Exception ex)
		{
			Log.Session.Error("could not update MatchHistory.json", ex);
		}
	}

	public static List<SavedGame> LoadSavedGames()
	{
		List<SavedGame> list = new List<SavedGame>();
		if (!File.Exists(HistoryPath))
		{
			return list;
		}
		string[] array = File.ReadAllLines(HistoryPath);
		foreach (string line in array)
		{
			string text = Field(line, "start");
			string text2 = Field(line, "mode");
			if (text != null && text2 != null && TryDate(text, out var value))
			{
				list.Add(new SavedGame
				{
					Key = text + "|" + text2,
					Start = value,
					Duos = (text2 == "duos"),
					Hero = (Field(line, "hero") ?? "?"),
					Placement = Number(line, "placement").GetValueOrDefault(),
					Delta = Number(line, "delta"),
					RatingAfter = Number(line, "ratingAfter")
				});
			}
		}
		return list.OrderByDescending((SavedGame g) => g.Start).ToList();
	}

	public static int RemoveGames(ICollection<string> keys)
	{
		if (keys == null || keys.Count == 0)
		{
			return 0;
		}
		Directory.CreateDirectory(Settings.Folder);
		File.AppendAllLines(RemovedPath, keys);
		int num = 0;
		if (File.Exists(HistoryPath))
		{
			List<string> list = new List<string>();
			foreach (string item in from l in File.ReadAllLines(HistoryPath)
				where l.TrimStart(Array.Empty<char>()).StartsWith("{")
				select l)
			{
				string text = Field(item, "start");
				string text2 = Field(item, "mode");
				if (keys.Contains(text + "|" + text2))
				{
					num++;
					continue;
				}
				list.Add(item.Trim().TrimEnd(new char[1] { ',' }));
			}
			Json.WriteLines(HistoryPath, list);
		}
		removals++;
		Log.Session.Info($"match history: removed {num} game(s) by hand");
		StatsPage.Write();
		return num;
	}

	private static HashSet<string> LoadRemoved()
	{
		try
		{
			return File.Exists(RemovedPath) ? new HashSet<string>(from l in File.ReadAllLines(RemovedPath)
				select l.Trim() into l
				where l.Length > 0
				select l) : new HashSet<string>();
		}
		catch (Exception ex)
		{
			Log.Session.Warn("could not read RemovedGames.txt: " + ex.Message);
			return new HashSet<string>();
		}
	}

	private static int? Number(string line, string name)
	{
		string text = "\"" + name + "\":";
		int num = line.IndexOf(text, StringComparison.Ordinal);
		if (num < 0)
		{
			return null;
		}
		int num2 = num + text.Length;
		int i;
		for (i = num2; i < line.Length && (char.IsDigit(line[i]) || line[i] == '-'); i++)
		{
		}
		if (!int.TryParse(line.Substring(num2, i - num2), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			return null;
		}
		return result;
	}

	private static string Key(SessionGame g)
	{
		return string.Format("{0:o}|{1}", g.Start, g.Duos ? "duos" : "solo");
	}

	private static HashSet<string> LoadHistoryKeys()
	{
		HashSet<string> hashSet = new HashSet<string>();
		if (!File.Exists(HistoryPath))
		{
			return hashSet;
		}
		string[] array = File.ReadAllLines(HistoryPath);
		foreach (string line in array)
		{
			string text = Field(line, "start");
			string text2 = Field(line, "mode");
			if (text != null && text2 != null)
			{
				hashSet.Add(text + "|" + text2);
			}
		}
		return hashSet;
	}

	private static string Field(string line, string name)
	{
		string text = "\"" + name + "\":\"";
		int num = line.IndexOf(text, StringComparison.Ordinal);
		if (num < 0)
		{
			return null;
		}
		int num2 = num + text.Length;
		int num3 = line.IndexOf('"', num2);
		if (num3 >= 0)
		{
			return line.Substring(num2, num3 - num2);
		}
		return null;
	}

	private static string ToJson(SessionGame g)
	{
		string text = (g.Delta.HasValue ? g.Delta.Value.ToString(CultureInfo.InvariantCulture) : "null");
		string text2 = (g.RatingAfter.HasValue ? g.RatingAfter.Value.ToString(CultureInfo.InvariantCulture) : "null");
		return "{" + string.Format("\"start\":\"{0:o}\",\"end\":\"{1:o}\",\"mode\":\"{2}\",", g.Start, g.End, g.Duos ? "duos" : "solo") + $"\"heroId\":\"{Escape(g.HeroId)}\",\"hero\":\"{Escape(g.HeroName)}\",\"placement\":{g.Placement}," + string.Format("\"ratingBefore\":{0},\"ratingAfter\":{1},\"delta\":{2},\"friendly\":{3}", g.Rating, text2, text, g.Friendly ? "true" : "false") + "}";
	}

	private static string Escape(string s)
	{
		return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ")
			.Replace("\r", " ");
	}
}
