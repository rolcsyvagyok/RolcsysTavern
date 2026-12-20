using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using BGCompanion;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Windows;
using RolcsysBGHelper.Game;
using Forms = System.Windows.Forms;

namespace RolcsysBGHelper.App
{
	public static class Program
	{
		private static Mutex singleInstance;

		private static BGCompanionPlugin host;

		private static PowerLogReader powerLog;

		private static PowerLogReader screenLog;

		private static GameTracker tracker;

		private static GameRecorder recorder;

		private static Forms.NotifyIcon tray;

		private static Forms.ToolStripMenuItem danceItem;

		private const string ShowEventName = "RolcsysTavern.ShowWindow";

		public static string LogFile => powerLog?.CurrentFile;

		/// <summary>Opens the main window when the exe is started again while the app already runs.</summary>
		private static void ListenForShow()
		{
			var signal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
			var dispatcher = Application.Current.Dispatcher;
			new Thread(() =>
			{
				while (true)
				{
					signal.WaitOne();
					dispatcher.BeginInvoke(new Action(() => MainWindow.ShowWindow()));
				}
			}) { IsBackground = true, Name = "show window" }.Start();
		}

		private static DateTime nextUpdateCheck = DateTime.Now.AddSeconds(20);

		private static bool updateReady;

		[STAThread]
		public static int Main(string[] args)
		{
			if (args.Length == 1 && args[0] == "--selfcheck")
			{
				return SelfCheck.Run();
			}
			if (args.Length == 4 && args[0] == "--reconnect")
			{
				// the elevated helper copy: no window, no single-instance check
				return Game.Reconnect.Run(int.Parse(args[1]), int.Parse(args[2]), args[3]);
			}
			// --admin: started by RestartAsAdmin, the copy it replaces is closing
			bool replacing = args.Contains("--updated") || args.Contains("--admin");
			singleInstance = new Mutex(true, "RolcsysTavern.SingleInstance", out bool first);
			if (!first && !replacing)
			{
				// Already running: bring its window up instead.
				try
				{
					EventWaitHandle.OpenExisting(ShowEventName).Set();
				}
				catch
				{
				}
				return 0;
			}
			if (!first && replacing)
			{
				// The previous copy is closing (after an update, or to come back as admin): wait for it.
				try
				{
					first = singleInstance.WaitOne(TimeSpan.FromSeconds(20));
				}
				catch (AbandonedMutexException)
				{
					first = true;
				}
			}
			if (!first)
			{
				MessageBox.Show("Bob's Grotto is already running (look for its icon next to the clock).", "Bob's Grotto");
				return 0;
			}
			var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
			app.DispatcherUnhandledException += (s, e) =>
			{
				try
				{
					Log.Core.Error("unhandled error", e.Exception);
				}
				catch
				{
				}
				e.Handled = true;
			};
			bool quiet = args.Contains("--tray") || replacing;
			bool updated = args.Contains("--updated");
			app.Startup += delegate
			{
				Start();
				RenameOldShortcuts();
				ListenForShow();
				if (updated)
				{
					// Just updated: say so, with the most important change of this version.
					string notes = Updater.NotesFor(BGCompanionPlugin.PluginVersion);
					string first = notes?.Split('\n').Select(l => l.Trim().TrimStart('-', ' ')).FirstOrDefault(l => l.Length > 0);
					tray?.ShowBalloonTip(6000, "Updated to " + BGCompanionPlugin.PluginVersion, first ?? "Open Updates to see what's new.", Forms.ToolTipIcon.Info);
				}
				if (!quiet)
				{
					MainWindow.ShowWindow();
				}
			};
			app.Exit += delegate { Stop(); };
			return app.Run();
		}

