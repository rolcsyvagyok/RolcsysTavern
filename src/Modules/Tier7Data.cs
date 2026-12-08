using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using Hearthstone_Deck_Tracker.Windows;

namespace BGCompanion;

public static class Tier7Data
{
	public class CombatOdds
	{
		public double Win;

		public double Tie;

		public double Loss;

		public double Lethal;

		public double OpponentLethal;

		public string Json()
		{
			return "{\"win\":" + N(Win) + ",\"tie\":" + N(Tie) + ",\"loss\":" + N(Loss) + ",\"lethal\":" + N(Lethal) + ",\"oppLethal\":" + N(OpponentLethal) + "}";
		}

		private static string N(double v)
		{
			if (!double.IsNaN(v))
			{
				return Math.Round(v, 4).ToString(CultureInfo.InvariantCulture);
			}
			return "null";
		}
	}

	public class GiftOffer
	{
		public BoardMinion Minion;

		public bool Picked;

		public int EntityId;
	}

	private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static Type hdtCoreType;

	private static MethodInfo getAvailableRaces;

	private static IDictionary tripleToNormal;

	private static bool tripleLookupDone;

	private const int CardTypeTrinket = 44;

	private const int TagTrinketSlot = 2921;

	private const int TagNightmareBonus = 3567;

	private const int TagCreatorDbf = 1284;

	private static DateTime lastPartnerDiag = DateTime.MinValue;

	private static string lastOfferDiag;

	private static readonly HashSet<string> unknownHeroes = new HashSet<string>();

	private static List<GameExtra> extrasCache;

	private static DateTime extrasStamp;

	public static string CompsPath => Path.Combine(Settings.Folder, "Tier7Comps.json");

	public static string ExtrasPath => Path.Combine(Settings.Folder, "GameExtras.json");

