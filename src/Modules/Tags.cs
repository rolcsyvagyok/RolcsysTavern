using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;

namespace BGCompanion;

internal static class Tags
{
	private static MethodInfo getTagMethod;

	private static Type gameTagType;

	private static readonly Dictionary<string, object> byName = new Dictionary<string, object>();

	private static void Init()
	{
		if (!(getTagMethod != null))
		{
			getTagMethod = typeof(Entity).GetMethods().First((MethodInfo m) => m.Name == "GetTag" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsEnum);
			gameTagType = getTagMethod.GetParameters()[0].ParameterType;
		}
	}

	public static int Get(Entity entity, string tagName)
	{
		Init();
		if (!byName.TryGetValue(tagName, out var value))
		{
			value = (Enum.IsDefined(gameTagType, tagName) ? Enum.Parse(gameTagType, tagName) : null);
			byName[tagName] = value;
		}
		if (value != null)
		{
			return (int)getTagMethod.Invoke(entity, new object[1] { value });
		}
		return 0;
	}

	public static int Get(Entity entity, int tagId)
	{
		Init();
		return (int)getTagMethod.Invoke(entity, new object[1] { Enum.ToObject(gameTagType, tagId) });
	}
}
