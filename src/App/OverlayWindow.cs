using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using HS = RolcsysBGHelper.Game.Hearthstone;

namespace Hearthstone_Deck_Tracker.Windows
{
	/// <summary>
	/// A transparent, always-on-top window laid exactly over Hearthstone's game area. Clicks pass through to the
	/// game, except over elements marked with OverlayExtensions.SetIsOverlayHitTestVisible.
	/// </summary>
	public class OverlayWindow : Window
	{
		private const int GWL_EXSTYLE = -20;

		private const int WS_EX_TRANSPARENT = 0x20;

		private const int WS_EX_TOOLWINDOW = 0x80;

		private const int WS_EX_LAYERED = 0x80000;

		private const int WS_EX_NOACTIVATE = 0x8000000;

		[DllImport("user32.dll")]
		private static extern int GetWindowLong(IntPtr hwnd, int index);

		[DllImport("user32.dll")]
		private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

		[DllImport("user32.dll")]
		private static extern IntPtr GetForegroundWindow();

		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

		[DllImport("user32.dll")]
		private static extern bool SetForegroundWindow(IntPtr hwnd);

		private IntPtr handle;

		private bool clickThrough = true;

		private bool typing;

		/// <summary>True while a text box in the overlay has the keyboard (see <see cref="BeginTyping"/>).</summary>
		public bool Typing => typing;

		/// <summary>
		/// Lets a text box in the overlay take the keyboard: the overlay never takes focus (WS_EX_NOACTIVATE, so the
		/// game keeps it), which also sends every key to the game. Until <see cref="EndTyping"/> (or a click back in
		/// the game) the overlay is the active window. Call it from the box's mouse-down: that click is what lets
		/// Windows give us the foreground.
		/// </summary>
		public void BeginTyping(IInputElement box)
		{
			if (handle == IntPtr.Zero)
			{
				return;
			}
			if (!typing)
			{
				typing = true;
				SetWindowLong(handle, GWL_EXSTYLE, GetWindowLong(handle, GWL_EXSTYLE) & ~WS_EX_NOACTIVATE);
				SetForegroundWindow(handle);
				Activate();
			}
			Keyboard.Focus(box);
		}

		/// <summary>Gives the keyboard back to the game (<paramref name="backToGame"/>: and puts it in front again).</summary>
		public void EndTyping(bool backToGame = true)
		{
			if (!typing)
			{
				return;
			}
			typing = false;
			Keyboard.ClearFocus();
			if (handle != IntPtr.Zero)
			{
				SetWindowLong(handle, GWL_EXSTYLE, GetWindowLong(handle, GWL_EXSTYLE) | WS_EX_NOACTIVATE);
				if (backToGame && GetForegroundWindow() == handle && HS.Window != IntPtr.Zero)
				{
					SetForegroundWindow(HS.Window);
				}
			}
		}

		private int lastLeft = int.MinValue, lastTop, lastWidth, lastHeight;

		private bool lastFitSetting = true;

		/// <summary>
		/// How much smaller the game is than its screen (1 in full screen). The whole overlay is laid out at the
		/// screen's size and shrunk by this, so every panel keeps its place and size relative to the game.
		/// </summary>
		public double Fit { get; private set; } = 1.0;

		/// <summary>The overlay's size for laying out panels (the game's size before the shrink).</summary>
		public double ViewWidth => Canvas.Width;

		public double ViewHeight => Canvas.Height;

		public Canvas Canvas { get; } = new Canvas { Background = Brushes.Transparent, ClipToBounds = true };

		public OverlayWindow()
		{
			Title = "Bob's Grotto overlay";
			WindowStyle = WindowStyle.None;
			AllowsTransparency = true;
			Background = Brushes.Transparent;
			ShowInTaskbar = false;
			Topmost = true;
			ResizeMode = ResizeMode.NoResize;
			ShowActivated = false;
			Content = Canvas;
			Canvas.Background = null;
			Left = -10000;
			Top = -10000;
			Width = 1280;
			Height = 720;
			Canvas.Width = Width;
			Canvas.Height = Height;
			// Clicking back into the game (or anywhere else) ends typing.
			Deactivated += delegate { EndTyping(backToGame: false); };
			SourceInitialized += delegate
			{
				handle = new WindowInteropHelper(this).Handle;
				int style = GetWindowLong(handle, GWL_EXSTYLE);
				SetWindowLong(handle, GWL_EXSTYLE, style | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE);
				// Whether the overlay takes the mouse is decided often (not only on the 100 ms app tick): moving onto
				// a panel and clicking straight away then reaches the panel instead of the game.
				var clicks = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(15) };
				clicks.Tick += delegate
				{
					if (IsVisible)
					{
						UpdateClickThrough();
					}
				};
				clicks.Start();
			};
		}

		public IntPtr Handle => handle;

