using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

/// <summary>
/// The "Tracking" switch, bottom left beside the player's name: one click turns the tracking of my minions on or
/// off (setting <c>trackMinions</c>, on by default): the gold star pins in Bob's shop on the pinned comp's minions
/// (key, add-ons, My minions) and, if the Scam panel's "Add to tracked" is on, the scam minions. Shows the whole game.
/// Movable and resizable in Move &amp; resize.
/// </summary>
public class TrackButtonModule : Module
{
	public const string OverlayName = "Tracking";

	private Border root;

	private readonly ScaleTransform scale = new ScaleTransform(1.0, 1.0);

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	public override string Name => OverlayName;

	public override ModuleLog Log => BGCompanion.Log.Tier7;

	public override bool EnabledInSettings => Settings.Instance.showShopTags && Settings.Instance.showTrackButton;

	protected override void OnStart()
	{
		var pill = MakeSwitch(out Action<bool> paintSwitch);
		var row = new StackPanel { Orientation = Orientation.Horizontal };
		row.Children.Add(pill);
		row.Children.Add(MakeReconnect());
		row.Children.Add(MakePill("", "Card pool", "BROWSE", CardPoolGold, "Card pool: Timewarps, quests, buddies, trinkets and Darkmoon prizes in one big menu. Click again to close.", DiscoveriesModule.Toggle, 0.4));
		if (!RolcsysBGHelper.App.Program.IsAdmin)
		{
			row.Children.Add(MakeRunAsAdmin());
		}
		root = new Border { Background = Brushes.Transparent, Child = row, LayoutTransform = scale, Visibility = Visibility.Collapsed, Cursor = Cursors.Hand };
		bool hover = false;
		void Paint() => paintSwitch(hover);
		// Hover and click on the switch itself: on the whole row, pointing at Reconnect or Card pool lit Tracking up too.
		pill.MouseEnter += delegate { hover = true; Paint(); };
		pill.MouseLeave += delegate { hover = false; Paint(); };
		paint = Paint;
		TrackingChanged += paint;
		// Acts on mouse-down (mouse-up is sometimes lost over the game). In Move & resize it is dragged instead.
		pill.MouseLeftButtonDown += (o, e) =>
		{
			if (!Settings.Instance.editOverlays)
			{
				e.Handled = true;
				Toggle();
			}
		};
		// A click in the gaps between the pills does nothing (and never reaches the game).
		root.MouseLeftButtonDown += (o, e) => e.Handled |= !Settings.Instance.editOverlays;
		root.PreviewMouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayExtensions.SetIsOverlayHitTestVisible(root, true);
		Panel.SetZIndex(root, 950);
		EditMode.Register(root, OverlayName);
	}

