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
		"# Top compositions: tier | tribe | name | key minions (English card names, comma separated)\r\n" +
		"# Lines starting with # are ignored. The tracker re-reads this file when it changes.\r\n" +
		"S | Undead | APM Undead |\r\n" +
		"S | Elemental | Living Azerite | Living Azerite\r\n" +
		"S | Quilboar | APM Shop Buff |\r\n" +
		"S | Murloc | Keyword Murlocs |\r\n" +
		"S | Beast | Tasty Lobstah | Tasty Lobstah\r\n";

	private static readonly Dictionary<string, int> Tribes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
	{
		{ "Beast", 20 }, { "Demon", 15 }, { "Dragon", 24 }, { "Elemental", 18 }, { "Mech", 17 }, { "Murloc", 14 },
		{ "Naga", 92 }, { "Pirate", 23 }, { "Quilboar", 43 }, { "Undead", 11 }
	};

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
			if (parts.Length > 3)
			{
				foreach (string name in parts[3].Split(',').Select(n => n.Trim()).Where(n => n.Length > 0))
				{
					var card = RolcsysBGHelper.Game.CardDb.ByName(name);
					if (card == null || !comp.Core.Add(card.DbfId))
					{
						continue;
					}
					comp.CoreCards.Add(new GuideCard { Dbf = card.DbfId, Id = card.Id, Name = card.Name, Tier = card.TechLevel, Attack = card.Attack, Health = card.Health });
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