		/// <summary>Moves the overlay onto Hearthstone and hides it when the game is not in front. Call every tick.</summary>
		public void Follow()
		{
			int left = 0, top = 0, width = 0, height = 0;
			bool show = HS.IsRunning && !HS.IsMinimized && OurAppOrGameInFront() && HS.ClientArea(out left, out top, out width, out height);
			if (!show)
			{
				if (IsVisible)
				{
					Hide();
				}
				return;
			}
			if (!IsVisible)
			{
				Show();
			}
			bool fitSetting = BGCompanion.Settings.Instance.fitToGameWindow;
			if (left != lastLeft || top != lastTop || width != lastWidth || height != lastHeight || fitSetting != lastFitSetting)
			{
				lastFitSetting = fitSetting;
				lastLeft = left;
				lastTop = top;
				lastWidth = width;
				lastHeight = height;
				double sx = 1.0, sy = 1.0;
				var source = PresentationSource.FromVisual(this);
				if (source?.CompositionTarget != null)
				{
					sx = source.CompositionTarget.TransformToDevice.M11;
					sy = source.CompositionTarget.TransformToDevice.M22;
				}
				Left = left / sx;
				Top = top / sy;
				Width = width / sx;
				Height = height / sy;
				double fit = fitSetting ? GameFit(left, top, width, height) : 1.0;
				Fit = fit;
				Canvas.Width = Width / fit;
				Canvas.Height = Height / fit;
				Canvas.LayoutTransform = fit >= 0.999 ? Transform.Identity : new ScaleTransform(fit, fit);
			}
			FitPositions();
			UpdateClickThrough();
		}

		/// <summary>Keeps moved panels in their place when the overlay's size changes (every tick: settings can be reset).</summary>
		private void FitPositions()
		{
			var s = BGCompanion.Settings.Instance;
			bool first = s.positionsWidth <= 0.0;
			if (first && !s.PositionsFit(ViewWidth))
			{
				GuessPositionsScreen(s);
			}
			if (s.FitPositions(ViewWidth, ViewHeight, out double kx, out double ky))
			{
				foreach (var panel in Canvas.Children.OfType<BGCompanion.LeaderBoardPanel>())
				{
					panel.MoveBy(kx, ky);
				}
			}
			if (first)
			{
				BGCompanion.Settings.Save();
			}
		}

		/// <summary>
		/// Positions saved before 2.6.65 don't say which screen they are from. When they can't be from this one, take
		/// the first other screen (main one first) they fit on, with the game's window as it is here (title bar, taskbar).
		/// </summary>
		private void GuessPositionsScreen(BGCompanion.Settings s)
		{
			double dpi = lastWidth / Width;
			int bars = ScreenHeight(lastLeft, lastTop, lastWidth, lastHeight) - lastHeight;
			foreach (var screen in System.Windows.Forms.Screen.AllScreens.OrderByDescending(x => x.Primary))
			{
				int height = screen.Bounds.Height - bars;
				double fit = lastFitSetting ? FitOf(height, screen.Bounds.Height) : 1.0;
				double width = screen.Bounds.Width / dpi / fit;
				if (height > 0 && s.PositionsFit(width))
				{
					s.positionsWidth = width;
					s.positionsHeight = height / dpi / fit;
					return;
				}
			}
		}

		private static int ScreenHeight(int left, int top, int width, int height)
		{
			return System.Windows.Forms.Screen.FromRectangle(new System.Drawing.Rectangle(left, top, Math.Max(1, width), Math.Max(1, height))).Bounds.Height;
		}

		/// <summary>The game's height against its screen's height (a window smaller than the screen gives below 1).</summary>
		private static double GameFit(int left, int top, int width, int height)
		{
			try
			{
				return FitOf(height, ScreenHeight(left, top, width, height));
			}
			catch
			{
				return 1.0;
			}
		}

		private static double FitOf(int height, int screenHeight)
		{
			if (screenHeight <= 0 || height <= 0)
			{
				return 1.0;
			}
			// Panels are placed by the game's height, so its height against the screen's decides.
			double fit = (double)height / screenHeight;
			return fit >= 0.97 ? 1.0 : Math.Max(0.35, fit);
		}

		private bool OurAppOrGameInFront()
		{
			IntPtr fg = GetForegroundWindow();
			if (fg == IntPtr.Zero)
			{
				return false;
			}
			// Only the game itself (or the overlay, while typing in it). The app's own windows (settings, stats,
			// tools) no longer count: every overlay hides as soon as Hearthstone is not the window in front.
			return fg == HS.Window || fg == handle;
		}

		/// <summary>The overlay catches the mouse only while it is over one of our clickable elements.</summary>
		private void UpdateClickThrough()
		{
			if (handle == IntPtr.Zero || !HS.GetCursorPos(out var p))
			{
				return;
			}
			bool overElement = false;
			try
			{
				Point pt = PointFromScreen(new Point(p.X, p.Y));
				var alive = new List<WeakReference<FrameworkElement>>();
				lock (OverlayExtensions.Elements)
				{
					foreach (var weak in OverlayExtensions.Elements)
					{
						if (!weak.TryGetTarget(out var el))
						{
							continue;
						}
						alive.Add(weak);
						if (overElement || !el.IsVisible || el.ActualWidth <= 0 || !OverlayExtensions.GetIsOverlayHitTestVisible(el) || !IsAncestorOf(el) || BGCompanion.OverlayLayout.IsFaded(el))
						{
							continue;
						}
						var bounds = el.TransformToAncestor(this).TransformBounds(new Rect(0, 0, el.ActualWidth, el.ActualHeight));
						if (bounds.Contains(pt))
						{
							overElement = true;
						}
					}
					OverlayExtensions.Elements.Clear();
					OverlayExtensions.Elements.AddRange(alive);
				}
			}
			catch
			{
			}
			SetClickThrough(!overElement);
		}

		private void SetClickThrough(bool on)
		{
			if (on == clickThrough)
			{
				return;
			}
			clickThrough = on;
			int style = GetWindowLong(handle, GWL_EXSTYLE);
			style = on ? (style | WS_EX_TRANSPARENT) : (style & ~WS_EX_TRANSPARENT);
			SetWindowLong(handle, GWL_EXSTYLE, style);
		}
	}
}
