using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BGCompanion;

/// <summary>
/// The top compositions, written by hand (the app downloads none). They live in
/// %AppData%\RolcsysTavern\comps.txt, one comp per line, which can be edited in Notepad:
/// <code>S | Undead | APM Undead | Key minion, Another key minion</code>
/// Key minions are matched by their English card name; a comp without any still shows (by tribe).
/// </summary>
public static class ManualComps
{
	private const string DefaultList =
		"# Top compositions: tier | tribe | name | key minions | add-ons (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. The tracker re-reads this file when it changes.\r\n" +
		"S | Undead | APM Undead |\r\n" +
		"S | Elemental | Living Azerite | Living Azerite\r\n" +
		"S | Quilboar | APM Shop Buff |\r\n" +
		"S | Murloc | Keyword Murlocs |\r\n" +
		"S | Beast | Tasty Lobstah | Tasty Lobster\r\n" +
		"A | Mech | APM Magnetic |\r\n" +
		"A | Undead | Attack Scaling |\r\n" +
		"A | Beast | Leviathan |\r\n" +
		"A | Any | Menagerie |\r\n" +
		"A | Demon | Self Damage |\r\n" +
		"A | Demon | Shop Buff Demons |\r\n" +
		"A | Elemental | Unbound Tempest | Unbound Tempest\r\n" +
		"A | Aberration | APM Deity |\r\n" +
		"A | Beast | Beetles |\r\n" +
		"A | Demon | Deathrattle Shop Buff |\r\n" +
		"A | Aberration | Deathrattle Spells |\r\n" +
		"A | Murloc | Magicfin | Magicfin\r\n" +
		"A | Mech | Magnetics Spells |\r\n" +
		"A | Murloc | Venom Scam |\r\n" +
		"A | Pirate | APM Golden |\r\n" +
		"A | Quilboar | Gem Barrage |\r\n";

	private static readonly Dictionary<string, int> Tribes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
	{
		{ "Beast", 20 }, { "Demon", 15 }, { "Dragon", 24 }, { "Elemental", 18 }, { "Mech", 17 }, { "Murloc", 14 },
		{ "Naga", 92 }, { "Pirate", 23 }, { "Quilboar", 43 }, { "Undead", 11 }, { "Aberration", 126 }
	};

