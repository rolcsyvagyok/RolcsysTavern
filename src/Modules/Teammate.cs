using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hearthstone_Deck_Tracker.API;

namespace BGCompanion;

internal static class Teammate
{
	private static bool viewing;

	private static DateTime viewingReadAt = DateTime.MinValue;

	/// <summary>True while the player looks at their Duos teammate's board (Hearthstone's TeammateBoardViewer.m_viewingTeammate).</summary>
	public static bool IsViewingTeammate()
	{
		try
		{
			if (!Core.Game.IsBattlegroundsDuosMatch)
			{
				return false;
			}
			// At most 4 reads a second: several panels ask every tick, and each memory read looks the game up again.
			if ((DateTime.Now - viewingReadAt).TotalMilliseconds >= 250)
			{
				viewingReadAt = DateTime.Now;
				viewing = (HoverTextReader.Instance("TeammateBoardViewer") as RolcsysBGHelper.Game.MemNode)?.Field("m_viewingTeammate") is bool b && b;
			}
			return viewing;
		}
		catch
		{
			return false;
		}
	}

	public static object FindEntity(string cardId, out string cardsSeen)
	{
		cardsSeen = "none";
		object obj = DuosState();
		if (!(obj?.GetType().GetProperty("Entities")?.GetValue(obj) is IEnumerable enumerable))
		{
			return null;
		}
		List<string> list = new List<string>();
		object result = null;
		foreach (object item in enumerable)
		{
			if (item?.GetType().GetProperty("CardId")?.GetValue(item) is string text)
			{
				list.Add(text);
				if (text == cardId)
				{
					result = item;
				}
			}
		}
		cardsSeen = ((list.Count > 0) ? string.Join(", ", list.Distinct().Take(40)) : "none");
		return result;
	}

	public static int Tag(object entity, int tagId)
	{
		if (!(entity?.GetType().GetProperty("Tags")?.GetValue(entity) is IDictionary dictionary))
		{
			return 0;
		}
		if (!dictionary.Contains(tagId))
		{
			return 0;
		}
		return Convert.ToInt32(dictionary[tagId]);
	}

	private static object DuosState()
	{
		return ((object)Core.Game).GetType().GetProperty("BattlegroundsDuosBoardState")?.GetValue(Core.Game);
	}
}
