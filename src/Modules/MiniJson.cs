using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BGCompanion;

internal static class MiniJson
{
	public static object Parse(string text)
	{
		int i = 0;
		return Value(text, ref i);
	}

	private static void Skip(string s, ref int i)
	{
		while (i < s.Length && char.IsWhiteSpace(s[i]))
		{
			i++;
		}
	}

	private static object Value(string s, ref int i)
	{
		Skip(s, ref i);
		if (i >= s.Length)
		{
			throw new FormatException("unexpected end of JSON");
		}
		char c = s[i];
		switch (c)
		{
		case '{':
			return Obj(s, ref i);
		case '[':
			return Arr(s, ref i);
		case '"':
			return Str(s, ref i);
		default:
		{
			if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0)
			{
				i += 4;
				return true;
			}
			if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0)
			{
				i += 5;
				return false;
			}
			if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0)
			{
				i += 4;
				return null;
			}
			int num = i;
			while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0)
			{
				i++;
			}
			if (i == num)
			{
				throw new FormatException($"unexpected '{c}' at {i}");
			}
			return double.Parse(s.Substring(num, i - num), NumberStyles.Float, CultureInfo.InvariantCulture);
		}
		}
	}

	private static Dictionary<string, object> Obj(string s, ref int i)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		i++;
		Skip(s, ref i);
		if (i < s.Length && s[i] == '}')
		{
			i++;
			return dictionary;
		}
		while (true)
		{
			Skip(s, ref i);
			string key = Str(s, ref i);
			Skip(s, ref i);
			if (i >= s.Length || s[i] != ':')
			{
				throw new FormatException($"':' expected at {i}");
			}
			i++;
			dictionary[key] = Value(s, ref i);
			Skip(s, ref i);
			if (i >= s.Length || s[i] != ',')
			{
				break;
			}
			i++;
		}
		if (i < s.Length && s[i] == '}')
		{
			i++;
			return dictionary;
		}
		throw new FormatException($"',' or '}}' expected at {i}");
	}

	private static object[] Arr(string s, ref int i)
	{
		List<object> list = new List<object>();
		i++;
		Skip(s, ref i);
		if (i < s.Length && s[i] == ']')
		{
			i++;
			return list.ToArray();
		}
		while (true)
		{
			list.Add(Value(s, ref i));
			Skip(s, ref i);
			if (i >= s.Length || s[i] != ',')
			{
				break;
			}
			i++;
		}
		if (i < s.Length && s[i] == ']')
		{
			i++;
			return list.ToArray();
		}
		throw new FormatException($"',' or ']' expected at {i}");
	}

	private static string Str(string s, ref int i)
	{
		if (s[i] != '"')
		{
			throw new FormatException($"string expected at {i}");
		}
		i++;
		StringBuilder stringBuilder = new StringBuilder();
		while (i < s.Length)
		{
			char c = s[i++];
			switch (c)
			{
			case '"':
				return stringBuilder.ToString();
			default:
				stringBuilder.Append(c);
				break;
			case '\\':
			{
				char c2 = s[i++];
				switch (c2)
				{
				case 'n':
					stringBuilder.Append('\n');
					break;
				case 'r':
					stringBuilder.Append('\r');
					break;
				case 't':
					stringBuilder.Append('\t');
					break;
				case 'b':
					stringBuilder.Append('\b');
					break;
				case 'f':
					stringBuilder.Append('\f');
					break;
				case 'u':
					stringBuilder.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
					i += 4;
					break;
				default:
					stringBuilder.Append(c2);
					break;
				}
				break;
			}
			}
		}
		throw new FormatException("unterminated string");
	}
}
