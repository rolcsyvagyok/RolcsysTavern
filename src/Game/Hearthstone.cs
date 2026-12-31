using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using BGCompanion;

namespace RolcsysBGHelper.Game
{
	/// <summary>Finds the Hearthstone process, its window, its install folder and its logs.</summary>
	public static class Hearthstone
	{
		[StructLayout(LayoutKind.Sequential)]
		public struct RECT
		{
			public int Left, Top, Right, Bottom;
		}

		[StructLayout(LayoutKind.Sequential)]
		public struct POINT
		{
			public int X, Y;
		}

		[DllImport("user32.dll")]
		private static extern IntPtr FindWindow(string cls, string title);

		[DllImport("user32.dll")]
		private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

		[DllImport("user32.dll")]
		private static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);

		[DllImport("user32.dll")]
		private static extern IntPtr GetForegroundWindow();

		[DllImport("user32.dll")]
		private static extern bool IsIconic(IntPtr hWnd);

		[DllImport("user32.dll")]
		public static extern bool GetCursorPos(out POINT point);

		private static string installFolder;

		private static DateTime lastWindowLookup;

		private static IntPtr window;

		public static IntPtr Window
		{
			get
			{
				if (window != IntPtr.Zero && (DateTime.Now - lastWindowLookup).TotalSeconds < 2)
				{
					return window;
				}
				lastWindowLookup = DateTime.Now;
				window = FindWindow("UnityWndClass", "Hearthstone");
				return window;
			}
		}

		public static bool IsRunning => Window != IntPtr.Zero;

		public static bool IsMinimized => Window != IntPtr.Zero && IsIconic(Window);

		public static bool IsForeground(IntPtr ownWindow)
		{
			IntPtr fg = GetForegroundWindow();
			return fg != IntPtr.Zero && (fg == Window || fg == ownWindow);
		}

		/// <summary>The game's drawing area on screen, in pixels.</summary>
		public static bool ClientArea(out int left, out int top, out int width, out int height)
		{
			left = top = width = height = 0;
			IntPtr hwnd = Window;
			if (hwnd == IntPtr.Zero || !GetClientRect(hwnd, out var r))
			{
				return false;
			}
			var p = new POINT();
			ClientToScreen(hwnd, ref p);
			left = p.X;
			top = p.Y;
			width = r.Right - r.Left;
			height = r.Bottom - r.Top;
			return width > 0 && height > 0;
		}

		public static string InstallFolder
		{
			get
			{
				if (installFolder != null)
				{
					return installFolder;
				}
				string custom = Settings.Instance.hearthstoneFolder;
				if (!string.IsNullOrWhiteSpace(custom) && Directory.Exists(custom))
				{
					return installFolder = custom;
				}
				try
				{
					var p = Process.GetProcessesByName("Hearthstone").FirstOrDefault();
					string exe = p?.MainModule?.FileName;
					if (exe != null)
					{
						installFolder = Path.GetDirectoryName(exe);
						Log.Core.Info("Hearthstone folder: " + installFolder);
						return installFolder;
					}
				}
				catch (Exception ex)
				{
					Log.Core.Debug("Hearthstone path from the process failed: " + ex.Message);
				}
				string fromRegistry = FromRegistry();
				if (fromRegistry != null)
				{
					Log.Core.Info("Hearthstone folder (from Battle.net's install entry): " + fromRegistry);
					return installFolder = fromRegistry;
				}
				foreach (string dir in new[] { @"C:\Program Files (x86)\Hearthstone", @"C:\Program Files\Hearthstone", @"D:\Hearthstone", @"D:\Games\Hearthstone" })
				{
					if (File.Exists(Path.Combine(dir, "Hearthstone.exe")))
					{
						return installFolder = dir;
					}
				}
				return null;
			}
		}

		public static void ForgetInstallFolder() => installFolder = null;

		/// <summary>
		/// Cuts the game's connection so it rejoins and skips the fight (see <see cref="Game.Reconnect"/>). The work
		/// runs in an elevated copy of this exe, so Windows asks for admin (UAC) on every press.
		/// </summary>
		private static DateTime blockUntil = DateTime.MinValue;

		/// <summary>Presses stay ignored this long after the block, so none cuts the rejoin that follows it.</summary>
		private const int RejoinSeconds = 4;

