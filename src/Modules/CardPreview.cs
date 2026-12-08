using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Hearthstone_Deck_Tracker.API;

namespace BGCompanion;

/// <summary>
/// The whole card next to whatever minion the mouse is on (comps, Scam...), and after a moment the golden
/// version beside it. Not clickable, so it never gets in the way.
/// </summary>
public static class CardPreview
{
	/// <summary>How long to stay on a minion before its golden version shows too.</summary>
	public static readonly TimeSpan GoldenDelay = TimeSpan.FromMilliseconds(700);

	private static Border popup;

	private static Image normal;

	private static Image golden;

	private static DispatcherTimer timer;

	/// <summary>Closes the preview when the row it belongs to is gone (panels redraw their rows) or the mouse left it.</summary>
	private static DispatcherTimer watch;

	private static string hoveredId;

	private static FrameworkElement hoveredOver;

	/// <summary>Width of one card in the preview (200; the Discoveries menu asks for bigger).</summary>
	private static double size = 200.0;

	/// <summary>Shows the card while the mouse is on the element.</summary>
	public static void Attach(FrameworkElement element, string cardId, double width = 200.0)
	{
		if (element == null || string.IsNullOrEmpty(cardId))
		{
			return;
		}
		element.MouseEnter += delegate { Show(cardId, element, width); };
		element.MouseLeave += delegate
		{
			if (hoveredOver == element)
			{
				Hide();
			}
		};
	}

	/// <summary>The golden version's id ("..._G"), if the card has one.</summary>
	public static string GoldenId(string cardId)
	{
		if (string.IsNullOrEmpty(cardId) || cardId.EndsWith("_G"))
		{
			return null;
		}
		// The card data names each minion's golden version; older minions' golden cards have other ids
		// (Brann's is TB_BaconUps_045), so "_G" alone is only the fallback.
		var card = RolcsysBGHelper.Game.CardDb.ById(cardId);
		if (card != null && card.GoldenDbfId > 0)
		{
			var gold = RolcsysBGHelper.Game.CardDb.ByDbf(card.GoldenDbfId);
			if (gold != null && gold.Id != cardId)
			{
				return gold.Id;
			}
		}
		string g = cardId + "_G";
		return RolcsysBGHelper.Game.CardDb.ById(g) != null ? g : null;
	}

	public static void Show(string cardId, FrameworkElement over, double width = 200.0)
	{
		var picture = ArtCache.Card(cardId);
		if (picture == null || over == null || PresentationSource.FromVisual(over) == null)
		{
			return;
		}
		if (popup == null)
		{
			normal = new Image { Width = 200.0 };
			golden = new Image { Width = 200.0, Margin = new Thickness(4.0, 0, 0, 0), Visibility = Visibility.Collapsed };
			var row = new StackPanel { Orientation = Orientation.Horizontal };
			row.Children.Add(normal);
			row.Children.Add(golden);
			popup = new Border { Child = row, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
			Core.OverlayCanvas.Children.Add(popup);
			Panel.SetZIndex(popup, 1400);
			watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
			watch.Tick += delegate
			{
				if (hoveredOver == null || !hoveredOver.IsVisible || !hoveredOver.IsMouseOver || PresentationSource.FromVisual(hoveredOver) == null)
				{
					Hide();
				}
			};
			timer = new DispatcherTimer { Interval = GoldenDelay };
			timer.Tick += delegate
			{
				timer.Stop();
				ShowGolden();
			};
		}
		hoveredId = cardId;
		hoveredOver = over;
		size = width;
		normal.Width = golden.Width = width;
		normal.Source = picture;
		golden.Visibility = Visibility.Collapsed;
		Place();
		popup.Visibility = Visibility.Visible;
		timer.Stop();
		timer.Start();
		watch.Start();
	}

	public static void Hide()
	{
		hoveredId = null;
		hoveredOver = null;
		timer?.Stop();
		watch?.Stop();
		if (popup != null)
		{
			popup.Visibility = Visibility.Collapsed;
		}
	}

	private static void ShowGolden()
	{
		string g = GoldenId(hoveredId);
		var picture = g != null ? ArtCache.GoldenCard(g) : null;
		if (picture == null || popup.Visibility != Visibility.Visible)
		{
			return;
		}
		golden.Source = picture;
		golden.Visibility = Visibility.Visible;
		Place();
	}

	/// <summary>Beside the hovered row, on the side of the screen with more room.</summary>
	private static void Place()
	{
		try
		{
			var window = Core.OverlayWindow;
			Rect r = hoveredOver.TransformToAncestor(Core.OverlayCanvas).TransformBounds(new Rect(0, 0, hoveredOver.ActualWidth, hoveredOver.ActualHeight));
			double w = golden.Visibility == Visibility.Visible ? size * 2.0 + 4.0 : size;
			double h = size * 1.45;
			bool left = r.Left + r.Width / 2.0 > window.ViewWidth / 2.0;
			double x = left ? r.Left - w - 8.0 : r.Right + 8.0;
			double y = Math.Max(0.0, Math.Min(window.ViewHeight - h, r.Top + r.Height / 2.0 - h / 2.0));
			Canvas.SetLeft(popup, Math.Max(0.0, x));
			Canvas.SetTop(popup, y);
		}
		catch
		{
		}
	}
}
