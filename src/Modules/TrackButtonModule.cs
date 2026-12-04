using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

/// <summary>
/// The "TRACKING: [on]" / "TRACKING: [off]" text switch, bottom left beside the player's name (the owner's
/// sketch): one click switches Track scam (setting <c>trackScam</c>, off by default; the shop tags' gold star on
/// scam minions, and them under "My minions"), without opening a menu. Shows the whole game; stays in step with
/// the Scam panel's "Track" button (<see cref="ScamModule.TrackChanged"/>). Movable and resizable in Move &amp; resize.
/// </summary>
public class TrackButtonModule : Module
{
	public const string OverlayName = "Track scam";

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
		var text = new TextBlock
		{
			FontFamily = Theme.Ui,
			FontWeight = FontWeights.Bold,
			FontSize = 24.0,
			Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 6.0, ShadowDepth = 0.0, Opacity = 0.9 }
		};
		root = new Border { Background = Brushes.Transparent, Child = text, LayoutTransform = scale, Visibility = Visibility.Collapsed, Cursor = Cursors.Hand, Padding = new Thickness(4.0, 0.0, 4.0, 0.0) };
		void Paint()
		{
			bool on = Settings.Instance.trackScam;
			text.Text = on ? "TRACKING: [on]" : "TRACKING: [off]";
			text.Foreground = on ? On : Off;
			root.ToolTip = on
				? "Scam minions get a gold star in Bob's shop and show under My minions. Click to stop."
				: "Click to track scam minions: a gold star on them in Bob's shop, and listed under My minions.";
		}
		Paint();
		paint = Paint;
		ScamModule.TrackChanged += paint;
		// Acts on mouse-down (mouse-up is sometimes lost over the game). In Move & resize it is dragged instead.
		root.MouseLeftButtonDown += (o, e) =>
		{
			if (!Settings.Instance.editOverlays)
			{
				e.Handled = true;
				ScamModule.ToggleTrack();
			}
		};
		root.PreviewMouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayExtensions.SetIsOverlayHitTestVisible(root, true);
		Panel.SetZIndex(root, 950);
		EditMode.Register(root, OverlayName);
	}

	private static readonly Brush On = Theme.Frozen(Color.FromRgb(236, 52, 52));

	private static readonly Brush Off = Theme.Frozen(Color.FromRgb(160, 160, 160));

	private Action paint;

	protected override void OnStop()
	{
		ScamModule.TrackChanged -= paint;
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
		// Default: bottom left, right of the leaderboard, level with the player's name (as in the owner's sketch).
		double left = s.trackButtonLeft >= 0.0 ? s.trackButtonLeft : width * 0.09;
		double top = s.trackButtonTop >= 0.0 ? s.trackButtonTop : height * 0.87;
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
