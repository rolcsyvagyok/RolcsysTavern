using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BGCompanion;

internal class HoverTextReader
{
	private const int MaxDepth = 6;

	private const int MaxNodes = 600;

	private static readonly Regex UsesLeft = new Regex("(\\d+)\\s*(?:<[^>]*>)*\\s*uses?\\s*(?:<[^>]*>)*\\s*left", RegexOptions.IgnoreCase);

	private readonly Mirror mirror = new Mirror();

	private int scansThisHover;

	public void Reset()
	{
		scansThisHover = 0;
		try
		{
			mirror.Clean();
		}
		catch
		{
		}
	}

	public void HoverEnded()
	{
		scansThisHover = 0;
	}

	public int? ReadUsesLeft()
	{
		scansThisHover++;
		List<string> list = new List<string>();
		List<(string, object)> list2 = new List<(string, object)>();
		try
		{
			object obj = Instance("TeammateBoardViewer");
			if (obj != null)
			{
				dynamic val = obj;
				dynamic val2 = null;
				try
				{
					val2 = val["m_teammateGameModeButtonViewer"]?["m_darkDiscoveryButtonDummyActor"];
				}
				catch
				{
				}
				if (val2 != null)
				{
					list2.Add(("partner button actor", val2));
				}
			}
			string[] array = new string[2] { "BigCard", "TooltipPanelManager" };
			foreach (string text in array)
			{
				object obj3 = Instance(text);
				if (obj3 != null)
				{
					list2.Add((text, obj3));
				}
			}
		}
		catch (Exception ex)
		{
			Log.DarkGift.Warn("hover: cannot read game memory (" + ex.GetType().Name + ": " + ex.Message + ")");
			mirror.Clean();
			return null;
		}
		List<string> list3 = new List<string>();
		foreach (var item in list2)
		{
			int count = list.Count;
			Collect(item.Item2, list);
			list3.Add($"{item.Item1}: {list.Count - count} strings, e.g. " + string.Join(" | ", (from t in list.Skip(count)
				where t.Length >= 4 && !t.Contains("/") && !t.Contains(".prefab")
				select t).Distinct().Take(6).Select(Shorten)));
			foreach (string item2 in list)
			{
				Match match = UsesLeft.Match(item2);
				if (match.Success && int.TryParse(match.Groups[1].Value, out var result))
				{
					Log.DarkGift.Info($"hover: found \"{Shorten(item2)}\" in {item.Item1} -> {result} uses left");
					return result;
				}
			}
		}
		if (scansThisHover <= 2)
		{
			List<string> list4 = list.Where((string t) => t.IndexOf("use", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("Discover", StringComparison.OrdinalIgnoreCase) >= 0).Distinct().Take(10)
				.Select(Shorten)
				.ToList();
			Log.DarkGift.Info($"hover: no \"uses left\" text found ({list.Count} strings; related: " + ((list4.Count > 0) ? string.Join(" | ", list4) : "none") + ")" + Environment.NewLine + "  " + string.Join(Environment.NewLine + "  ", list3));
		}
		return null;
	}

	internal static object Instance(string className)
	{
		dynamic root = RolcsysBGHelper.Game.Memory.Root;
		dynamic val = ((root != null) ? root[className] : null);
		if (val == null)
		{
			return null;
		}
		string[] array = new string[4] { "s_instance", "s_Instance", "instance", "Instance" };
		foreach (string text in array)
		{
			dynamic val2 = null;
			try
			{
				val2 = val[text];
			}
			catch
			{
			}
			if (val2 != null)
			{
				return val2;
			}
		}
		return null;
	}

	private static void Collect(object root, List<string> strings)
	{
		Queue<(object, int)> queue = new Queue<(object, int)>();
		HashSet<long> hashSet = new HashSet<long>();
		queue.Enqueue((root, 0));
		int num = 0;
		while (queue.Count > 0 && num < 600)
		{
			(object, int) tuple = queue.Dequeue();
			object item = tuple.Item1;
			int item2 = tuple.Item2;
			num++;
			long num2 = PartnerButtonReader.Address(item);
			if ((num2 != 0L && !hashSet.Add(num2)) || item2 >= 6)
			{
				continue;
			}
			bool isCollection;
			List<object> source = PartnerButtonReader.CollectionItems(item, out isCollection);
			if (isCollection)
			{
				foreach (object item3 in source.Take(20))
				{
					Consider(item3, item2, queue, strings);
				}
				continue;
			}
			dynamic val = item;
			foreach (string item4 in PartnerButtonReader.FieldNames(item).OrderBy(Priority))
			{
				object value = null;
				try
				{
					value = val[item4];
				}
				catch
				{
				}
				Consider(value, item2, queue, strings);
			}
		}
	}

	private static void Consider(object value, int depth, Queue<(object, int)> queue, List<string> strings)
	{
		if (value is string text)
		{
			if (text.Length > 0 && text.Length <= 400)
			{
				strings.Add(text);
			}
		}
		else if (PartnerButtonReader.IsWalkable(value))
		{
			queue.Enqueue((value, depth + 1));
		}
	}

	private static int Priority(string name)
	{
		string text = name.ToLowerInvariant();
		if (text.Contains("text"))
		{
			return 0;
		}
		if (text.Contains("card") || text.Contains("actor") || text.Contains("banner") || text.Contains("panel"))
		{
			return 1;
		}
		if (text.Contains("entity") || text.Contains("tooltip") || text.Contains("body"))
		{
			return 2;
		}
		return 3;
	}

	private static string Shorten(string text)
	{
		if (text.Length > 120)
		{
			return text.Substring(0, 117).Replace("\n", " ") + "...";
		}
		return text.Replace("\n", " ");
	}
}
