using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace BGCompanion;

internal class PartnerButtonReader
{
	public class DiscoverChoice
	{
		public Dictionary<int, int> Tags;

		public string CardId;
	}

	private class Node
	{
		public dynamic Obj;

		public List<string> Path;

		public int Depth;
	}

	private const int TagButtonSlot = 1438;

	private const int TagEntityId = 53;

	private const string ButtonViewerField = "m_teammateGameModeButtonViewer";

	private const string DummyActorField = "m_darkDiscoveryButtonDummyActor";

	private string lastDummyDump;

	private const int MaxDepth = 5;

	private const int MaxNodes = 250;

	private readonly Mirror mirror = new Mirror();

	private List<string> cachedPath;

	private DateTime lastDiscovery = DateTime.MinValue;

	private bool apiLogged;

	private int structureLogs;

	private DateTime lastStructureLog = DateTime.MinValue;

	private string lastResult;

	private int discoverLogs;

	private string lastDiscoverSignature;

	private bool playerTagsLayoutLogged;

	private DateTime lastPlayerTagsDump = DateTime.MinValue;

	private string lastPlayerTagsDumpText;

	private string lastPlayerTagsResult;

	private static bool fieldApiLogged;

	private static bool itemApiLogged;

	public void Reset()
	{
		cachedPath = null;
		lastDummyDump = null;
		playerTagsLayoutLogged = false;
		lastPlayerTagsDump = DateTime.MinValue;
		lastPlayerTagsDumpText = null;
		lastPlayerTagsResult = null;
		structureLogs = 0;
		lastStructureLog = DateTime.MinValue;
		lastResult = null;
		lastDiscovery = DateTime.MinValue;
		discoverLogs = 0;
		lastDiscoverSignature = null;
		try
		{
			mirror.Clean();
		}
		catch
		{
		}
	}

	public List<DiscoverChoice> ReadDiscoverChoices()
	{
		List<DiscoverChoice> choices = new List<DiscoverChoice>();
		dynamic boardViewer = GetBoardViewer();
		if (boardViewer == null)
		{
			return choices;
		}
		dynamic val = null;
		try
		{
			val = boardViewer["m_teammateDiscoverViewer"];
		}
		catch
		{
		}
		if (val == null)
		{
			return choices;
		}
		HashSet<string> seen = new HashSet<string>();
		try
		{
			Walk((object)val, 0, "");
		}
		catch (Exception ex)
		{
			Log.DarkGift.Debug("memory: discover viewer not readable: " + ex.Message);
		}
		string text = string.Join(";", choices.Select((DiscoverChoice c) => $"{Get(c.Tags, 53)}/{c.CardId}/t{Get(c.Tags, 202)}/z{Get(c.Tags, 49)}"));
		if (text != lastDiscoverSignature && discoverLogs < 8)
		{
			lastDiscoverSignature = text;
			discoverLogs++;
			Log.DarkGift.Info("memory: partner's discover screen: " + ((choices.Count == 0) ? "empty" : text));
			if (choices.Count > 0 || discoverLogs <= 1)
			{
				LogStructureOnce("m_teammateDiscoverViewer", (object)val);
			}
		}
		return choices;
		void Walk(object o, int depth, string path)
		{
			if (o != null && depth <= 5 && choices.Count <= 12 && IsWalkable(o))
			{
				Dictionary<int, int> dictionary = EntityTags(o);
				if (dictionary.Count > 0)
				{
					string item = Get(dictionary, 53) + ":" + Get(dictionary, 202);
					if (seen.Add(item))
					{
						choices.Add(new DiscoverChoice
						{
							Tags = dictionary,
							CardId = CardIdOf(o)
						});
					}
				}
				else
				{
					bool isCollection;
					List<object> list = CollectionItems(o, out isCollection);
					if (!isCollection)
					{
						foreach (string item2 in FieldNames(o).Take(60))
						{
							object o2 = null;
							try
							{
								o2 = ((dynamic)o)[item2];
							}
							catch
							{
							}
							Walk(o2, depth + 1, path + "." + item2);
						}
						return;
					}
					for (int i = 0; i < Math.Min(list.Count, 12); i++)
					{
						Walk(list[i], depth + 1, path + "[" + i + "]");
					}
				}
			}
		}
	}