	/// <summary>
	/// How well a board fits a comp: each key minion on the board counts 3, each minion of the comp's tribe 1
	/// (a Menagerie counts the different tribes beyond two). 0 = nothing points to it yet.
	/// </summary>
	public static int Fit(CompGuideInfo comp, List<BoardMinion> board)
	{
		if (board == null || board.Count == 0)
		{
			return 0;
		}
		int score = 3 * comp.Core.Count(dbf => board.Any(m => m.Dbf == dbf));
		string tribe = Tribes.FirstOrDefault(t => t.Value == comp.PrimaryTribe && comp.PrimaryTribe > 0).Key;
		var races = board.Select(m => RolcsysBGHelper.Game.CardDb.ById(m.NormalId ?? m.CardId)?.Races ?? new string[0]).ToList();
		if (tribe != null)
		{
			score += races.Count(r => r.Any(x => string.Equals(x, tribe, StringComparison.OrdinalIgnoreCase) || x == "ALL"));
		}
		else if (comp.Name.IndexOf("Menagerie", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			int distinct = races.SelectMany(r => r).Where(x => x != "ALL" && x != "INVALID").Distinct().Count();
			score += Math.Max(0, distinct - 2);
		}
		return score;
	}

	public static string FilePath => Path.Combine(Hearthstone_Deck_Tracker.Config.AppDataPath, "comps.txt");

	private static DateTime loadedStamp;

	private static int loadedCards = -1;

	private static List<CompGuideInfo> cached;

	private static DateTime lastCheck;

	public static List<CompGuideInfo> Load()
	{
		if (cached != null && (DateTime.UtcNow - lastCheck).TotalSeconds < 2.0)
		{
			return cached;
		}
		lastCheck = DateTime.UtcNow;
		try
		{
			if (!File.Exists(FilePath))
			{
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				File.WriteAllText(FilePath, DefaultList);
			}
			var stamp = File.GetLastWriteTimeUtc(FilePath);
			// Re-read when the file changes, or once the card list has loaded (names become cards then).
			int cards = RolcsysBGHelper.Game.CardDb.Count;
			if (cached != null && stamp == loadedStamp && cards == loadedCards)
			{
				return cached;
			}
			loadedStamp = stamp;
			loadedCards = cards;
			cached = Parse(File.ReadAllLines(FilePath));
			Log.Core.Info($"comps: {cached.Count} from comps.txt");
			return cached;
		}
		catch (Exception ex)
		{
			Log.Core.Error("comps: reading comps.txt failed", ex);
			return cached;
		}
	}

	/// <summary>Writes these minions (by name, normal versions) as the comp's key minions in comps.txt.</summary>
	public static void SetKeyMinions(string compName, List<BoardMinion> board)
	{
		var names = board.Select(m => RolcsysBGHelper.Game.CardDb.ById(m.NormalId ?? m.CardId)?.Name ?? m.Name)
			.Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(7).ToList();
		if (names.Count == 0 || !File.Exists(FilePath))
		{
			return;
		}
		var lines = File.ReadAllLines(FilePath).ToList();
		for (int i = 0; i < lines.Count; i++)
		{
			string[] parts = lines[i].Split('|');
			if (lines[i].TrimStart().StartsWith("#") || parts.Length < 3 || !string.Equals(parts[2].Trim(), compName, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			lines[i] = parts[0].Trim() + " | " + parts[1].Trim() + " | " + parts[2].Trim() + " | " + string.Join(", ", names) + (parts.Length > 4 ? " | " + parts[4].Trim() : "");
			File.WriteAllLines(FilePath, lines);
			lastCheck = DateTime.MinValue;
			Log.Core.Info("comps: key minions of " + compName + " set from the board: " + string.Join(", ", names));
			return;
		}
	}

	private static Dictionary<string, Hearthstone_Deck_Tracker.Hearthstone.Card> poolByName;

	private static int poolCount = -1;

	/// <summary>The Battlegrounds minion with this name (the game has other cards with the same names).</summary>
	private static Hearthstone_Deck_Tracker.Hearthstone.Card Find(string name)
	{
		if (poolByName == null || poolCount != RolcsysBGHelper.Game.CardDb.Count)
		{
			poolCount = RolcsysBGHelper.Game.CardDb.Count;
			poolByName = new Dictionary<string, Hearthstone_Deck_Tracker.Hearthstone.Card>(StringComparer.OrdinalIgnoreCase);
			foreach (var c in RolcsysBGHelper.Game.CardDb.All.Where(c => c.IsBaconPoolMinion && !string.IsNullOrEmpty(c.Name)).OrderBy(c => c.DbfId))
			{
				if (!poolByName.ContainsKey(c.Name))
				{
					poolByName[c.Name] = c;
				}
			}
		}
		return poolByName.TryGetValue(name, out var card) ? card : RolcsysBGHelper.Game.CardDb.ByName(name);
	}

	/// <summary>Splits "A, B, C" into names, keeping names that contain a comma ("Malchezaar, Prince of Dance").</summary>
	private static IEnumerable<string> Names(string text)
	{
		var tokens = text.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
		for (int i = 0; i < tokens.Count; i++)
		{
			if (i + 1 < tokens.Count && Find(tokens[i] + ", " + tokens[i + 1]) != null)
			{
				yield return tokens[i] + ", " + tokens[i + 1];
				i++;
				continue;
			}
			yield return tokens[i];
		}
	}

	/// <summary>The list as text, to send to someone (Export / Copy).</summary>
	public static string ExportText()
	{
		Load();
		return File.Exists(FilePath) ? File.ReadAllText(FilePath) : DefaultList;
	}

	/// <summary>
	/// Replaces the list with someone else's (Import / Paste). The old one is kept as comps.backup.txt.
	/// Returns how many comps it has, or 0 (and changes nothing) when the text is not a comps list.
	/// </summary>
	public static int Import(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return 0;
		}
		var lines = text.Replace("\r\n", "\n").Split('\n').Select(l => l.TrimEnd()).Where(l => !l.TrimStart().StartsWith("```")).ToList();
		int comps = lines.Count(l => !l.TrimStart().StartsWith("#") && l.Split('|').Length >= 3 && l.Split('|')[2].Trim().Length > 0
			&& "SABCD".IndexOf(char.ToUpperInvariant(l.TrimStart().FirstOrDefault())) >= 0);
		if (comps == 0)
		{
			return 0;
		}
		Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
		if (File.Exists(FilePath))
		{
			File.Copy(FilePath, Path.Combine(Path.GetDirectoryName(FilePath), "comps.backup.txt"), true);
		}
		File.WriteAllText(FilePath, string.Join("\r\n", lines).TrimEnd() + "\r\n");
		lastCheck = DateTime.MinValue;
		Log.Core.Info($"comps: imported a list of {comps} comps");
		return comps;
	}

	private static List<CompGuideInfo> Parse(IEnumerable<string> lines)
	{
		var list = new List<CompGuideInfo>();
		foreach (string raw in lines)
		{
			string line = raw.Trim();
			if (line.Length == 0 || line.StartsWith("#"))
			{
				continue;
			}
			string[] parts = line.Split('|').Select(p => p.Trim()).ToArray();
			if (parts.Length < 3 || parts[2].Length == 0)
			{
				continue;
			}
			string letter = parts[0].ToUpperInvariant();
			int tier = "SABCD".IndexOf(letter.Length > 0 ? letter[0] : '?') + 1;
			var comp = new CompGuideInfo
			{
				Name = parts[2],
				Tier = tier,
				Letter = tier > 0 ? letter.Substring(0, 1) : null,
				PrimaryTribe = Tribes.TryGetValue(parts[1], out int race) ? race : 0
			};
			// Column 4: key (core) minions; column 5 (optional): add-ons that go well with them.
			for (int col = 3; col <= 4 && col < parts.Length; col++)
			{
				var ids = col == 3 ? comp.Core : comp.Addon;
				var cards = col == 3 ? comp.CoreCards : comp.AddonCards;
				foreach (string name in Names(parts[col]))
				{
					var card = Find(name);
					if (card == null || comp.Core.Contains(card.DbfId) || !ids.Add(card.DbfId))
					{
						continue;
					}
					cards.Add(new GuideCard { Dbf = card.DbfId, Id = card.Id, Name = card.Name, Tier = card.TechLevel, Attack = card.Attack, Health = card.Health });
				}
			}
			comp.RepId = comp.CoreCards.FirstOrDefault()?.Id;
			comp.Json = "{\"name\":" + Json.Str(comp.Name) + ",\"tier\":" + tier + ",\"letter\":" + Json.Str(comp.Letter)
				+ ",\"repId\":" + Json.Str(comp.RepId) + ",\"coreIds\":[" + string.Join(",", comp.Core) + "],\"addonIds\":[]}";
			list.Add(comp);
		}
		return list;
	}
}
