using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Windows.Input;

namespace BGCompanion;

internal static class Json
{
	/// <summary>
	/// Saves one JSON object per line as a JSON list (how MatchHistory.json and GameExtras.json are kept), through a
	/// .tmp copy so a cut-off write never leaves a broken line behind.
	/// </summary>
	public static void WriteLines(string path, System.Collections.Generic.IList<string> items)
	{
		StringBuilder sb = new StringBuilder("[\n");
		for (int i = 0; i < items.Count; i++)
		{
			sb.Append("  ").Append(items[i].Trim()).Append((i < items.Count - 1) ? ",\n" : "\n");
		}
		sb.Append("]\n");
		Hearthstone_Deck_Tracker.SafeFile.WriteAllText(path, sb.ToString());
	}

	public static string Str(string s)
	{
		if (s == null)
		{
			return "null";
		}
		StringBuilder stringBuilder = new StringBuilder("\"");
		foreach (char c in s)
		{
			switch (c)
			{
			case '"':
				stringBuilder.Append("\\\"");
				continue;
			case '\\':
				stringBuilder.Append("\\\\");
				continue;
			case '\n':
				stringBuilder.Append("\\n");
				continue;
			case '\r':
				stringBuilder.Append("\\r");
				continue;
			case '\t':
				stringBuilder.Append("\\t");
				continue;
			case '<':
				stringBuilder.Append("\\u003c");
				continue;
			}
			if (c < ' ')
			{
				StringBuilder stringBuilder2 = stringBuilder.Append("\\u");
				int num = c;
				stringBuilder2.Append(num.ToString("x4"));
			}
			else
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.Append('"').ToString();
	}

	public static string Num(double d)
	{
		if (!double.IsNaN(d) && !double.IsInfinity(d))
		{
			return d.ToString("0.####", CultureInfo.InvariantCulture);
		}
		return "null";
	}

	public static void Write(StringBuilder sb, object v, int depth)
	{
		if (v != null)
		{
			if (!(v is string s))
			{
				if (!(v is bool flag))
				{
					if (!(v is char c))
					{
						if (!(v is DateTime dateTime))
						{
							if (!(v is DateTimeOffset dateTimeOffset))
							{
								if (!(v is Enum value))
								{
									if (!(v is double d))
									{
										if (!(v is float num))
										{
											if (v is decimal num2)
											{
												sb.Append(num2.ToString(CultureInfo.InvariantCulture));
												return;
											}
											Type type = v.GetType();
											if (type.IsPrimitive)
											{
												sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
												return;
											}
											if (depth <= 0 || (type.Namespace ?? "").StartsWith("System.Windows") || v is ICommand)
											{
												sb.Append("null");
												return;
											}
											if (v is IDictionary dictionary)
											{
												sb.Append('{');
												bool flag2 = true;
												foreach (DictionaryEntry item in dictionary)
												{
													if (!flag2)
													{
														sb.Append(',');
													}
													flag2 = false;
													sb.Append(Str(Convert.ToString(item.Key, CultureInfo.InvariantCulture))).Append(':');
													Write(sb, item.Value, depth - 1);
												}
												sb.Append('}');
												return;
											}
											if (v is IEnumerable enumerable)
											{
												sb.Append('[');
												bool flag3 = true;
												int num3 = 0;
												foreach (object item2 in enumerable)
												{
													if (++num3 > 500)
													{
														break;
													}
													if (!flag3)
													{
														sb.Append(',');
													}
													flag3 = false;
													Write(sb, item2, depth - 1);
												}
												sb.Append(']');
												return;
											}
											sb.Append('{');
											bool flag4 = true;
											PropertyInfo[] properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public);
											foreach (PropertyInfo propertyInfo in properties)
											{
												if (propertyInfo.CanRead && propertyInfo.GetIndexParameters().Length == 0)
												{
													object value2;
													try
													{
														value2 = propertyInfo.GetValue(v);
													}
													catch
													{
														continue;
													}
													if (!flag4)
													{
														sb.Append(',');
													}
													flag4 = false;
													sb.Append(Str(propertyInfo.Name)).Append(':');
													Write(sb, value2, depth - 1);
												}
											}
											sb.Append('}');
										}
										else
										{
											sb.Append(Num(num));
										}
									}
									else
									{
										sb.Append(Num(d));
									}
								}
								else
								{
									sb.Append(Convert.ToInt64(value, CultureInfo.InvariantCulture));
								}
							}
							else
							{
								sb.Append(Str(dateTimeOffset.ToString("o")));
							}
						}
						else
						{
							sb.Append(Str(dateTime.ToString("o")));
						}
					}
					else
					{
						sb.Append(Str(c.ToString()));
					}
				}
				else
				{
					sb.Append(flag ? "true" : "false");
				}
			}
			else
			{
				sb.Append(Str(s));
			}
		}
		else
		{
			sb.Append("null");
		}
	}
}