	private static string CardIdOf(object o)
	{
		string[] array = new string[6] { "m_cardId", "m_cardID", "m_CardId", "CardId", "cardId", "m_cardIdInternal" };
		foreach (string text in array)
		{
			try
			{
				if (((dynamic)o)[text] is string { Length: >2 } text2)
				{
					return text2;
				}
			}
			catch
			{
			}
		}
		return null;
	}

	public Dictionary<int, int> ReadButtonTags(int expectedSlot)
	{
		dynamic boardViewer = GetBoardViewer();
		if (boardViewer == null)
		{
			return null;
		}
		dynamic val = null;
		try
		{
			val = boardViewer["m_teammateGameModeButtonViewer"];
		}
		catch
		{
		}
		if (val == null)
		{
			LogStructureOnce("TeammateBoardViewer", (object)boardViewer);
			LogResult("memory: m_teammateGameModeButtonViewer not found");
			return null;
		}
		dynamic val2 = null;
		try
		{
			val2 = val["m_darkDiscoveryButtonDummyActor"];
		}
		catch
		{
		}
		if (val2 != null)
		{
			Dictionary<int, int> dictionary = EntityTags((object)val2);
			if (dictionary.Count > 0)
			{
				LogDummyTags(dictionary);
				LogResult("memory: ok (m_darkDiscoveryButtonDummyActor)");
				return dictionary;
			}
			LogResult("memory: m_darkDiscoveryButtonDummyActor has no tags yet");
		}
		if (cachedPath != null)
		{
			Dictionary<int, int> dictionary2 = Follow((object)val, cachedPath);
			if (dictionary2 != null && dictionary2.TryGetValue(1438, out var value) && value == expectedSlot)
			{
				LogResult("memory: ok");
				return dictionary2;
			}
			Log.DarkGift.Info("memory: remembered path no longer leads to the button, searching again");
			cachedPath = null;
		}
		if ((DateTime.Now - lastDiscovery).TotalSeconds < 5.0)
		{
			return null;
		}
		lastDiscovery = DateTime.Now;
		List<string> foundPath;
		List<string> seen;
		Dictionary<int, int> dictionary3 = Search((object)val, expectedSlot, out foundPath, out seen);
		if (dictionary3 != null)
		{
			cachedPath = foundPath;
			Log.DarkGift.Info("memory: partner's button found at m_teammateGameModeButtonViewer" + PathText(foundPath) + " " + $"(entity {Get(dictionary3, 53)}, slot {Get(dictionary3, 1438)})");
			LogResult("memory: ok");
			return dictionary3;
		}
		LogResult(string.Format("memory: no button with slot {0} in {1}. Entities seen: ", expectedSlot, "m_teammateGameModeButtonViewer") + ((seen.Count > 0) ? string.Join("; ", seen.Take(15)) : "none"));
		LogStructureOnce("m_teammateGameModeButtonViewer", (object)val);
		return null;
	}

	private dynamic GetBoardViewer()
	{
		try
		{
			dynamic root = mirror.Root;
			object obj = ((root != null) ? root["TeammateBoardViewer"] : null);
			string[] array = new string[4] { "s_instance", "s_Instance", "instance", "Instance" };
			foreach (string text in array)
			{
				dynamic val = null;
				try
				{
					val = ((dynamic)obj)?[text];
				}
				catch
				{
				}
				if (val != null)
				{
					LogApiOnce((object)val);
					return val;
				}
			}
			LogResult("memory: TeammateBoardViewer instance not found");
		}
		catch (Exception ex)
		{
			LogResult("memory: cannot reach TeammateBoardViewer (" + ex.GetType().Name + ": " + ex.Message + ")");
			mirror.Clean();
		}
		return null;
	}

