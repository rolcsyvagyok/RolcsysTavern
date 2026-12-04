using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

/// <summary>
/// The "Track scam" toggle beside Bob's shop: one click puts the shop tags' gold star on scam minions
/// (setting <c>trackScam</c>, off by default), without opening a menu. Shows in the shop phase only; same
/// button as the Scam panel's "Track" (<see cref="ScamModule.TrackButton"/>), and both stay in step.
/// By default it sits left of Bob's row, level with his minions; movable and resizable in Move &amp; resize.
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
		var button = ScamModule.TrackButton("Track scam", "Tracking scam");
		button.Margin = new Thickness(0.0);
		root = new Border { Background = Brushes.Transparent, Child = button, LayoutTransform = scale, Visibility = Visibility.Collapsed };
		// In Move & resize the button is dragged instead of switched (the preview handler runs before the button's own).
		root.PreviewMouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayExtensions.SetIsOverlayHitTestVisible(root, true);
		Panel.SetZIndex(root, 950);
		EditMode.Register(root, OverlayName);
	}

	protected override void OnStop()
	{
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
		if (!EditMode.Preview(OverlayName) && (game == null || !game.IsBattlegroundsMatch || game.IsInMenu || Tier7Data.InCombat()))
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
		root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		Size size = root.DesiredSize;
		// Default: just left of a full shop row (seven slots), a little below the tags' line.
		double left = s.trackButtonLeft >= 0.0 ? s.trackButtonLeft : width / 2.0 - 3.5 * s.shopTagStep * height - size.Width - height * 0.02;
		double top = s.trackButtonTop >= 0.0 ? s.trackButtonTop : s.shopTagY * height + height * 0.04;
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