		private static void Start()
		{
			Hearthstone_Deck_Tracker.Config.MigrateOldData();
			FileLogger.Initialize();
			BGCompanion.Settings.Load();
			// The chosen theme from the start (the settings window can open before the overlay runs).
			BGCompanion.Theme.ApplyLook(BGCompanion.Settings.Instance.panelStyle == "glass", Math.Max(0.4, Math.Min(1.0, BGCompanion.Settings.Instance.panelOpacity)), BGCompanion.Settings.Instance.panelTheme);
			Updater.CleanUp();
			Hearthstone.EnsureLogConfig();
			_ = CardDb.LoadAsync();
			Core.OverlayWindow = new OverlayWindow();
			Core.OverlayWindow.Show();
			Core.OverlayWindow.Hide();
			host = new BGCompanionPlugin();
			host.OnLoad();
			powerLog = new PowerLogReader();
			screenLog = new PowerLogReader("LoadingScreen.log", "LoadingScreen.OnSceneLoaded", replayLastGame: false);
			tracker = new GameTracker(powerLog, screenLog);
			recorder = new GameRecorder();
			tracker.GameStarted += recorder.OnGameStarted;
			tracker.GameEnded += recorder.OnGameEnded;
			powerLog.Start();
			screenLog.Start();
			CreateTray();
			var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
			timer.Tick += delegate { Tick(); };
			timer.Start();
			Log.Core.Info("standalone app running");
		}

		private static void Tick()
		{
			try
			{
				tracker.Update();
				LobbyTribes.Update();
				recorder.Update();
				Core.OverlayWindow.Follow();
				host.OnUpdate();
				BGCompanion.OverlayLayout.Tick();
				AutoUpdate();
			}
			catch (Exception ex)
			{
				Log.Core.Error("tick failed", ex);
			}
		}

		/// <summary>Checks GitHub every few hours; installs only when no game is running, so it never interrupts a match.</summary>
		private static async void AutoUpdate()
		{
			if (!BGCompanion.Settings.Instance.autoUpdate || DateTime.Now < nextUpdateCheck)
			{
				return;
			}
			// After a game the result is saved only once the new rating arrives (up to a minute): don't restart before.
			bool safe = !RolcsysBGHelper.Game.GameRecorder.WaitingForRating && (Core.Game.IsInMenu || BGCompanion.Settings.Instance.autoUpdateInGame);
			if (!safe)
			{
				nextUpdateCheck = DateTime.Now.AddMinutes(2);
				return;
			}
			nextUpdateCheck = DateTime.Now.AddHours(updateReady ? 0.05 : 4);
			string result = await Updater.CheckAsync(install: true, userAsked: false);
			FinishUpdate(result);
		}

		public static bool IsAdmin { get; } = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
			.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);

		/// <summary>Starts an elevated copy (Windows asks once) and closes this one, so Reconnect needs no more prompts.</summary>
		public static void RestartAsAdmin()
		{
			try
			{
				Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--admin") { Verb = "runas", UseShellExecute = true });
			}
			catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
			{
				Log.Core.Info("Run as admin: prompt declined");
				return;
			}
			BGCompanion.MatchState.Save();
			Application.Current.Shutdown();
		}

		public static void FinishUpdate(string result)
		{
			if (result != null && result.StartsWith("restart:", StringComparison.Ordinal))
			{
				tray?.ShowBalloonTip(4000, "Bob's Grotto", "Updated to " + result.Substring(8) + ". Restarting...", Forms.ToolTipIcon.Info);
				// Mid-game: keep what this match has shown so far (boards, odds) for the restarted app.
				BGCompanion.MatchState.Save();
				Updater.Restart();
				Application.Current.Shutdown();
			}
			else if (result != null)
			{
				tray?.ShowBalloonTip(5000, "Bob's Grotto", result, Forms.ToolTipIcon.Info);
			}
		}