	private Dictionary<int, int> Search(object root, int expectedSlot, out List<string> foundPath, out List<string> seen)
	{
		foundPath = null;
		seen = new List<string>();
		Queue<Node> queue = new Queue<Node>();
		HashSet<long> hashSet = new HashSet<long>();
		queue.Enqueue(new Node
		{
			Obj = root,
			Path = new List<string>(),
			Depth = 0
		});
		int num = 0;
		while (queue.Count > 0 && num < 250)
		{
			Node node = queue.Dequeue();
			num++;
			dynamic obj = node.Obj;
			long num2 = Address((object)obj);
			if (num2 != 0L && !hashSet.Add(num2))
			{
				continue;
			}
			Dictionary<int, int> dictionary = EntityTags((object)obj);
			if (dictionary.Count > 0)
			{
				int num3 = Get(dictionary, 1438);
				seen.Add($"{PathText(node.Path)} entity {Get(dictionary, 53)} slot {num3}");
				if (num3 == expectedSlot)
				{
					foundPath = node.Path;
					return dictionary;
				}
			}
			else
			{
				if (node.Depth >= 5)
				{
					continue;
				}
				bool isCollection;
				List<object> list = CollectionItems((object)obj, out isCollection);
				if (isCollection)
				{
					for (int i = 0; i < list.Count; i++)
					{
						queue.Enqueue(new Node
						{
							Obj = list[i],
							Path = Append(node.Path, $"[{i}]"),
							Depth = node.Depth + 1
						});
					}
					continue;
				}
				foreach (string item in FieldNames((object)obj).OrderBy(Priority))
				{
					object obj2 = null;
					try
					{
						obj2 = obj[item];
					}
					catch
					{
					}
					if (IsWalkable(obj2))
					{
						queue.Enqueue(new Node
						{
							Obj = obj2,
							Path = Append(node.Path, "." + item),
							Depth = node.Depth + 1
						});
					}
				}
			}
		}
		return null;
	}

	private static Dictionary<int, int> Follow(object root, List<string> path)
	{
		dynamic val = root;
		foreach (string item in path)
		{
			if (val == null)
			{
				return null;
			}
			if (item.StartsWith("["))
			{
				int num = int.Parse(item.Trim('[', ']'));
				bool isCollection;
				List<object> list = CollectionItems((object)val, out isCollection);
				if (!isCollection || num >= list.Count)
				{
					return null;
				}
				val = list[num];
			}
			else
			{
				try
				{
					val = val[item.Substring(1)];
				}
				catch
				{
					return null;
				}
			}
		}
		Dictionary<int, int> dictionary = EntityTags((object)val);
		if (dictionary.Count <= 0)
		{
			return null;
		}
		return dictionary;
	}

	private static int Priority(string name)
	{
		string text = name.ToLowerInvariant();
		if (text.Contains("entity"))
		{
			return 0;
		}
		if (text.Contains("button"))
		{
			return 1;
		}
		if (text.Contains("actor"))
		{
			return 2;
		}
		if (text.Contains("slot") || text.Contains("list") || text.Contains("map"))
		{
			return 3;
		}
		return 4;
	}

	private static List<string> Append(List<string> path, string step)
	{
		return new List<string>(path) { step };
	}

	private static string PathText(List<string> path)
	{
		return string.Concat(path);
	}

	private static int Get(Dictionary<int, int> tags, int id)
	{
		if (!tags.TryGetValue(id, out var value))
		{
			return 0;
		}
		return value;
	}

	internal static bool IsWalkable(object value)
	{
		if (value != null)
		{
			return value is RolcsysBGHelper.Game.MemNode || (value.GetType().Namespace ?? "").StartsWith("ScryDotNet", StringComparison.Ordinal);
		}
		return false;
	}

