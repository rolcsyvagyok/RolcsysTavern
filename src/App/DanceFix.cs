using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BGCompanion;

namespace RolcsysBGHelper.App
{
	/// <summary>
	/// Turns the "Nomi Can't Dance" fix (from the Nomi's Kitchen project) on or off, if it is installed.
	/// The fix itself is a BepInEx mod that lives in Hearthstone's folder and is not part of this app;
	/// this only renames its file to enable or disable it. Takes effect the next time Hearthstone starts.
	/// </summary>
	public static class DanceFix
	{
		private const string FileName = "com.community.hs.NomiCantDance.dll";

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
					return "Minion dancing fix: on";
				case State.Off:
					return "Minion dancing fix: off";
				default:
					return "Minion dancing fix: not installed (install Nomi's Kitchen once)";
			}
		}

		/// <summary>Applies the setting. Returns a message for the user, or null when nothing changed.</summary>
		public static string Apply(bool wanted)
		{
			string folder = PluginsFolder;
			var state = Current;
			if (state == State.NotInstalled)
			{
				return "The minion dancing fix is not installed. Install it once with the Nomi's Kitchen installer (it lives in Hearthstone's BepInEx\\plugins folder), then turn it on here.";
			}
			if ((state == State.On) == wanted)
			{
				return null;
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