		/// <summary>Asks before restarting the app during a match.</summary>
		public static bool ConfirmMidGameUpdate()
		{
			return MessageBox.Show("You are in a game. Updating restarts the app for a few seconds.\n\nThe boards seen in this match and the last battle odds are saved and come back after the restart.\n\nUpdate now?",
				"Bob's Grotto", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
		}

		private static async void CheckForUpdatesNow()
		{
			if (!Core.Game.IsInMenu && !ConfirmMidGameUpdate())
			{
				nextUpdateCheck = DateTime.Now;
				return;
			}
			FinishUpdate(await Updater.CheckAsync(install: true, userAsked: true));
		}

		private static void Stop()
		{
			try
			{
				Simulator.Stop();
				powerLog?.Stop();
				screenLog?.Stop();
				host?.OnUnload();
				if (tray != null)
				{
					tray.Visible = false;
					tray.Dispose();
				}
			}
			catch
			{
			}
		}

		/// <summary>
		/// 2.6.6: the app is now called Bob's Grotto. Copies that updated themselves (not through the installer) still
		/// have "Rolcsy's Tavern" shortcuts and an entry under that name in Windows' installed apps: rename them.
		/// </summary>
		private static void RenameOldShortcuts()
		{
			try
			{
				foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Startup })
				{
					string dir = Environment.GetFolderPath(folder);
					string old = Path.Combine(dir, "Rolcsy's Tavern.lnk");
					string now = Path.Combine(dir, "Bob's Grotto.lnk");
					if (File.Exists(old))
					{
						if (File.Exists(now))
						{
							File.Delete(old);
						}
						else
						{
							File.Move(old, now);
						}
					}
				}
				using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{8F4C2A61-5B7E-4C1D-9E3A-2B6D7F0A1C55}_is1", true);
				if (key != null && (key.GetValue("DisplayName") as string) != "Bob's Grotto")
				{
					key.SetValue("DisplayName", "Bob's Grotto");
					key.SetValue("Publisher", "Bob's Grotto");
					Log.Core.Info("renamed: shortcuts and the installed-apps entry are now Bob's Grotto");
				}
			}
			catch (Exception ex)
			{
				Log.Core.Debug("renaming old shortcuts: " + ex.Message);
			}
		}

		private static void CreateTray()
		{
			var menu = new Forms.ContextMenuStrip();
			menu.Items.Add("Open Bob's Grotto", null, delegate { MainWindow.ShowWindow(); });
			menu.Items.Add("Open stats page", null, delegate { StatsPage.Open(); });
			menu.Items.Add(new Forms.ToolStripSeparator());
			danceItem = new Forms.ToolStripMenuItem("Fix minion dancing") { CheckOnClick = true };
			danceItem.Click += delegate { ToggleDance(danceItem.Checked); };
			menu.Items.Add(danceItem);
			var hover = new Forms.ToolStripMenuItem("Show opponent boards on hover") { CheckOnClick = true, Checked = BGCompanion.Settings.Instance.showOpponentBoards };
			hover.Click += delegate
			{
				BGCompanion.Settings.Instance.showOpponentBoards = hover.Checked;
				BGCompanion.Settings.Save();
			};
			menu.Items.Add(hover);
			var autostart = new Forms.ToolStripMenuItem("Start with Windows") { CheckOnClick = true, Checked = Autostart.Enabled };
			autostart.Click += delegate { Autostart.Enabled = autostart.Checked; };
			menu.Items.Add(autostart);
			var autoUpdate = new Forms.ToolStripMenuItem("Update automatically") { CheckOnClick = true, Checked = BGCompanion.Settings.Instance.autoUpdate };
			autoUpdate.Click += delegate
			{
				BGCompanion.Settings.Instance.autoUpdate = autoUpdate.Checked;
				BGCompanion.Settings.Save();
			};
			menu.Items.Add(autoUpdate);
			menu.Items.Add("Check for updates", null, delegate { MainWindow.ShowWindow("Updates"); });
			menu.Items.Add(new Forms.ToolStripSeparator());
			menu.Items.Add("Open log folder", null, delegate
			{
				try
				{
					Process.Start("explorer.exe", Hearthstone_Deck_Tracker.Config.AppDataPath);
				}
				catch
				{
				}
			});
			menu.Items.Add("Status", null, delegate { ShowStatus(); });
			menu.Items.Add("Exit", null, delegate { Application.Current.Shutdown(); });
			menu.Opening += delegate
			{
				var state = DanceFix.Current;
				danceItem.Enabled = true;
				danceItem.Checked = state == DanceFix.State.On;
				danceItem.Text = state == DanceFix.State.NotInstalled ? "Fix minion dancing (not installed)" : "Fix minion dancing";
			};
			tray = new Forms.NotifyIcon
			{
				Text = "Bob's Grotto",
				Icon = MakeIcon(),
				ContextMenuStrip = menu,
				Visible = true
			};
			tray.DoubleClick += delegate { MainWindow.ShowWindow(); };
		}

		private static void ToggleDance(bool on)
		{
			string message = DanceFix.Apply(on);
			BGCompanion.Settings.Instance.fixMinionDance = DanceFix.Current == DanceFix.State.On;
			BGCompanion.Settings.Save();
			if (message != null)
			{
				tray.ShowBalloonTip(5000, "Minion dancing fix", message, Forms.ToolTipIcon.Info);
			}
		}

		private static void ShowStatus()
		{
			var game = Core.Game;
			string text = string.Join("\n", new[]
			{
				$"Version {BGCompanionPlugin.PluginVersion}",
				"Hearthstone: " + (Hearthstone.IsRunning ? "running" : "not running") + (Hearthstone.InstallFolder != null ? $" ({Hearthstone.InstallFolder})" : ""),
				"Reading: " + (powerLog.CurrentFile ?? "no Power.log yet") + $" ({powerLog.LinesRead:N0} lines)",
				"Screen: " + (game.CurrentMode ?? "?") + (game.IsInMenu ? "" : $", in a game ({game.CurrentGameType}, turn {game.GetTurnNumber()})"),
				"Card data: " + (CardDb.Loaded ? $"{CardDb.Count:N0} cards" : "loading..."),
				"You: " + (ClientInfo.BattleTag() ?? "not seen yet") + (ClientInfo.Rating() is var r && (r.Solo > 0 || r.Duos > 0) ? $", rating {Math.Max(r.Solo, r.Duos):N0}" : ""),
				"Lobby tribes: " + (LobbyTribes.Seen.Count > 0 ? string.Join(", ", LobbyTribes.Seen) + (LobbyTribes.Seen.Count < 5 ? " (still looking)" : "") : "not seen yet"),
				DanceFix.Describe(),
				"Game memory: " + Memory.Status,
				"Battle simulator: " + SimRuntime.Status + " / " + Simulator.Status,
				"Updates: " + Updater.Status
			});
			MessageBox.Show(text, "Bob's Grotto");
		}

		/// <summary>A small gold hexagon for the tray.</summary>
		private static Icon MakeIcon()
		{
			using var bmp = new Bitmap(32, 32);
			using (var g = Graphics.FromImage(bmp))
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				var pts = new PointF[6];
				for (int i = 0; i < 6; i++)
				{
					double a = Math.PI / 3 * i - Math.PI / 2;
					pts[i] = new PointF(16 + 14 * (float)Math.Cos(a), 16 + 14 * (float)Math.Sin(a));
				}
				using var fill = new SolidBrush(System.Drawing.Color.FromArgb(28, 32, 34));
				using var pen = new Pen(System.Drawing.Color.FromArgb(242, 179, 61), 3);
				g.FillPolygon(fill, pts);
				g.DrawPolygon(pen, pts);
				for (int i = 0; i < 6; i++)
				{
					double a = Math.PI / 3 * i - Math.PI / 2;
					pts[i] = new PointF(16 + 6 * (float)Math.Cos(a), 16 + 6 * (float)Math.Sin(a));
				}
				using var gold = new SolidBrush(System.Drawing.Color.FromArgb(242, 179, 61));
				g.FillPolygon(gold, pts);
			}
			return Icon.FromHandle(bmp.GetHicon());
		}
	}

	/// <summary>Start with Windows via the current user's Run key.</summary>
	public static class Autostart
	{
		private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";

		/// <summary>Where Task Manager > Startup apps keeps its on/off; an odd first byte means turned off there.</summary>
		private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

		private const string Name = "RolcsysTavern";

		public static bool Enabled
		{
			get
			{
				using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key);
				using var approved = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ApprovedKey);
				bool turnedOff = approved?.GetValue(Name) is byte[] b && b.Length > 0 && (b[0] & 1) == 1;
				return k?.GetValue(Name) != null && !turnedOff;
			}
			set
			{
				using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Key);
				if (value)
				{
					k.SetValue(Name, "\"" + Process.GetCurrentProcess().MainModule.FileName + "\" --tray");
					using var approved = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ApprovedKey, true);
					approved?.DeleteValue(Name, false);
				}
				else
				{
					k.DeleteValue(Name, false);
				}
			}
		}
	}
}
