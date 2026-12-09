using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using BGCompanion;
using Hearthstone_Deck_Tracker.Hearthstone;

namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// Card names and stats from HearthstoneJSON (the public card data HearthSim publishes for every patch).
	/// Downloaded once a day and cached next to the settings, so the app also works offline.
	/// </summary>
	public static class CardDb
	{
		private const string Url = "https://api.hearthstonejson.com/v1/latest/enUS/cards.json";

		private static Dictionary<string, Card> byId = new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase);

		private static Dictionary<int, Card> byDbf = new Dictionary<int, Card>();

		private static Dictionary<string, Card> byName = new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase);

		public static bool Loaded { get; private set; }

		/// <summary>Golden Battlegrounds card id to its normal card id.</summary>
		public static System.Collections.Hashtable TripleToNormal { get; private set; } = new System.Collections.Hashtable();

		public static int Count => byId.Count;

		private static string CachePath => Path.Combine(BGCompanion.Settings.Folder, "cards.json");

		public static Card ById(string id) => id != null && byId.TryGetValue(id, out var c) ? c : null;

		public static Card ByDbf(int dbf) => byDbf.TryGetValue(dbf, out var c) ? c : null;

		public static Card ByName(string name) => name != null && byName.TryGetValue(name, out var c) ? c : null;

		public static IEnumerable<Card> All => byId.Values;

		public static Task LoadAsync() => Task.Run(Load);

		private static void Load()
		{
			try
			{
				bool fresh = File.Exists(CachePath) && (DateTime.Now - File.GetLastWriteTime(CachePath)).TotalHours < 20;
				if (File.Exists(CachePath))
				{
					try
					{
						Parse(File.ReadAllText(CachePath));
						Log.Core.Info($"card data: {Count} cards from the cache");
					}
					catch (Exception ex)
					{
						Log.Core.Warn("card data cache unreadable, downloading again: " + ex.GetBaseException().Message);
					}
				}
				// a cut-off or empty cache loads no cards: get a new copy even if the file is recent
				if (!fresh || Count == 0)
				{
					Download();
				}
			}
			catch (Exception ex)
			{
				Log.Core.Error("card data could not be loaded", ex);
			}
		}

		private static void Download()
		{
			try
			{
				ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
				using var client = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate });
				client.Timeout = TimeSpan.FromSeconds(60);
				client.DefaultRequestHeaders.UserAgent.ParseAdd("RolcsysTavern");
				string json = client.GetStringAsync(Url).GetAwaiter().GetResult();
				Parse(json);
				Directory.CreateDirectory(Path.GetDirectoryName(CachePath));
				Hearthstone_Deck_Tracker.SafeFile.WriteAllText(CachePath, json);
				Log.Core.Info($"card data: downloaded {Count} cards");
			}
			catch (Exception ex)
			{
				Log.Core.Warn("card data download failed, using the cached copy: " + ex.GetBaseException().Message);
			}
		}

		private static void Parse(string json)
		{
			if (!(MiniJson.Parse(json) is object[] list))
			{
				return;
			}
			var ids = new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase);
			var dbfs = new Dictionary<int, Card>();
			var names = new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase);
			foreach (var item in list.OfType<Dictionary<string, object>>())
			{
				var card = new Card
				{
					Id = Str(item, "id"),
					DbfId = Int(item, "dbfId"),
					Name = Str(item, "name"),
					Text = Str(item, "text"),
					Attack = Int(item, "attack"),
					Health = Int(item, "health"),
					Cost = Int(item, "cost"),
					TechLevel = Int(item, "techLevel"),
					GoldenDbfId = Int(item, "battlegroundsPremiumDbfId"),
					Type = Str(item, "type"),
					Races = (item.TryGetValue("races", out var r) && r is object[] races) ? races.OfType<string>().ToArray()
						: (Str(item, "race") is string one ? new[] { one } : new string[0]),
					IsBaconPoolMinion = item.TryGetValue("isBattlegroundsPoolMinion", out var p) && p is bool b && b,
					IsBaconPoolSpell = item.TryGetValue("isBattlegroundsPoolSpell", out var ps) && ps is bool bs && bs,
					IsDuosExclusive = item.TryGetValue("isBattlegroundsDuosExclusive", out var pd) && pd is bool bd && bd,
					IsTimewarp = Int(item, "battlegroundsTimewarpCard") > 0,
					IsBuddy = item.TryGetValue("isBattlegroundsBuddy", out var pb) && pb is bool bb && bb,
					IsQuest = item.TryGetValue("mechanics", out var mech) && mech is object[] mechs && mechs.OfType<string>().Contains("QUEST"),
					NormalDbfId = Int(item, "battlegroundsNormalDbfId"),
					SpellSchool = Str(item, "spellSchool"),
					DarkmoonPrizeTurn = Int(item, "battlegroundsDarkmoonPrizeTurn"),
					AssociatedRaces = (item.TryGetValue("battlegroundsAssociatedRaces", out var ar) && ar is object[] assoc) ? assoc.OfType<string>().ToArray() : new string[0],
					BattlegroundsArmorTier = Int(item, "battlegroundsArmorTier")
				};
				if (string.IsNullOrEmpty(card.Id))
				{
					continue;
				}
				ids[card.Id] = card;
				if (card.DbfId > 0)
				{
					dbfs[card.DbfId] = card;
				}
				if (!string.IsNullOrEmpty(card.Name) && !names.ContainsKey(card.Name))
				{
					names[card.Name] = card;
				}
			}
			var triples = new System.Collections.Hashtable();
			foreach (var item in list.OfType<Dictionary<string, object>>())
			{
				int normalDbf = Int(item, "battlegroundsNormalDbfId");
				string id = Str(item, "id");
				if (normalDbf > 0 && id != null && dbfs.TryGetValue(normalDbf, out var normal))
				{
					triples[id] = normal.Id;
				}
			}
			TripleToNormal = triples;
			byId = ids;
			byDbf = dbfs;
			byName = names;
			Loaded = true;
		}

		private static string Str(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var v) ? v as string : null;

		private static int Int(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var v) && v is double n ? (int)n : 0;

		private static Dictionary<string, string> extraNames;

		/// <summary>
		/// A card's name from the battle simulator's card list (Firestone's, usually updated sooner after a patch),
		/// for cards HearthstoneJSON does not have yet, such as brand-new heroes.
		/// </summary>
		public static string ExtraName(string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return null;
			}
			if (extraNames == null)
			{
				// The file is large: read it once, in the background; names show up as soon as it is loaded.
				extraNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
				Task.Run(() =>
				{
					try
					{
						string path = Path.Combine(SimRuntime.Folder, "sim-cards.json");
						if (File.Exists(path) && MiniJson.Parse(File.ReadAllText(path)) is object[] list)
						{
							var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
							foreach (var item in list.OfType<Dictionary<string, object>>())
							{
								if (item.TryGetValue("id", out var cid) && cid is string key && item.TryGetValue("name", out var n) && n is string name)
								{
									names[key] = name;
								}
							}
							extraNames = names;
						}
					}
					catch (Exception ex)
					{
						Log.Core.Debug("simulator card names unreadable: " + ex.Message);
					}
				});
				return null;
			}
			return extraNames.TryGetValue(id, out string found) ? found : null;
		}
	}
}
