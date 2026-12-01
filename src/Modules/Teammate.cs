using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hearthstone_Deck_Tracker.API;

namespace BGCompanion;

internal static class Teammate
{
	private static readonly Type HdtCore = typeof(Core).Assembly.GetType("Hearthstone_Deck_Tracker.Core");

	public static bool IsViewingTeammate()
	{
		try
		{
			if (!Core.Game.IsBattlegroundsDuosMatch)
			{
				return false;
			}
			object obj = HdtCore?.GetProperty("Overlay", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj?.GetType().GetProperty("IsViewingBGsTeammate")?.GetValue(obj) is bool result)
			{
				return result;
			}
			object obj2 = DuosState();
			object obj3 = obj2?.GetType().GetProperty("IsViewingTeammate")?.GetValue(obj2);
			bool flag = default(bool);
			int num;
			if (obj3 is bool)
			{
				flag = (bool)obj3;
				num = 1;
			}
			else
			{
				num = 0;
			}
			return (byte)((uint)num & (flag ? 1u : 0u)) != 0;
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