	internal static long Address(object o)
	{
		try
		{
			return Convert.ToInt64((object?)((dynamic)o).getBaseAddress());
		}
		catch
		{
			return 0L;
		}
	}

	private static Dictionary<int, int> EntityTags(object o)
	{
		if ((dynamic)o == null)
		{
			return new Dictionary<int, int>();
		}
		dynamic val = null;
		try
		{
			val = ((dynamic)o)["m_tags"]?["m_values"];
		}
		catch
		{
		}
		if (val == null)
		{
			try
			{
				val = ((dynamic)o)["m_entity"]?["m_tags"]?["m_values"];
			}
			catch
			{
			}
		}
		if (!((val == null) ? true : false))
		{
			return IntMap((object)val);
		}
		return new Dictionary<int, int>();
	}

	private static Dictionary<int, int> IntMap(object o)
	{
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		if ((dynamic)o == null)
		{
			return dictionary;
		}
		dynamic val = null;
		dynamic val2 = null;
		try
		{
			val = ((dynamic)o)["keySlots"];
			val2 = ((dynamic)o)["valueSlots"];
		}
		catch
		{
		}
		if (val != null && val2 != null)
		{
			uint num = Size((object)val);
			for (uint num2 = 0u; num2 < num; num2++)
			{
				try
				{
					int num3 = Convert.ToInt32((object?)val[num2]);
					if (num3 > 0)
					{
						dictionary[num3] = Convert.ToInt32((object?)val2[num2]);
					}
				}
				catch
				{
				}
			}
			return dictionary;
		}
		dynamic val3 = null;
		try
		{
			val3 = ((dynamic)o)["_entries"];
		}
		catch
		{
		}
		if (val3 != null)
		{
			uint num4 = Size((object)val3);
			for (uint num5 = 0u; num5 < num4; num5++)
			{
				try
				{
					dynamic val4 = val3[num5];
					int num6 = Convert.ToInt32((object?)val4["key"]);
					if (num6 > 0)
					{
						dictionary[num6] = Convert.ToInt32((object?)val4["value"]);
					}
				}
				catch
				{
				}
			}
		}
		return dictionary;
	}

	public Dictionary<int, int> ReadTeammatePlayerTags()
	{
		dynamic boardViewer = GetBoardViewer();
		if (boardViewer == null)
		{
			return null;
		}
		dynamic val = null;
		try
		{
			val = boardViewer["m_teammatePlayerTags"];
		}
		catch
		{
		}
		if (val == null)
		{
			LogPlayerTagsResult("memory: m_teammatePlayerTags is null");
			return null;
		}
		Dictionary<int, int> dictionary = IntMap((object)val);
		if (dictionary.Count == 0)
		{
			dynamic val2 = null;
			try
			{
				val2 = val["m_values"];
			}
			catch
			{
			}
			if (val2 != null)
			{
				dictionary = IntMap((object)val2);
			}
		}
		if (dictionary.Count == 0)
		{
			dictionary = EntityTags((object)val);
		}
		if (dictionary.Count == 0)
		{
			if (!playerTagsLayoutLogged)
			{
				playerTagsLayoutLogged = true;
				List<string> list = new List<string>();
				Describe((object)val, "m_teammatePlayerTags", 0, list);
				Log.DarkGift.Info("memory: m_teammatePlayerTags has no readable tags; layout:" + Environment.NewLine + "  " + string.Join(Environment.NewLine + "  ", list.Take(60)));
			}
			LogPlayerTagsResult("memory: m_teammatePlayerTags unreadable");
			return null;
		}
		LogPlayerTagsResult($"memory: partner player tags readable ({dictionary.Count} tags)");
		if ((DateTime.Now - lastPlayerTagsDump).TotalSeconds >= 30.0)
		{
			string text = string.Join(", ", from t in dictionary
				orderby t.Key
				select $"{t.Key}={t.Value}");
			if (text != lastPlayerTagsDumpText)
			{
				lastPlayerTagsDump = DateTime.Now;
				lastPlayerTagsDumpText = text;
				Log.DarkGift.Info("memory: partner player tags: " + text);
			}
		}
		return dictionary;
	}