		public static void Reconnect()
		{
			// each run deletes the shared firewall rule first, so a second press would end the first block early
			if (DateTime.Now < blockUntil)
			{
				Log.Core.Info("Reconnect: still blocking from the last press, ignored");
				return;
			}
			string exe = InstallFolder == null ? null : Path.Combine(InstallFolder, "Hearthstone.exe");
			if (exe == null || !File.Exists(exe))
			{
				Log.Core.Info("Reconnect: Hearthstone.exe not found");
				return;
			}
			MatchState.SaveForReconnect();
			int min = (int)Settings.Instance.reconnectMinSeconds, max = (int)Settings.Instance.reconnectMaxSeconds;
			string what = $"Reconnect: blocking Hearthstone's game server {Game.Reconnect.GameServerIp(exe) ?? "(not in GameNetLogger.log, port 3724)"} for {min}-{max} s";
			if (RolcsysBGHelper.App.Program.IsAdmin)
			{
				blockUntil = DateTime.Now.AddSeconds(Math.Max(min, max) + RejoinSeconds);
				System.Threading.Tasks.Task.Run(() => Game.Reconnect.Run(min, max, exe));
				Log.Core.Info(what);
				return;
			}
			string self = Process.GetCurrentProcess().MainModule.FileName;
			try
			{
				Process.Start(new ProcessStartInfo(self, $"--reconnect {min} {max} \"{exe}\"") { Verb = "runas", UseShellExecute = true });
				blockUntil = DateTime.Now.AddSeconds(Math.Max(min, max) + RejoinSeconds);
				Log.Core.Info(what);
			}
			catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
			{
				Log.Core.Info("Reconnect: admin prompt declined");
			}
		}

		/// <summary>Where Battle.net installed Hearthstone (the same place the setup looks).</summary>
		private static string FromRegistry()
		{
			string[] keys =
			{
				@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone",
				@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone",
				@"SOFTWARE\WOW6432Node\Blizzard Entertainment\Hearthstone",
				@"SOFTWARE\Blizzard Entertainment\Hearthstone"
			};
			foreach (string key in keys)
			{
				try
				{
					using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(key);
					string dir = (k?.GetValue("InstallLocation") ?? k?.GetValue("InstallPath")) as string;
					if (!string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, "Hearthstone.exe")))
					{
						return dir.TrimEnd('\\');
					}
				}
				catch
				{
				}
			}
			return null;
		}

		/// <summary>The log Hearthstone is writing right now (Logs\Hearthstone_*\Power.log), or null.</summary>
		public static string CurrentLog(string fileName)
		{
			string root = InstallFolder;
			if (root == null)
			{
				return null;
			}
			string logs = Path.Combine(root, "Logs");
			if (Directory.Exists(logs))
			{
				var newest = new DirectoryInfo(logs).GetDirectories("Hearthstone_*").OrderByDescending(d => d.CreationTimeUtc).FirstOrDefault();
				if (newest != null)
				{
					return Path.Combine(newest.FullName, fileName);
				}
				string flat = Path.Combine(logs, fileName);
				if (File.Exists(flat))
				{
					return flat;
				}
			}
			return null;
		}

		/// <summary>Makes sure Hearthstone writes the Power log (it is off unless log.config turns it on).</summary>
		public static bool EnsureLogConfig()
		{
			bool a = EnsureLogSection("Power");
			bool b = EnsureLogSection("LoadingScreen");
			return a || b;
		}

		private static bool EnsureLogSection(string name)
		{
			try
			{
				string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Blizzard", "Hearthstone");
				string path = Path.Combine(dir, "log.config");
				string text = File.Exists(path) ? File.ReadAllText(path) : "";
				string section = "[" + name + "]";
				string wanted = section + "\r\nLogLevel=1\r\nFilePrinting=true\r\nConsolePrinting=false\r\nScreenPrinting=false\r\nVerbose=true\r\n";
				int at = text.IndexOf(section, StringComparison.OrdinalIgnoreCase);
				if (at >= 0)
				{
					int end = text.IndexOf("\n[", at + section.Length, StringComparison.Ordinal);
					string current = end < 0 ? text.Substring(at) : text.Substring(at, end + 1 - at);
					bool ok = current.IndexOf("FilePrinting=true", StringComparison.OrdinalIgnoreCase) >= 0
						&& current.IndexOf("Verbose=true", StringComparison.OrdinalIgnoreCase) >= 0
						&& current.IndexOf("LogLevel=1", StringComparison.OrdinalIgnoreCase) >= 0;
					if (ok)
					{
						return false;
					}
					text = text.Substring(0, at) + wanted + (end < 0 ? "" : text.Substring(end + 1));
				}
				else
				{
					text = text.TrimEnd() + (text.Length > 0 ? "\r\n\r\n" : "") + wanted;
				}
				Directory.CreateDirectory(dir);
				File.WriteAllText(path, text, new UTF8Encoding(false));
				Log.Core.Info($"turned on Hearthstone's {name} log in {path} (restart Hearthstone if it is open)");
				return true;
			}
			catch (Exception ex)
			{
				Log.Core.Error("could not update Hearthstone's log.config", ex);
				return false;
			}
		}
	}
}
