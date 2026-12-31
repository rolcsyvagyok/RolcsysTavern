using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BGCompanion;

public static class StatsPage
{
	private const string ResourceName = "BGCompanion.StatsPage.html";

	public static string PagePath => Path.Combine(Settings.Folder, "Stats.html");

	public static bool Write()
	{
		return Write(null, focusDuos: false);
	}

	public static bool Write(DateTime? focusStart, bool focusDuos, bool wrapped = false)
	{
		try
		{
			string text;
			using (Stream stream = typeof(StatsPage).Assembly.GetManifestResourceStream("BGCompanion.StatsPage.html"))
			{
				if (stream == null)
				{
					Log.Session.Warn("stats page: resource BGCompanion.StatsPage.html missing");
					return false;
				}
				using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
				text = streamReader.ReadToEnd();
			}
			string text2 = "[]";
			if (File.Exists(SessionData.HistoryPath))
			{
				using (FileStream stream2 = new FileStream(SessionData.HistoryPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				{
					using StreamReader streamReader2 = new StreamReader(stream2);
					text2 = streamReader2.ReadToEnd().Trim();
				}
				if (text2.Length == 0)
				{
					text2 = "[]";
				}
			}
			text2 = text2.Replace("</", "<\\/");
			string extras = ReadJson(Tier7Data.ExtrasPath, "[]");
			ArtCache.PrefetchArt(ArtIds(text2 + extras));
			string text3 = text.Replace("/*BGC_DATA*/null", text2).Replace("/*BGC_EXTRAS*/null", FillHeroNames(extras)).Replace("/*BGC_MINION*/null", MinionView.DataUrisJson())
				.Replace("/*BGC_CARDTEXT*/null", CardTextJson())
				.Replace("/*BGC_UPDATED*/null", "\"" + DateTime.Now.ToString("o") + "\"")
				.Replace("/*BGC_WRAPPED*/false", wrapped ? "true" : "false")
				.Replace("/*BGC_FOCUS*/null", focusStart.HasValue ? ("{\"start\":" + Json.Str(focusStart.Value.ToString("o")) + ",\"mode\":" + Json.Str(focusDuos ? "duos" : "solo") + "}") : "null");
			string text4 = PlayerName();
			string text5 = text3.Replace("/*BGC_PLAYER*/null", (text4 != null && text4.Length > 0) ? Json.Str(text4).Replace("</", "<\\/") : "null");
			Directory.CreateDirectory(Settings.Folder);
			string text6 = PagePath + ".tmp";
			File.WriteAllText(text6, text5, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			if (File.Exists(PagePath))
			{
				File.Delete(PagePath);
			}
			File.Move(text6, PagePath);
			Log.Session.Debug($"stats page written ({text5.Length} chars)");
			return true;
		}
		catch (Exception ex)
		{
			Log.Session.Error("could not write Stats.html", ex);
			return false;
		}
	}

	/// <summary>The cards whose art the page shows: heroes (without their skin), minions (never golden ids) and trinkets.</summary>
	internal static List<string> ArtIds(string json)
	{
		return Regex.Matches(json, "\"(?:heroId|normalId)\":\\s*\"(?<id>\\w+)\"|\"id\":\\s*\"(?<id>\\w+)\",\\s*\"normalId\":\\s*null|\"dbf\":\\s*-?\\d+,\\s*\"id\":\\s*\"(?<id>\\w+)\"")
			.Cast<Match>().Select(m => Regex.Replace(m.Groups["id"].Value, "_SKIN_.*$", "")).Distinct().ToList();
	}

	private static string PlayerName()
	{
		try
		{
			string text = RolcsysBGHelper.Game.ClientInfo.BattleTagName();
			if (!string.IsNullOrWhiteSpace(text) && text != Settings.Instance.playerName)
			{
				Settings.Instance.playerName = text;
				Settings.Save();
			}
		}
		catch (Exception ex)
		{
			Log.Session.Debug("stats page: battle tag not readable (" + ex.Message + ")");
		}
		return Settings.Instance.playerName;
	}

	private static string FillHeroNames(string json)
	{
		return Regex.Replace(json, "\"heroId\":\"([^\"]+)\",\"hero\":null", delegate(Match m)
		{
			string text = Tier7Data.HeroName(m.Groups[1].Value);
			return (text != null) ? ("\"heroId\":\"" + m.Groups[1].Value + "\",\"hero\":" + Json.Str(text)) : m.Value;
		});
	}

	/// <summary>The card text of every minion on the saved boards (golden ids too), for the hover card: {"id":"text"}.</summary>
	private static string CardTextJson()
	{
		var texts = new System.Collections.Generic.SortedDictionary<string, object>(StringComparer.Ordinal);
		foreach (GameExtra g in Tier7Data.LoadExtras())
		{
			foreach (var board in new[] { g.Board, g.PartnerBoard, g.LastFightBoard, g.LastFightMateBoard })
			{
				foreach (BoardMinion m in board ?? new System.Collections.Generic.List<BoardMinion>())
				{
					foreach (string id in new[] { m.CardId, m.NormalId })
					{
						string text = id == null || texts.ContainsKey(id) ? null : RolcsysBGHelper.Game.CardDb.ById(id)?.Text;
						if (!string.IsNullOrWhiteSpace(text))
						{
							texts[id] = text;
						}
					}
				}
			}
		}
		var sb = new StringBuilder();
		Json.Write(sb, texts, 2);
		return sb.ToString(); // Json.Str writes < as <, so the card text's </b> cannot end the page's <script>
	}

	private static string ReadJson(string path, string fallback)
	{
		if (!File.Exists(path))
		{
			return fallback;
		}
		using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		using StreamReader streamReader = new StreamReader(stream);
		string text = streamReader.ReadToEnd().Trim();
		return (text.Length == 0) ? fallback : text.Replace("</", "<\\/");
	}

	public static void Open()
	{
		Open(null, focusDuos: false);
	}

	public static void Open(DateTime? focusStart, bool focusDuos)
	{
		Show(Write(focusStart, focusDuos));
	}

	/// <summary>
	/// Opens the page with the year's Wrapped playing; false when it could not be opened. In a window of its own in
	/// Edge, which can be told to let the music start by itself; without Edge in the usual browser, where the page asks for a click first.
	/// </summary>
	public static bool OpenWrapped()
	{
		if (!Write(null, focusDuos: false, wrapped: true))
		{
			return false;
		}
		string edge = EdgePath();
		if (edge != null)
		{
			try
			{
				// Its own profile: an Edge that is already running would ignore the sound switch.
				string profile = Path.Combine(Settings.Folder, "cache", "edge");
				int height = (int)Math.Min(1000.0, System.Windows.SystemParameters.WorkArea.Height);
				Process.Start(new ProcessStartInfo(edge, $"--app=\"{new Uri(PagePath).AbsoluteUri}?own\" --user-data-dir=\"{profile}\" --autoplay-policy=no-user-gesture-required --no-first-run --no-default-browser-check --window-size={height * 6 / 10},{height}")
				{
					UseShellExecute = false
				});
				Log.Session.Info("opened Wrapped in an Edge window");
				return true;
			}
			catch (Exception ex)
			{
				Log.Session.Warn("Wrapped: Edge did not start (" + ex.Message + "), using the browser");
			}
		}
		return Show(true);
	}

	private static string EdgePath()
	{
		return new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }
			.Select(f => Path.Combine(Environment.GetFolderPath(f), "Microsoft", "Edge", "Application", "msedge.exe")).FirstOrDefault(File.Exists);
	}

	private static bool Show(bool written)
	{
		if (written)
		{
			Process.Start(new ProcessStartInfo(PagePath)
			{
				UseShellExecute = true
			});
			Log.Session.Info("opened stats page " + PagePath);
		}
		return written;
	}
}