	private void LogPlayerTagsResult(string result)
	{
		if (!(result == lastPlayerTagsResult))
		{
			lastPlayerTagsResult = result;
			Log.DarkGift.Info(result);
		}
	}

	internal static List<dynamic> CollectionItems(object o, out bool isCollection)
	{
		List<object> list = new List<object>();
		isCollection = false;
		if ((dynamic)o == null)
		{
			return list;
		}
		dynamic val = null;
		try
		{
			val = ((dynamic)o)["_items"];
		}
		catch
		{
		}
		if (val != null)
		{
			isCollection = true;
			uint num = Size((object)val);
			try
			{
				num = Math.Min(num, Convert.ToUInt32((object?)((dynamic)o)["_size"]));
			}
			catch
			{
			}
			for (uint num2 = 0u; num2 < num; num2++)
			{
				try
				{
					dynamic val2 = val[num2];
					if (val2 != null)
					{
						list.Add(val2);
					}
				}
				catch
				{
				}
			}
			return list;
		}
		try
		{
			val = ((dynamic)o)["valueSlots"];
		}
		catch
		{
		}
		if (val != null)
		{
			isCollection = true;
			uint num3 = Size((object)val);
			for (uint num4 = 0u; num4 < num3; num4++)
			{
				try
				{
					dynamic val3 = val[num4];
					if (val3 != null)
					{
						list.Add(val3);
					}
				}
				catch
				{
				}
			}
			return list;
		}
		try
		{
			val = ((dynamic)o)["_entries"];
		}
		catch
		{
		}
		if (val != null)
		{
			isCollection = true;
			uint num5 = Size((object)val);
			for (uint num6 = 0u; num6 < num5; num6++)
			{
				try
				{
					dynamic val4 = val[num6]?["value"];
					if (val4 != null)
					{
						list.Add(val4);
					}
				}
				catch
				{
				}
			}
			return list;
		}
		uint num7 = Size(o);
		if (num7 != 0)
		{
			isCollection = true;
			for (uint num8 = 0u; num8 < num7; num8++)
			{
				try
				{
					dynamic val5 = ((dynamic)o)[num8];
					if (val5 != null)
					{
						list.Add(val5);
					}
				}
				catch
				{
				}
			}
		}
		return list;
	}

	private static uint Size(object o)
	{
		try
		{
			return Convert.ToUInt32((object?)((dynamic)o).size());
		}
		catch
		{
			return 0u;
		}
	}

	internal static List<string> FieldNames(object o)
	{
		List<string> list = new List<string>();
		object obj = null;
		try
		{
			obj = ((dynamic)o).getFields();
		}
		catch
		{
		}
		if (obj == null)
		{
			try
			{
				obj = ((dynamic)o).getClass().getFields();
			}
			catch
			{
			}
		}
		if (obj == null)
		{
			return list;
		}
		if (!fieldApiLogged)
		{
			fieldApiLogged = true;
			Log.DarkGift.Info("memory: getFields() returns " + obj.GetType().FullName);
		}
		if (obj is IDictionary dictionary)
		{
			foreach (object key in dictionary.Keys)
			{
				if (key != null)
				{
					list.Add(NameOf(key));
				}
			}
		}
		else if (obj is IEnumerable enumerable && !(obj is string))
		{
			bool flag = true;
			foreach (object item in enumerable)
			{
				if (item == null)
				{
					continue;
				}
				if (flag && !itemApiLogged)
				{
					itemApiLogged = true;
					Type type = item.GetType();
					Log.DarkGift.Info("memory: field item type " + type.FullName + ", members: " + string.Join(", ", from n in (from m in type.GetMembers(BindingFlags.Instance | BindingFlags.Public)
							select m.Name).Distinct()
						orderby n
						select n));
				}
				flag = false;
				list.Add(NameOf(item));
			}
		}
		return list.Where((string n) => !string.IsNullOrEmpty(n)).Distinct().ToList();
	}

