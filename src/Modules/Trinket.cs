using System.Collections.Generic;
using System.Linq;
using Hearthstone_Deck_Tracker.Hearthstone;

namespace BGCompanion;

public class Trinket
{
	public int Slot;

	public int Dbf;

	public string CardId;

	public string Name;

	public string Text;

	public string Json()
	{
		return "{\"slot\":" + Slot + ",\"dbf\":" + Dbf + ",\"id\":" + BGCompanion.Json.Str(CardId) + ",\"name\":" + BGCompanion.Json.Str(Name) + ",\"text\":" + BGCompanion.Json.Str(Text) + "}";
	}

	public static string ListJson(List<Trinket> list)
	{
		if (list != null)
		{
			return "[" + string.Join(",", list.Select((Trinket t) => t.Json())) + "]";
		}
		return "null";
	}

	internal static Trinket FromCardId(string cardId, int slot)
	{
		if (string.IsNullOrEmpty(cardId))
		{
			return null;
		}
		try
		{
			Card cardFromId = Database.GetCardFromId(cardId);
			return new Trinket
			{
				Slot = slot,
				CardId = cardId,
				Dbf = ((cardFromId != null) ? cardFromId.DbfId : 0),
				Name = (((cardFromId != null) ? cardFromId.Name : null) ?? cardId),
				Text = ((cardFromId != null) ? cardFromId.Text : null)
			};
		}
		catch
		{
			return new Trinket
			{
				Slot = slot,
				CardId = cardId,
				Name = cardId
			};
		}
	}
}