	/// <summary>
	/// The switch itself: a dark pill with the shop pin's star badge, "Tracking" with its state under it,
	/// and a slide switch; all gold and glowing when on, greys when off. <paramref name="paint"/>(hover) repaints it.
	/// </summary>
	internal static Border MakeSwitch(out Action<bool> paint)
	{
		var gold = Theme.Frozen(ShopTagsModule.TagColor);
		var badge = new Border
		{
			Width = 26.0,
			Height = 26.0,
			CornerRadius = new CornerRadius(13.0),
			BorderThickness = new Thickness(1.5),
			VerticalAlignment = VerticalAlignment.Center,
			Child = new Canvas { Width = 26.0, Height = 26.0, Margin = new Thickness(-1.5) }
		};
		var star = ShopTagsModule.Star(26.0, 8.0, Ink);
		((Canvas)badge.Child).Children.Add(star);
		var title = new TextBlock { Text = "Tracking", FontFamily = Theme.Ui, FontWeight = FontWeights.SemiBold, FontSize = 13.5 };
		var state = new TextBlock { FontFamily = Theme.Ui, FontWeight = FontWeights.Bold, FontSize = 9.5, Margin = new Thickness(0.0, -1.0, 0.0, 0.0) };
		var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8.0, 0.0, 12.0, 0.0) };
		texts.Children.Add(title);
		texts.Children.Add(state);
		var knob = new Border { Width = 14.0, Height = 14.0, CornerRadius = new CornerRadius(7.0), VerticalAlignment = VerticalAlignment.Center };
		var track = new Border
		{
			Width = 34.0,
			Height = 20.0,
			CornerRadius = new CornerRadius(10.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(2.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = knob
		};
		var row = new StackPanel { Orientation = Orientation.Horizontal };
		row.Children.Add(badge);
		row.Children.Add(texts);
		row.Children.Add(track);
		var pill = new Border
		{
			Child = row,
			CornerRadius = new CornerRadius(19.0),
			BorderThickness = new Thickness(1.5),
			Padding = new Thickness(5.0, 5.0, 8.0, 5.0),
			Background = Theme.Frozen(Color.FromArgb(235, 22, 24, 27))
		};
		var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = ShopTagsModule.TagColor, BlurRadius = 14.0, ShadowDepth = 0.0, Opacity = 0.0 };
		pill.Effect = glow;
		// 1.35 in 2.6.33 (owner: too small), 1.1 in 2.6.44 (owner: smaller, with Reconnect beside it); Move & resize scales on top.
		pill.LayoutTransform = new ScaleTransform(PillScale, PillScale);
		paint = Paint;
		Paint(false);
		return pill;
		void Paint(bool hover)
		{
			bool on = Settings.Instance.trackMinions;
			badge.Background = on ? gold : OffFill;
			badge.BorderBrush = on ? Ink : OffLine;
			star.Fill = on ? Ink : OffStar;
			title.Foreground = on ? Bright : hover ? Bright : Dim;
			state.Text = on ? "ON" : "OFF";
			state.Foreground = on ? gold : OffLine;
			track.Background = on ? gold : OffFill;
			track.BorderBrush = on ? gold : OffLine;
			knob.Background = on ? Ink : Dim;
			knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
			pill.BorderBrush = on ? gold : hover ? Dim : OffLine;
			glow.Opacity = on ? 0.55 : 0.0;
			pill.ToolTip = on
				? "Your tracked minions (the pinned comp's minions, and scam minions if added in the Scam panel) get a gold star in Bob's shop. Click to turn it off."
				: "Tracking is off: no stars in Bob's shop. Click to turn it on.";
		}
	}

	/// <summary>The "Reconnect" pill beside the switch: cuts the game's connection so it rejoins and skips the fight.</summary>
	internal static Border MakeReconnect() => MakePill("", "Reconnect", "SKIP FIGHT", ReconnectBlue,
		RolcsysBGHelper.App.Program.IsAdmin
			? "Cut the game's connection for a few seconds so it rejoins and skips the fight."
			: "Cut the game's connection for a few seconds so it rejoins and skips the fight. Windows asks for admin each time (Run as admin: only once).",
		RolcsysBGHelper.Game.Hearthstone.Reconnect);

	/// <summary>"Run as admin" beside Reconnect (only while not admin): reopens the app elevated, so Reconnect stops asking.</summary>
	internal static Border MakeRunAsAdmin() => MakePill("", "Admin", "ASK ONCE", AdminAmber,
		"Reopen Bob's Grotto as admin (Windows asks once), so Reconnect works without asking every time.",
		RolcsysBGHelper.App.Program.RestartAsAdmin);

	private const double PillScale = 1.1;

	private static readonly Color ReconnectBlue = Color.FromRgb(92, 178, 255);

	private static readonly Color AdminAmber = Color.FromRgb(240, 160, 70);

	// The gold of the menu's frame (Theme.Gold).
	private static readonly Color CardPoolGold = Color.FromRgb(242, 179, 61);

	/// <summary>
	/// An action pill in the Tracking switch's shape: round badge with a glyph, title with a small caption under it.
	/// Greys at rest; the accent colour lights the badge, border and glow on hover, and flashes on a press.
	/// </summary>
	private static Border MakePill(string glyph, string text, string caption, Color accentColor, string tip, Action click, double guardSeconds = 2.0)
	{
		// Each pill has its own repeat guard (Reconnect: 2 s, so a double click does not block twice).
		var lastClick = DateTime.MinValue;
		var accent = Theme.Frozen(accentColor);
		var icon = new TextBlock { Text = glyph, FontFamily = Theme.GlyphFont, FontSize = 13.0, Foreground = accent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
		var badge = new Border
		{
			Width = 26.0,
			Height = 26.0,
			CornerRadius = new CornerRadius(13.0),
			BorderThickness = new Thickness(1.5),
			VerticalAlignment = VerticalAlignment.Center,
			Child = icon
		};
		var title = new TextBlock { Text = text, FontFamily = Theme.Ui, FontWeight = FontWeights.SemiBold, FontSize = 13.5 };
		var sub = new TextBlock { Text = caption, FontFamily = Theme.Ui, FontWeight = FontWeights.Bold, FontSize = 9.5, Foreground = accent, Margin = new Thickness(0.0, -1.0, 0.0, 0.0) };
		var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8.0, 0.0, 6.0, 0.0) };
		texts.Children.Add(title);
		texts.Children.Add(sub);
		var row = new StackPanel { Orientation = Orientation.Horizontal };
		row.Children.Add(badge);
		row.Children.Add(texts);
		var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = accentColor, BlurRadius = 14.0, ShadowDepth = 0.0, Opacity = 0.0 };
		var b = new Border
		{
			Child = row,
			CornerRadius = new CornerRadius(19.0),
			BorderThickness = new Thickness(1.5),
			Padding = new Thickness(5.0, 5.0, 8.0, 5.0),
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
			Background = Theme.Frozen(Color.FromArgb(235, 22, 24, 27)),
			LayoutTransform = new ScaleTransform(PillScale, PillScale),
			Effect = glow,
			ToolTip = tip
		};
		void Paint(bool hot)
		{
			badge.Background = hot ? accent : OffFill;
			badge.BorderBrush = hot ? accent : OffLine;
			icon.Foreground = hot ? Ink : accent;
			title.Foreground = hot ? Bright : Dim;
			b.BorderBrush = hot ? accent : OffLine;
			glow.Opacity = hot ? 0.55 : 0.0;
		}
		Paint(false);
		b.MouseEnter += delegate { Paint(true); };
		b.MouseLeave += delegate { Paint(false); };
		b.MouseLeftButtonDown += (o, e) =>
		{
			// in Move & resize the whole row is dragged instead (root's preview handler)
			if (Settings.Instance.editOverlays)
			{
				return;
			}
			// Handled even inside the guard, else the click falls through to the row and switches Tracking.
			e.Handled = true;
			if ((DateTime.Now - lastClick).TotalSeconds < guardSeconds)
			{
				return;
			}
			lastClick = DateTime.Now;
			glow.Opacity = 1.0; // press flash; the next hover change settles it
			click();
		};
		return b;
	}

	/// <summary>Raised when tracking is switched, so the switch repaints.</summary>
	internal static event Action TrackingChanged;

	private static DateTime lastToggle = DateTime.MinValue;

	/// <summary>Switches tracking (with a 400 ms guard against a double click switching it straight back).</summary>
	internal static void Toggle()
	{
		if ((DateTime.Now - lastToggle).TotalMilliseconds < 400.0)
		{
			return;
		}
		lastToggle = DateTime.Now;
		Settings.Instance.trackMinions = !Settings.Instance.trackMinions;
		Settings.Save();
		TrackingChanged?.Invoke();
		BGCompanion.Log.Tier7.Info("tracking " + (Settings.Instance.trackMinions ? "on: tracked minions get a star in Bob's shop" : "off: no stars in Bob's shop"));
	}

	// Fixed colours (it sits on the game board, like the shop pins): gold when on, greys when off.
	private static readonly Brush Ink = Theme.Frozen(Color.FromRgb(24, 18, 8));

	private static readonly Brush Bright = Theme.Frozen(Color.FromRgb(240, 236, 226));

	private static readonly Brush Dim = Theme.Frozen(Color.FromRgb(170, 170, 170));

	private static readonly Brush OffFill = Theme.Frozen(Color.FromRgb(52, 55, 60));

	private static readonly Brush OffLine = Theme.Frozen(Color.FromRgb(105, 108, 114));

	private static readonly Brush OffStar = Theme.Frozen(Color.FromRgb(140, 142, 148));

	private Action paint;

	protected override void OnStop()
	{
		TrackingChanged -= paint;
		if (root != null)
		{
			EditMode.Unregister(root);
			Core.OverlayCanvas.Children.Remove(root);
		}
		root = null;
	}

	protected override void OnHide()
	{
		if (root != null)
		{
			root.Visibility = Visibility.Collapsed;
		}
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		if (!EditMode.Preview(OverlayName) && (game == null || !game.IsBattlegroundsMatch || game.IsInMenu))
		{
			OnHide();
			return;
		}
		double wanted = Math.Max(0.5, Math.Min(2.5, Settings.Instance.trackButtonScale));
		if (Math.Abs(scale.ScaleX - wanted) > 0.001)
		{
			scale.ScaleX = scale.ScaleY = wanted;
		}
		Position();
		root.Visibility = Visibility.Visible;
	}

	private void Position()
	{
		var s = Settings.Instance;
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		// Default: just below the leaderboard, lined up with its left edge (where the owner marked it). The game lays
		// the leaderboard out from the screen's centre in units of its height, so the spot is too (a fraction of the
		// width drifted right of it in wider windows).
		double left = s.trackButtonLeft >= 0.0 ? s.trackButtonLeft : width / 2.0 - height * 0.69;
		double top = s.trackButtonTop >= 0.0 ? s.trackButtonTop : height * 0.875;
		Canvas.SetLeft(root, Math.Round(Math.Max(0.0, left)));
		Canvas.SetTop(root, Math.Round(Math.Max(0.0, top)));
	}

	private void OnDown(object sender, MouseButtonEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			dragging = true;
			downMouse = e.GetPosition(Core.OverlayCanvas);
			downPos = new Point(Canvas.GetLeft(root), Canvas.GetTop(root));
			root.CaptureMouse();
			e.Handled = true;
		}
	}

	private void OnMove(object sender, MouseEventArgs e)
	{
		if (!dragging)
		{
			return;
		}
		if (e.LeftButton != MouseButtonState.Pressed)
		{
			OnUp(sender, null);
			return;
		}
		Point p = e.GetPosition(Core.OverlayCanvas);
		Point snapped = EditMode.Snap(root, downPos.X + p.X - downMouse.X, downPos.Y + p.Y - downMouse.Y, Canvas.GetLeft(root), Canvas.GetTop(root));
		Settings.Instance.trackButtonLeft = Math.Max(0.0, snapped.X);
		Settings.Instance.trackButtonTop = Math.Max(0.0, snapped.Y);
		Position();
	}

	private void OnUp(object sender, MouseButtonEventArgs e)
	{
		if (dragging)
		{
			dragging = false;
			root.ReleaseMouseCapture();
			Settings.Save();
			if (e != null)
			{
				e.Handled = true;
			}
		}
	}

	private void OnWheel(object sender, MouseWheelEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			double next = EditMode.SnapScale(root, scale.ScaleX, scale.ScaleX + (e.Delta > 0 ? 0.1 : -0.1));
			Settings.Instance.trackButtonScale = Math.Max(0.5, Math.Min(2.5, next));
			Settings.Save();
			e.Handled = true;
		}
	}
}