	private static string NameOf(object item)
	{
		if (item is string result)
		{
			return result;
		}
		Type type = item.GetType();
		string[] array = new string[3] { "Key", "Name", "name" };
		foreach (string name in array)
		{
			try
			{
				PropertyInfo property = type.GetProperty(name);
				if (property != null)
				{
					object value = property.GetValue(item);
					if (value is string result2)
					{
						return result2;
					}
					if (value != null)
					{
						return NameOf(value);
					}
				}
			}
			catch
			{
			}
		}
		try
		{
			return (string)((dynamic)item).getName();
		}
		catch
		{
		}
		return item.ToString();
	}

	private void LogDummyTags(Dictionary<int, int> tags)
	{
		string text = string.Join(", ", from t in tags
			orderby t.Key
			select $"{t.Key}={t.Value}");
		if (!(text == lastDummyDump))
		{
			lastDummyDump = text;
			Log.DarkGift.Info("memory: partner button tags: " + text);
		}
	}

	private void LogResult(string result)
	{
		if (!(result == lastResult))
		{
			lastResult = result;
			Log.DarkGift.Info(result);
		}
	}

	private void LogApiOnce(object viewer)
	{
		if (apiLogged)
		{
			return;
		}
		apiLogged = true;
		try
		{
			List<string> list = FieldNames(viewer);
			Log.DarkGift.Info("memory: TeammateBoardViewer fields: " + ((list.Count > 0) ? string.Join(", ", list) : "(could not list)"));
		}
		catch (Exception ex)
		{
			Log.DarkGift.Warn("memory: could not list TeammateBoardViewer fields: " + ex.Message);
		}
	}

	private void LogStructureOnce(string label, object obj)
	{
		if (structureLogs >= 3 || (DateTime.Now - lastStructureLog).TotalSeconds < 60.0)
		{
			return;
		}
		structureLogs++;
		lastStructureLog = DateTime.Now;
		try
		{
			List<string> list = new List<string>();
			Describe(obj, label, 0, list);
			Log.DarkGift.Info("memory: layout of " + label + ":" + Environment.NewLine + "  " + string.Join(Environment.NewLine + "  ", list.Take(160)));
		}
		catch (Exception ex)
		{
			Log.DarkGift.Warn("memory: could not describe " + label + ": " + ex.Message);
		}
	}

	private static void Describe(object o, string name, int depth, List<string> lines)
	{
		string text = new string(' ', depth * 2);
		if ((dynamic)o == null)
		{
			lines.Add(text + name + " = null");
			return;
		}
		if (!IsWalkable(o))
		{
			lines.Add($"{text}{name} = {o}");
			return;
		}
		List<string> list = FieldNames(o);
		if (list.Count > 0 && list.Count <= 4 && list.Contains("x") && list.Contains("y"))
		{
			lines.Add(text + name + " = (vector)");
			return;
		}
		bool isCollection;
		List<object> list2 = CollectionItems(o, out isCollection);
		Dictionary<int, int> dictionary = EntityTags(o);
		string text2 = ((dictionary.Count > 0) ? $" entity {Get(dictionary, 53)} slot {Get(dictionary, 1438)}" : (isCollection ? $" collection of {list2.Count}" : ""));
		lines.Add(text + name + text2);
		if (depth >= 2 || dictionary.Count > 0)
		{
			return;
		}
		if (isCollection)
		{
			for (int i = 0; i < Math.Min(list2.Count, 6); i++)
			{
				Describe(list2[i], $"[{i}]", depth + 1, lines);
			}
			return;
		}
		foreach (string item in list.Take(60))
		{
			object o2 = null;
			try
			{
				o2 = ((dynamic)o)[item];
			}
			catch
			{
			}
			Describe(o2, "." + item, depth + 1, lines);
		}
	}
}