	private static object Prop(object o, string name)
	{
		if (o == null)
		{
			return null;
		}
		try
		{
			Type type = o.GetType();
			PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null)
			{
				return property.GetValue(o);
			}
			return type.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o);
		}
		catch
		{
			return null;
		}
	}

	public static List<CompGuideInfo> ReadGuides(out string scope)
	{
		scope = null;
		if (hdtCoreType == null)
		{
			hdtCoreType = typeof(Core).Assembly.GetType("Hearthstone_Deck_Tracker.Core");
		}
		object obj = Prop(hdtCoreType?.GetProperty("Overlay", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null), "BattlegroundsCompsGuidesVM");
		if (obj == null)
		{
			// Standalone: the hand-written list (comps.txt).
			scope = "all";
			var manual = ManualComps.Load();
			return manual != null && manual.Count > 0 ? manual : null;
		}
		List<CompGuideInfo> list = new List<CompGuideInfo>();
		if (Prop(obj, "CompsByTier") is IDictionary { Count: >0 } dictionary)
		{
			object obj2 = Prop(obj, "IsPreLobby");
			bool flag = default(bool);
			int num;
			if (obj2 is bool)
			{
				flag = (bool)obj2;
				num = 1;
			}
			else
			{
				num = 0;
			}
			scope = ((((uint)num & (flag ? 1u : 0u)) != 0) ? "all" : "lobby");
			foreach (DictionaryEntry item in dictionary)
			{
				int tier = ((item.Key is int num2) ? num2 : 0);
				string letter = Prop(item.Value, "TierLetter") as string;
				if (!(Prop(item.Value, "Comps") is IEnumerable enumerable))
				{
					continue;
				}
				foreach (object item2 in enumerable)
				{
					AddGuide(list, Prop(item2, "CompGuide"), tier, letter);
				}
			}
		}
		else if (Prop(obj, "Comps") is IEnumerable enumerable2)
		{
			scope = "free";
			foreach (object item3 in enumerable2)
			{
				AddGuide(list, Prop(item3, "CompGuide"), 0, null);
			}
		}
		if (list.Count <= 0)
		{
			return null;
		}
		return list;
	}

	private static void AddGuide(List<CompGuideInfo> list, object guide, int tier, string letter)
	{
		if (guide == null)
		{
			return;
		}
		if (tier == 0 && (Prop(guide, "AdjustedTier") ?? Prop(guide, "Tier")) is int num && num >= 1 && num <= 5)
		{
			tier = num;
			letter = "SABCD"[num - 1].ToString();
		}
		CompGuideInfo compGuideInfo = new CompGuideInfo
		{
			Name = ((Prop(guide, "Name") as string) ?? "?"),
			Tier = tier,
			Letter = letter
		};
		foreach (int item in Ints(Prop(guide, "CoreCards")))
		{
			if (compGuideInfo.Core.Add(item))
			{
				compGuideInfo.CoreCards.Add(Card(item));
			}
		}
		foreach (int item2 in Ints(Prop(guide, "AddonCards")))
		{
			if (compGuideInfo.Addon.Add(item2))
			{
				compGuideInfo.AddonCards.Add(Card(item2));
			}
		}
		object obj = Prop(guide, "RepresentativeCard");
		string text = ((obj is int dbf) ? CardIdFromDbf(dbf) : (obj as string));
		if (string.IsNullOrEmpty(text) && compGuideInfo.Core.Count > 0)
		{
			text = CardIdFromDbf(compGuideInfo.Core.First());
		}
		compGuideInfo.RepId = text;
		compGuideInfo.PrimaryTribe = ((Prop(guide, "PrimaryTribe") is int num2) ? num2 : 0);
		compGuideInfo.Difficulty = ((Prop(guide, "Difficulty") is int num3) ? num3 : 0);
		StringBuilder stringBuilder = new StringBuilder("{");
		stringBuilder.Append("\"name\":").Append(Json.Str(compGuideInfo.Name)).Append(",\"tier\":")
			.Append(tier)
			.Append(",\"letter\":")
			.Append(Json.Str(letter))
			.Append(",\"repId\":")
			.Append(Json.Str(text))
			.Append(",\"coreIds\":")
			.Append(IdArray(compGuideInfo.Core))
			.Append(",\"addonIds\":")
			.Append(IdArray(compGuideInfo.Addon))
			.Append(",\"guide\":");
		Json.Write(stringBuilder, guide, 4);
		stringBuilder.Append('}');
		compGuideInfo.Json = stringBuilder.ToString();
		list.Add(compGuideInfo);
	}

	private static IEnumerable<int> Ints(object value)
	{
		if (!(value is IEnumerable enumerable) || value is string)
		{
			yield break;
		}
		foreach (object item in enumerable)
		{
			if (item is int)
			{
				yield return (int)item;
			}
			else if (item is long num)
			{
				yield return (int)num;
			}
		}
	}

	private static string IdArray(IEnumerable<int> dbfs)
	{
		return "[" + string.Join(",", (from id in dbfs.Select(CardIdFromDbf)
			where id != null
			select id).Select(Json.Str)) + "]";
	}

	private static int EnumNumber(object value)
	{
		try
		{
			return (value != null) ? Convert.ToInt32(value, CultureInfo.InvariantCulture) : 0;
		}
		catch
		{
			return 0;
		}
	}

	private static GuideCard Card(int dbf)
	{
		GuideCard guideCard = new GuideCard
		{
			Dbf = dbf,
			Name = "Card " + dbf
		};
		try
		{
			Card cardFromDbfId = Database.GetCardFromDbfId(dbf, false);
			if (cardFromDbfId != null)
			{
				guideCard.Id = cardFromDbfId.Id;
				guideCard.Name = cardFromDbfId.Name ?? guideCard.Name;
				guideCard.Tier = cardFromDbfId.TechLevel;
				guideCard.Attack = cardFromDbfId.Attack;
				guideCard.Health = cardFromDbfId.Health;
				guideCard.Race1 = EnumNumber(Prop(cardFromDbfId, "RaceEnum"));
				guideCard.Race2 = EnumNumber(Prop(cardFromDbfId, "SecondaryRaceEnum"));
			}
		}
		catch
		{
		}
		return guideCard;
	}

	private static string CardIdFromDbf(int dbf)
	{
		try
		{
			Card cardFromDbfId = Database.GetCardFromDbfId(dbf, false);
			return (cardFromDbfId != null) ? cardFromDbfId.Id : null;
		}
		catch
		{
			return null;
		}
	}

	public static bool SaveGuides(List<CompGuideInfo> guides, string scope, ref string lastSignature)
	{
		string text = scope + "|" + string.Join(";", guides.Select((CompGuideInfo g) => g.Letter + ":" + g.Name));
		if (text == lastSignature)
		{
			return false;
		}
		lastSignature = text;
		if (scope != "all" && File.Exists(CompsPath) && File.ReadAllText(CompsPath).Contains("\"scope\":\"all\""))
		{
			return false;
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("{\"capturedAt\":").Append(Json.Str(DateTime.Now.ToString("o"))).Append(",\"scope\":")
			.Append(Json.Str(scope))
			.Append(",\"comps\":[\n");
		for (int num = 0; num < guides.Count; num++)
		{
			stringBuilder.Append("  ").Append(guides[num].Json).Append((num < guides.Count - 1) ? ",\n" : "\n");
		}
		stringBuilder.Append("]}\n");
		Directory.CreateDirectory(Settings.Folder);
		File.WriteAllText(CompsPath, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		return true;
	}

	public static List<LobbyComp> ReadLobbyComps()
	{
		if (!(Prop(Prop(Core.Game, "BattlegroundsSessionViewModel"), "CompositionStats") is IEnumerable enumerable))
		{
			return null;
		}
		List<LobbyComp> list = new List<LobbyComp>();
		foreach (object item in enumerable)
		{
			if (Prop(item, "Name") is string name)
			{
				list.Add(new LobbyComp
				{
					Name = name,
					FirstPlace = ((Prop(item, "FirstPlacePercent") is double num) ? num : 0.0),
					AvgPlace = ParseNumber(Prop(item, "AvgPlacement") as string)
				});
			}
		}
		if (list.Count <= 0)
		{
			return null;
		}
		return list;
	}

	public static string LobbyCompsJson(List<LobbyComp> comps)
	{
		if (comps != null)
		{
			return "[" + string.Join(",", comps.Select((LobbyComp c) => "{\"name\":" + Json.Str(c.Name) + ",\"firstPlace\":" + Json.Num(c.FirstPlace) + ",\"avgPlace\":" + Json.Num(c.AvgPlace) + "}")) + "]";
		}
		return "null";
	}

	public static HashSet<int> LobbyRaces()
	{
		try
		{
			if (getAvailableRaces == null)
			{
				getAvailableRaces = typeof(Core).Assembly.GetType("Hearthstone_Deck_Tracker.Hearthstone.BattlegroundsUtils")?.GetMethods(BindingFlags.Static | BindingFlags.Public).FirstOrDefault((MethodInfo m) => m.Name == "GetAvailableRaces" && m.GetParameters().Length == 0);
			}
			if (!(getAvailableRaces?.Invoke(null, null) is IEnumerable source))
			{
				return null;
			}
			// (Tribe names in the standalone app, numbers under HDT.)
			HashSet<int> hashSet = new HashSet<int>(from object r in source
				let n = r is string name ? (Enum.TryParse(name, true, out HearthDb.Enums.Race race) ? (int)race : -1) : Convert.ToInt32(r, CultureInfo.InvariantCulture)
				where n >= 0
				select n);
			return (hashSet.Count > 0) ? hashSet : null;
		}
		catch
		{
			return null;
		}
	}

	public static int CoreOnBoard(CompGuideInfo comp, List<BoardMinion> board)
	{
		return comp.Core.Count((int dbf) => board.Any((BoardMinion m) => m.Dbf == dbf));
	}

	private static double ParseNumber(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return 0.0;
		}
		double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var result);
		return result;
	}

	public static List<BoardMinion> ReadBoard()
	{
		GameV2 game = Core.Game;
		return ReadMinions((game != null) ? game.Player : null);
	}

	/// <summary>The minions in our hand (a bought minion lands there first), by their normal (non-golden) dbf id.</summary>
	public static List<int> ReadHandMinionDbfs()
	{
		var list = new List<int>();
		try
		{
			var hand = Core.Game?.Player?.Hand?.ToList();
			if (hand == null)
			{
				return list;
			}
			foreach (Entity e in hand)
			{
				if (string.IsNullOrEmpty(e.CardId) || !e.IsMinion)
				{
					continue;
				}
				Card card = Database.GetCardFromId(NormalId(e.CardId));
				if (card != null && card.DbfId != 0)
				{
					list.Add(card.DbfId);
				}
			}
		}
		catch (InvalidOperationException)
		{
			// (The entity list changed while it was read.)
		}
		return list;
	}

	public static List<BoardMinion> ReadOpponentBoard()
	{
		GameV2 game = Core.Game;
		return ReadMinions((game != null) ? game.Opponent : null);
	}

	public static bool InCombat()
	{
		object obj = Prop(Core.Game, "IsBattlegroundsCombatPhase");
		bool flag = default(bool);
		int num;
		if (obj is bool)
		{
			flag = (bool)obj;
			num = 1;
		}
		else
		{
			num = 0;
		}
		return (byte)((uint)num & (flag ? 1u : 0u)) != 0;
	}

	public static string OpponentHeroId()
	{
		Entity obj = OpponentHero();
		if (obj == null)
		{
			return null;
		}
		return obj.CardId;
	}

	/// <summary>
	/// The opponent's fighting hero (null when there is none, e.g. in the shop). Found among all entities in play, as the
	/// battle simulator does: the copy isn't in opponent.Board, and falling back to Bob's hero saved "Bartender Bob" as every foe.
	/// </summary>
	public static Entity OpponentHero()
	{
		Player opponent = Core.Game?.Opponent;
		return (opponent == null) ? null : FightingHero(opponent.Id);
	}

	/// <summary>The newest hero in play under this controller, not Bob's own.</summary>
	public static Entity FightingHero(int controller)
	{
		try
		{
			return Core.Game.Entities.Values
				.Where((Entity e) => e.IsHero && e.IsInPlay && e.Controller == controller && !(e.CardId ?? "").StartsWith("TB_BaconShopBob", StringComparison.Ordinal))
				.OrderByDescending((Entity e) => e.Id)
				.FirstOrDefault();
		}
		catch (InvalidOperationException)
		{
			return null;
		}
	}

	/// <summary>
	/// Duos fight where your teammate's board is the one on your side of the table: then the friendly minions are theirs.
	/// </summary>
	public static bool TeammateFighting()
	{
		GameV2 game = Core.Game;
		if (game == null || !game.IsBattlegroundsDuosMatch || !InCombat() || game.Player == null)
		{
			return false;
		}
		Entity hero = FightingHero(game.Player.Id);
		int pid = (hero == null) ? 0 : TileLabels.Tag(hero, "PLAYER_ID");
		return pid > 0 && pid != game.Player.Id;
	}

	/// <summary>The current fight's odds from our battle simulator (null until it has finished).</summary>
	public static CombatOdds ReadBobsBuddy()
	{
		var r = RolcsysBGHelper.Game.BattleCapture.Current;
		if (r == null || !r.Done || r.Error != null)
		{
			return null;
		}
		return new CombatOdds
		{
			Win = r.Win,
			Tie = r.Tie,
			Loss = r.Loss,
			Lethal = r.WinLethal,
			OpponentLethal = r.LossLethal
		};
	}

	public static int MyHeroPool()
	{
		try
		{
			GameV2 game = Core.Game;
			object obj;
			if (game == null)
			{
				obj = null;
			}
			else
			{
				Player player = game.Player;
				obj = ((player == null) ? null : player.Board?.FirstOrDefault((Func<Entity, bool>)((Entity e) => e.IsHero)));
			}
			Entity val = (Entity)obj;
			return (val == null) ? (-1) : (val.Health + TileLabels.TagById(val, 292));
		}
		catch (InvalidOperationException)
		{
			return -1;
		}
	}

	public static int OpponentHeroPool()
	{
		Entity val = OpponentHero();
		if (val != null)
		{
			return val.Health + TileLabels.TagById(val, 292);
		}
		return -1;
	}

	public static int OpponentPlayerId()
	{
		Entity val = OpponentHero();
		if (val != null)
		{
			return TileLabels.Tag(val, "PLAYER_ID");
		}
		return 0;
	}

	public static List<Trinket> ReadMyTrinkets()
	{
		GameV2 game = Core.Game;
		return ReadTrinkets((game != null) ? game.Player : null);
	}

	public static List<Trinket> ReadOpponentTrinkets()
	{
		GameV2 game = Core.Game;
		return ReadTrinkets((game != null) ? game.Opponent : null);
	}

	private static List<Trinket> ReadTrinkets(Player player)
	{
		List<Trinket> list = new List<Trinket>();
		if (player == null)
		{
			return list;
		}
		try
		{
			foreach (Entity item in player.Board.Where((Entity x) => TileLabels.TagById(x, 202) == 44))
			{
				Trinket trinket = Trinket.FromCardId(item.CardId, TileLabels.TagById(item, 2921));
				if (trinket != null)
				{
					list.Add(trinket);
				}
			}
		}
		catch (InvalidOperationException)
		{
		}
		return list.OrderBy((Trinket t) => (t.Slot != 0) ? t.Slot : 9).ToList();
	}

	public static List<Trinket> ReadPartnerTrinkets()
	{
		object obj = Prop(Core.Game, "BattlegroundsDuosBoardState");
		if (obj != null)
		{
			object obj2 = Prop(obj, "IsViewingTeammate");
			if (obj2 is bool && (bool)obj2)
			{
				if (!(Prop(obj, "Entities") is IEnumerable enumerable))
				{
					return null;
				}
				Player player = Core.Game.Player;
				int num = ((player != null) ? player.Id : 0);
				List<Trinket> list = new List<Trinket>();
				foreach (object item in enumerable)
				{
					obj2 = Prop(item, "Tags");
					IDictionary tags = obj2 as IDictionary;
					if (tags != null && Tag(50) == num && Tag(49) == 1 && Tag(202) == 44)
					{
						Trinket trinket = Trinket.FromCardId(Prop(item, "CardId") as string, Tag(2921));
						if (trinket != null)
						{
							list.Add(trinket);
						}
					}
					int Tag(int id)
					{
						if (!tags.Contains(id))
						{
							return 0;
						}
						return Convert.ToInt32(tags[id], CultureInfo.InvariantCulture);
					}
				}
				return list.OrderBy((Trinket t) => (t.Slot != 0) ? t.Slot : 9).ToList();
			}
		}
		return null;
	}

	private static List<BoardMinion> ReadMinions(Player player)
	{
		List<BoardMinion> list = new List<BoardMinion>();
		if (player == null)
		{
			return list;
		}
		List<Entity> list2;
		try
		{
			list2 = player.Minions.OrderBy((Entity m) => TileLabels.TagById(m, 263)).ToList();
		}
		catch (InvalidOperationException)
		{
			return list;
		}
		List<Entity> source;
		try
		{
			source = Core.Game.Entities.Values.Where((Entity x) => TileLabels.TagById(x, 3567) > 0 && TileLabels.TagById(x, 40) > 0).ToList();
		}
		catch (InvalidOperationException)
		{
			source = new List<Entity>();
		}
		foreach (Entity item in list2)
		{
			string cardId = item.CardId;
			if (string.IsNullOrEmpty(cardId))
			{
				continue;
			}
			string text = NormalId(cardId);
			Card cardFromId = Database.GetCardFromId(text);
			BoardMinion boardMinion = new BoardMinion
			{
				CardId = cardId,
				NormalId = text,
				Golden = (text != cardId),
				Dbf = ((cardFromId != null) ? cardFromId.DbfId : 0),
				Name = (((cardFromId != null) ? cardFromId.Name : null) ?? cardId),
				Attack = item.Attack,
				Health = item.Health
			};
			boardMinion.SetCard(cardFromId);
			Entity entity = item;
			try
			{
				boardMinion.SetKeywords((int t) => TileLabels.TagById(entity, t));
			}
			catch
			{
			}
			foreach (Entity item2 in from x in source
				where TileLabels.TagById(x, 40) == entity.Id
				orderby x.Id
				select x)
			{
				DarkGift darkGift = DarkGift.FromDbf(TileLabels.TagById(item2, 1284));
				if (darkGift != null)
				{
					boardMinion.Gifts.Add(darkGift);
				}
			}
			list.Add(boardMinion);
		}
		return list;
	}

	public static List<BoardMinion> ReadPartnerBoard()
	{
		object obj = Prop(Core.Game, "BattlegroundsDuosBoardState");
		if (obj != null)
		{
			object obj2 = Prop(obj, "IsViewingTeammate");
			if (obj2 is bool && (bool)obj2)
			{
				if (!(Prop(obj, "Entities") is IEnumerable enumerable))
				{
					return null;
				}
				Player player = Core.Game.Player;
				int num = ((player != null) ? player.Id : 0);
				List<(int, BoardMinion)> list = new List<(int, BoardMinion)>();
				foreach (object item in enumerable)
				{
					obj2 = Prop(item, "Tags");
					IDictionary tags = obj2 as IDictionary;
					if (tags == null || Tag(50) != num || Tag(49) != 1 || Tag(202) != 4)
					{
						continue;
					}
					string text = Prop(item, "CardId") as string;
					if (string.IsNullOrEmpty(text))
					{
						continue;
					}
					string text2 = NormalId(text);
					Card cardFromId = Database.GetCardFromId(text2);
					BoardMinion boardMinion = new BoardMinion
					{
						CardId = text,
						NormalId = text2,
						Golden = (text2 != text),
						Dbf = ((cardFromId != null) ? cardFromId.DbfId : 0),
						Name = (((cardFromId != null) ? cardFromId.Name : null) ?? text),
						Attack = Tag(47),
						Health = Tag(45) - Tag(44)
					};
					boardMinion.SetCard(cardFromId);
					boardMinion.SetKeywords(Tag);
					if (Prop(item, "Attachments") is IEnumerable enumerable2)
					{
						List<(int, DarkGift)> list2 = new List<(int, DarkGift)>();
						foreach (object item2 in enumerable2)
						{
							obj2 = Prop(item2, "Tags");
							IDictionary at = obj2 as IDictionary;
							if (at != null && ATag(3567) > 0)
							{
								DarkGift darkGift = DarkGift.FromDbf(ATag(1284));
								if (darkGift != null)
								{
									list2.Add((ATag(53), darkGift));
								}
							}
							int ATag(int t)
							{
								if (!at.Contains(t))
								{
									return 0;
								}
								return Convert.ToInt32(at[t], CultureInfo.InvariantCulture);
							}
						}
						boardMinion.Gifts.AddRange(from f in list2
							orderby f.Item1
							select f.Item2);
					}
					list.Add((Tag(263), boardMinion));
					int Tag(int id)
					{
						if (!tags.Contains(id))
						{
							return 0;
						}
						return Convert.ToInt32(tags[id], CultureInfo.InvariantCulture);
					}
				}
				if (list.Count == 0 && DateTime.Now - lastPartnerDiag > TimeSpan.FromSeconds(30.0))
				{
					lastPartnerDiag = DateTime.Now;
					List<object> list3 = enumerable.Cast<object>().ToList();
					object obj3 = list3.FirstOrDefault();
					Log.Tier7.Info($"partner board: viewing, {list3.Count} entities but no minions read; " + "entity type " + (obj3?.GetType().FullName ?? "-") + ", members " + ((obj3 == null) ? "-" : string.Join(",", (from m in obj3.GetType().GetMembers(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
						select m.Name).Distinct().Take(30))) + ", " + string.Format("my id {0}, controllers {1}", num, string.Join(",", list3.Select((object e) => (!(Prop(e, "Tags") is IDictionary dictionary) || !dictionary.Contains(50)) ? "?" : dictionary[50]?.ToString()).Distinct())));
				}
				return (from x in list
					orderby x.Item1
					select x.Item2).ToList();
			}
		}
		return null;
	}

	public static List<GiftOffer> ReadPartnerGiftOffers()
	{
		object obj = Prop(Core.Game, "BattlegroundsDuosBoardState");
		if (obj != null)
		{
			object obj2 = Prop(obj, "IsViewingTeammate");
			if (obj2 is bool && (bool)obj2)
			{
				if (!(Prop(obj, "Entities") is IEnumerable enumerable))
				{
					return null;
				}
				Player player = Core.Game.Player;
				int num = ((player != null) ? player.Id : 0);
				List<GiftOffer> list = new List<GiftOffer>();
				Dictionary<string, int> dictionary = new Dictionary<string, int>();
				foreach (object item in enumerable)
				{
					obj2 = Prop(item, "Tags");
					IDictionary tags = obj2 as IDictionary;
					if (tags == null)
					{
						continue;
					}
					string key = $"z{Tag(49)}/t{Tag(202)}";
					dictionary[key] = ((!dictionary.TryGetValue(key, out var value)) ? 1 : (value + 1));
					if (Tag(50) != num || Tag(202) != 4 || Tag(49) == 1)
					{
						continue;
					}
					List<(int, DarkGift)> list2 = new List<(int, DarkGift)>();
					if (Prop(item, "Attachments") is IEnumerable enumerable2)
					{
						foreach (object item2 in enumerable2)
						{
							obj2 = Prop(item2, "Tags");
							IDictionary at = obj2 as IDictionary;
							if (at != null && ATag(3567) > 0)
							{
								DarkGift darkGift = DarkGift.FromDbf(ATag(1284));
								if (darkGift != null)
								{
									list2.Add((ATag(53), darkGift));
								}
							}
							int ATag(int t)
							{
								if (!at.Contains(t))
								{
									return 0;
								}
								return Convert.ToInt32(at[t], CultureInfo.InvariantCulture);
							}
						}
					}
					if (list2.Count != 0)
					{
						string text = Prop(item, "CardId") as string;
						string text2 = NormalId(text ?? "");
						Card val = (string.IsNullOrEmpty(text) ? null : Database.GetCardFromId(text2));
						BoardMinion boardMinion = new BoardMinion
						{
							CardId = text,
							NormalId = text2,
							Golden = (text2 != text),
							Name = (((val != null) ? val.Name : null) ?? text ?? "?"),
							Attack = Tag(47),
							Health = Tag(45) - Tag(44)
						};
						boardMinion.SetCard(val);
						boardMinion.Gifts.AddRange(from g in list2
							orderby g.Item1
							select g.Item2);
						list.Add(new GiftOffer
						{
							Minion = boardMinion,
							Picked = (Tag(49) == 3),
							EntityId = Tag(53)
						});
					}
					int Tag(int id)
					{
						if (!tags.Contains(id))
						{
							return 0;
						}
						return Convert.ToInt32(tags[id], CultureInfo.InvariantCulture);
					}
				}
				string text3 = string.Format("zones {0}; gifted minions off the board: {1}", string.Join(" ", from z in dictionary
					orderby z.Key
					select z.Key + "=" + z.Value), list.Count);
				if (text3 != lastOfferDiag)
				{
					lastOfferDiag = text3;
					Log.Tier7.Debug("partner Dark Discovery: " + text3);
				}
				if (list.Count == 0)
				{
					return null;
				}
				List<GiftOffer> list3 = list.OrderByDescending((GiftOffer o) => o.EntityId).ToList();
				int top = list3[0].EntityId;
				return (from o in list3.Where((GiftOffer o) => top - o.EntityId <= 12).Take(4)
					orderby o.EntityId
					select o).ToList();
			}
		}
		return null;
	}

	public static string HeroName(string cardId)
	{
		if (string.IsNullOrEmpty(cardId))
		{
			return null;
		}
		List<string> list = new List<string> { cardId };
		int num = cardId.IndexOf("_SKIN_", StringComparison.Ordinal);
		if (num > 0)
		{
			list.Insert(0, cardId.Substring(0, num));
		}
		Match match = Regex.Match(cardId, "^(.*?_HERO_\\d+)");
		if (match.Success)
		{
			list.Add(match.Groups[1].Value);
		}
		foreach (string item in list.Distinct())
		{
			try
			{
				Card cardFromId = Database.GetCardFromId(item);
				string text = ((cardFromId != null) ? cardFromId.Name : null);
				if (!string.IsNullOrWhiteSpace(text) && text != "UNKNOWN")
				{
					return text;
				}
			}
			catch
			{
			}
		}
		foreach (string item2 in list.Distinct())
		{
			string extra = RolcsysBGHelper.Game.CardDb.ExtraName(item2);
			if (!string.IsNullOrWhiteSpace(extra))
			{
				return extra;
			}
		}
		if (unknownHeroes.Add(cardId))
		{
			Log.Tier7.Warn("hero name not found for card id " + cardId);
		}
		return null;
	}

	private static string NormalId(string id)
	{
		if (!tripleLookupDone)
		{
			tripleLookupDone = true;
			try
			{
				tripleToNormal = RolcsysBGHelper.Game.CardDb.Loaded ? RolcsysBGHelper.Game.CardDb.TripleToNormal : null;
				tripleLookupDone = tripleToNormal != null;
				Log.Tier7.Debug("golden lookup " + ((tripleToNormal != null) ? (tripleToNormal.Count + " cards") : "not found"));
			}
			catch (Exception ex)
			{
				Log.Tier7.Error("golden lookup failed", ex);
			}
		}
		if (tripleToNormal == null || !tripleToNormal.Contains(id))
		{
			return id;
		}
		return (tripleToNormal[id] as string) ?? id;
	}

	public static CompGuideInfo Classify(List<BoardMinion> board, List<CompGuideInfo> guides, out int score)
	{
		score = 0;
		if (guides == null || board.Count == 0)
		{
			return null;
		}
		CompGuideInfo compGuideInfo = null;
		foreach (CompGuideInfo guide in guides)
		{
			int num = board.Sum((BoardMinion m) => (!guide.Core.Contains(m.Dbf)) ? (guide.Addon.Contains(m.Dbf) ? 1 : 0) : 3);
			if (num > score || (num == score && compGuideInfo != null && num > 0 && guide.Tier > 0 && guide.Tier < compGuideInfo.Tier))
			{
				score = num;
				compGuideInfo = guide;
			}
		}
		if (score < 3)
		{
			return null;
		}
		return compGuideInfo;
	}

	public static string BoardJson(List<BoardMinion> board)
	{
		return "[" + string.Join(",", board.Select((BoardMinion m) => "{\"id\":" + Json.Str(m.CardId) + ",\"normalId\":" + Json.Str(m.NormalId) + ",\"dbf\":" + m.Dbf + ",\"name\":" + Json.Str(m.Name) + ",\"golden\":" + (m.Golden ? "true" : "false") + ",\"attack\":" + m.Attack + ",\"health\":" + m.Health + ",\"tier\":" + m.Tier + ",\"baseAttack\":" + m.BaseAttack + ",\"baseHealth\":" + m.BaseHealth + (m.Taunt ? ",\"taunt\":true" : "") + ((m.DivineShield > 0) ? (",\"divineShield\":" + m.DivineShield) : "") + (m.Reborn ? ",\"reborn\":true" : "") + (m.Deathrattle ? ",\"deathrattle\":true" : "") + (m.Poisonous ? ",\"poisonous\":true" : "") + (m.Venomous ? ",\"venomous\":true" : "") + (m.Rally ? ",\"rally\":true" : "") + ((m.Gifts != null && m.Gifts.Count > 0) ? (",\"gifts\":[" + string.Join(",", m.Gifts.Select((DarkGift g) => "{\"dbf\":" + g.Dbf + ",\"id\":" + Json.Str(g.CardId) + ",\"name\":" + Json.Str(g.Name) + ",\"text\":" + Json.Str(g.Text) + "}")) + "]") : "") + "}")) + "]";
	}

	public static List<GameExtra> LoadExtras()
	{
		if (!File.Exists(ExtrasPath))
		{
			return new List<GameExtra>();
		}
		DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(ExtrasPath);
		if (extrasCache != null && lastWriteTimeUtc == extrasStamp)
		{
			return extrasCache;
		}
		List<GameExtra> list = new List<GameExtra>();
		try
		{
			string text;
			using (FileStream stream = new FileStream(ExtrasPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
			{
				using StreamReader streamReader = new StreamReader(stream);
				text = streamReader.ReadToEnd();
			}
			if (MiniJson.Parse(text) is object[] source)
			{
				bool flag = default(bool);
				foreach (Dictionary<string, object> item2 in source.OfType<Dictionary<string, object>>())
				{
					if (!TryTime(item2, "start", out var utc) || !TryTime(item2, "end", out var utc2))
					{
						continue;
					}
					object value;
					object value2;
					object value3;
					GameExtra gameExtra = new GameExtra
					{
						StartUtc = utc,
						EndUtc = utc2,
						Duos = ((item2.TryGetValue("mode", out value) ? (value as string) : null) == "duos"),
						Comp = (item2.TryGetValue("comp", out value2) ? (value2 as string) : null),
						CompTier = (item2.TryGetValue("compTier", out value3) ? (value3 as string) : null)
					};
					gameExtra.Board = ParseBoard(item2.TryGetValue("board", out var value4) ? value4 : null) ?? new List<BoardMinion>();
					gameExtra.LobbyAvg = Int(item2, "lobbyAvg");
					gameExtra.MyMmr = Int(item2, "myMmr");
					if (item2.TryGetValue("partner", out var value5) && value5 is Dictionary<string, object> dictionary)
					{
						gameExtra.PartnerName = (dictionary.TryGetValue("name", out var value6) ? (value6 as string) : null);
						gameExtra.PartnerHero = (dictionary.TryGetValue("hero", out var value7) ? (value7 as string) : null);
						gameExtra.PartnerMmr = Int(dictionary, "mmr");
						gameExtra.PartnerBoard = ParseBoard(dictionary.TryGetValue("board", out var value8) ? value8 : null);
					}
					if (item2.TryGetValue("lastFight", out var value9) && value9 is Dictionary<string, object> dictionary2)
					{
						gameExtra.LastFightName = (dictionary2.TryGetValue("name", out var value10) ? (value10 as string) : null);
						gameExtra.LastFightHero = (dictionary2.TryGetValue("hero", out var value11) ? (value11 as string) : null);
						gameExtra.LastFightTurn = Int(dictionary2, "turn");
						gameExtra.LastFightMmr = Int(dictionary2, "mmr");
						int num;
						if (dictionary2.TryGetValue("known", out var value12))
						{
							if (value12 is bool)
							{
								flag = (bool)value12;
								num = 1;
							}
							else
							{
								num = 0;
							}
						}
						else
						{
							num = 0;
						}
						gameExtra.LastFightKnown = (byte)((uint)num & (flag ? 1u : 0u)) != 0;
						if (dictionary2.TryGetValue("odds", out var value13) && value13 is Dictionary<string, object> item)
						{
							gameExtra.LastFightWin = Dbl(item, "win");
							gameExtra.LastFightTie = Dbl(item, "tie");
							gameExtra.LastFightLoss = Dbl(item, "loss");
						}
						gameExtra.LastFightBoard = ParseBoard(dictionary2.TryGetValue("board", out var value14) ? value14 : null);
					}
					list.Add(gameExtra);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Tier7.Error("could not read GameExtras.json", ex);
		}
		extrasCache = list;
		extrasStamp = lastWriteTimeUtc;
		return list;
	}

	private static double Dbl(Dictionary<string, object> item, string key)
	{
		if (!item.TryGetValue(key, out var value) || value == null)
		{
			return double.NaN;
		}
		return Convert.ToDouble(value, CultureInfo.InvariantCulture);
	}

	private static int Int(Dictionary<string, object> item, string key)
	{
		if (!item.TryGetValue(key, out var value) || value == null)
		{
			return 0;
		}
		return Convert.ToInt32(value, CultureInfo.InvariantCulture);
	}

	private static List<BoardMinion> ParseBoard(object value)
	{
		if (!(value is object[] source))
		{
			return null;
		}
		object value3;
		object value4;
		object value5;
		object value6;
		object value7;
		object value8;
		object value2;
		return (from m in source.OfType<Dictionary<string, object>>()
			select new BoardMinion
			{
				CardId = (m.TryGetValue("id", out value2) ? (value2 as string) : null),
				NormalId = (m.TryGetValue("normalId", out value3) ? (value3 as string) : null),
				Name = (m.TryGetValue("name", out value4) ? (value4 as string) : "?"),
				Golden = Flag(m, "golden"),
				Dbf = Int(m, "dbf"),
				Attack = Int(m, "attack"),
				Health = Int(m, "health"),
				Tier = Int(m, "tier"),
				BaseAttack = Int(m, "baseAttack"),
				BaseHealth = Int(m, "baseHealth"),
				Taunt = Flag(m, "taunt"),
				DivineShield = Int(m, "divineShield"),
				Reborn = Flag(m, "reborn"),
				Deathrattle = Flag(m, "deathrattle"),
				Poisonous = Flag(m, "poisonous"),
				Venomous = Flag(m, "venomous"),
				Rally = Flag(m, "rally"),
				Gifts = ((m.TryGetValue("gifts", out value5) && value5 is object[] source2) ? (from x in source2.OfType<Dictionary<string, object>>()
					select new DarkGift
					{
						Dbf = Int(x, "dbf"),
						CardId = (x.TryGetValue("id", out value6) ? (value6 as string) : null),
						Name = (x.TryGetValue("name", out value7) ? (value7 as string) : null),
						Text = (x.TryGetValue("text", out value8) ? (value8 as string) : null)
					}).ToList() : new List<DarkGift>())
			}).ToList();
		static bool Flag(Dictionary<string, object> m, string key)
		{
			bool flag = default(bool);
			int num;
			if (m.TryGetValue(key, out object value2))
			{
				if (value2 is bool)
				{
					flag = (bool)value2;
					num = 1;
				}
				else
				{
					num = 0;
				}
			}
			else
			{
				num = 0;
			}
			return (byte)((uint)num & (flag ? 1u : 0u)) != 0;
		}
	}

	private static bool TryTime(Dictionary<string, object> item, string key, out DateTime utc)
	{
		utc = default(DateTime);
		if (!item.TryGetValue(key, out var value) || !(value is string input))
		{
			return false;
		}
		if (!DateTimeOffset.TryParse(input, CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
		{
			return false;
		}
		utc = result.UtcDateTime;
		return true;
	}

	public static GameExtra FindExtra(DateTime start, DateTime end, bool duos)
	{
		DateTime s = start.ToUniversalTime();
		DateTime e = ((end > start) ? end.ToUniversalTime() : s.AddHours(1.0));
		return (from x in LoadExtras()
			where x.Duos == duos && x.EndUtc >= s.AddMinutes(-1.0) && x.StartUtc <= e.AddMinutes(1.0)
			orderby Math.Abs((x.EndUtc - e).TotalSeconds)
			select x).FirstOrDefault();
	}

	public static void AppendExtra(string json)
	{
		Directory.CreateDirectory(Settings.Folder);
		List<string> list = (File.Exists(ExtrasPath) ? (from l in File.ReadAllLines(ExtrasPath)
			where l.TrimStart(Array.Empty<char>()).StartsWith("{")
			select l.Trim().TrimEnd(new char[1] { ',' })).ToList() : new List<string>());
		list.Add(json);
		StringBuilder stringBuilder = new StringBuilder("[\n");
		for (int num = 0; num < list.Count; num++)
		{
			stringBuilder.Append("  ").Append(list[num]).Append((num < list.Count - 1) ? ",\n" : "\n");
		}
		stringBuilder.Append("]\n");
		File.WriteAllText(ExtrasPath, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
	}
}
