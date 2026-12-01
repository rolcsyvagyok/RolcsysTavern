using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BGCompanion;

namespace RolcsysBGHelper.App
{
	/// <summary>
	/// Turns the minion dancing fix (by RainWritesCode, Nomi's Kitchen) on or off. Two forms exist:
	/// - Nomi's Kitchen (com.community.hs.NomisKitchen.dll, the newer all-in-one plugin, often kept up to date by the
	///   nomi.gg app): the fix is its "FixMinionDance" setting in BepInEx\config\com.community.hs.NomisKitchen.cfg.
	/// - the older standalone "Nomi Can't Dance" (com.community.hs.NomiCantDance.dll), which our installer can add:
	///   switched by renaming its file.
	/// Takes effect the next time Hearthstone starts.
	/// </summary>
	public static class DanceFix
	{
		private const string FileName = "com.community.hs.NomiCantDance.dll";

		private const string KitchenFile = "com.community.hs.NomisKitchen.dll";

		private const string KitchenConfig = "com.community.hs.NomisKitchen.cfg";

		private static readonly System.Text.RegularExpressions.Regex FixLine =
			new System.Text.RegularExpressions.Regex(@"(?im)^([ \t]*FixMinionDance[ \t]*=[ \t]*)(true|false)[ \t]*\r?$");

		/// <summary>True when the fix comes from the all-in-one Nomi's Kitchen plugin.</summary>
		public static bool UsesKitchen => PluginsFolder != null && File.Exists(Path.Combine(PluginsFolder, KitchenFile));

		private static string KitchenConfigPath => Path.GetFullPath(Path.Combine(PluginsFolder, "..", "config", KitchenConfig));

		/// <summary>"Nomi's Kitchen 1.4.6" or "Nomi Can't Dance", for the UI.</summary>
		public static string Source
		{
			get
			{
				if (!UsesKitchen)
				{
					return "Nomi Can't Dance";
				}
				try
				{
					var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(KitchenConfigPath), @"(?im)^[ \t]*Version[ \t]*=[ \t]*([0-9.]+)");
					return m.Success ? "Nomi's Kitchen " + m.Groups[1].Value : "Nomi's Kitchen";
				}
				catch
				{
					return "Nomi's Kitchen";
				}
			}
		}

		private const string DisabledSuffix = ".disabled";

		public static string PluginsFolder
		{
			get
			{
				string hs = Game.Hearthstone.InstallFolder;
				return hs == null ? null : Path.Combine(hs, "BepInEx", "plugins");
			}
		}

		public enum State { NotInstalled, On, Off }

		public static State Current
		{
			get
			{
				string folder = PluginsFolder;
				if (folder == null || !Directory.Exists(folder))
				{
					return State.NotInstalled;
				}
				if (UsesKitchen)
				{
					try
					{
						var m = FixLine.Match(File.ReadAllText(KitchenConfigPath));
						// No line yet means the plugin has not written its config: its default is on.
						return !m.Success || m.Groups[2].Value.Equals("true", StringComparison.OrdinalIgnoreCase) ? State.On : State.Off;
					}
					catch
					{
						return State.On;
					}
				}
				if (File.Exists(Path.Combine(folder, FileName)))
				{
					return State.On;
				}
				return File.Exists(Path.Combine(folder, FileName + DisabledSuffix)) ? State.Off : State.NotInstalled;
			}
		}

		public static string Describe()
		{
			switch (Current)
			{
				case State.On:
					return "Minion dancing fix: on (" + Source + ")";
				case State.Off:
					return "Minion dancing fix: off (" + Source + ")";
				default:
					return "Minion dancing fix: not installed (run the setup again and tick it)";
			}
		}

		/// <summary>Applies the setting. Returns a message for the user, or null when nothing changed.</summary>
		public static string Apply(bool wanted)
		{
			string folder = PluginsFolder;
			var state = Current;
			if (state == State.NotInstalled)
			{
				return "The minion dancing fix is not installed. Run RolcsysTavernSetup.exe again and tick \"Fix minion dancing\" (close Hearthstone first).";
			}
			if ((state == State.On) == wanted)
			{
				return null;
			}
			if (UsesKitchen)
			{
				return SetKitchen(wanted);
			}
			if (Process.GetProcessesByName("Hearthstone").Any())
			{
				return "Close Hearthstone first: it keeps the fix's file open. The change applies the next time Hearthstone starts.";
			}
			try
			{
				string on = Path.Combine(folder, FileName);
				string off = on + DisabledSuffix;
				if (wanted)
				{
					File.Move(off, on);
				}
				else
				{
					if (File.Exists(off))
					{
						File.Delete(off);
					}
					File.Move(on, off);
				}
				ClearBepInExCache(folder);
				Log.Core.Info("minion dancing fix " + (wanted ? "enabled" : "disabled"));
				return wanted ? "Minion dancing fix turned on. It works from the next Hearthstone start." : "Minion dancing fix turned off.";
			}
			catch (Exception ex)
			{
				Log.Core.Error("could not change the minion dancing fix", ex);
				return "Could not change the fix: " + ex.Message;
			}
		}

		/// <summary>Changes FixMinionDance in Nomi's Kitchen's config. Read when Hearthstone starts.</summary>
		private static string SetKitchen(bool wanted)
		{
			try
			{
				string path = KitchenConfigPath;
				if (!File.Exists(path))
				{
					return "Nomi's Kitchen has not created its settings file yet. Start Hearthstone once, then try again.";
				}
				string text = File.ReadAllText(path);
				if (!FixLine.IsMatch(text))
				{
					return "Could not find the FixMinionDance setting in " + path + ".";
				}
				File.WriteAllText(path, FixLine.Replace(text, "${1}" + (wanted ? "true" : "false")), new System.Text.UTF8Encoding(false));
				Log.Core.Info("Nomi's Kitchen FixMinionDance set to " + wanted);
				return (wanted ? "Minion dancing fix turned on" : "Minion dancing fix turned off") + " in " + Source
					+ ". It applies from the next Hearthstone start. If the nomi.gg app manages Nomi's Kitchen, it may set this back: then change it there.";
			}
			catch (UnauthorizedAccessException)
			{
				return "Windows did not allow changing Nomi's Kitchen's settings file. Change it in the nomi.gg app instead.";
			}
			catch (Exception ex)
			{
				Log.Core.Error("could not change Nomi's Kitchen's setting", ex);
				return "Could not change the setting: " + ex.Message;
			}
		}

		private static void ClearBepInExCache(string pluginsFolder)
		{
			try
			{
				string cache = Path.GetFullPath(Path.Combine(pluginsFolder, "..", "cache", "chainloader_typeloader.dat"));
				if (File.Exists(cache))
				{
					File.Delete(cache);
				}
			}
			catch
			{
			}
		}
	}
}
