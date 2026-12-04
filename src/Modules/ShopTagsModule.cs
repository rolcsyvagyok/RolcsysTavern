using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

/// <summary>
/// Tags the minions of the pinned comp (the one we go for) when they show up in Bob's shop: a small gold tag
/// above the minion, "Key" for its key minions and "Add-on" for the others.
/// Bob's minions are the AI side's minions in play during the recruit phase; they sit in one row across the
/// middle of the board, so each one's place follows from its slot and how many there are.
/// In Move &amp; resize mode seven sample tags show: drag one to line them up with the shop (up/down = height,
/// sideways = spacing), scroll to resize.
/// </summary>
public class ShopTagsModule : Module
{
	public const string OverlayName = "Shop tags";

	private Canvas layer;

	private string shownKey;

	private bool dragging;

	private int dragSlot;

	private Point dragStart;

	private const int PreviewCount = 7;

	public override string Name => OverlayName;

	public override ModuleLog Log => BGCompanion.Log.Tier7;

	public override bool EnabledInSettings => Settings.Instance.showShopTags;

	protected override void OnStart()
	{
		layer = new Canvas
		{
			Background = null,
			IsHitTestVisible = false,
			Visibility = Visibility.Collapsed
		};
		Core.OverlayCanvas.Children.Add(layer);
		Panel.SetZIndex(layer, 900);
	}

	protected override void OnStop()
	{
		if (layer != null)
		{
			Core.OverlayCanvas.Children.Remove(layer);
		}
		layer = null;
		shownKey = null;
	}

	protected override void OnHide()
	{
		if (layer != null)
		{
			layer.Children.Clear();
			layer.Visibility = Visibility.Collapsed;
		}
		shownKey = null;
	}

	protected override void OnUpdate()
	{
		var s = Settings.Instance;
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		string view = $"{width:0}x{height:0}|{s.shopTagY:0.0000}|{s.shopTagStep:0.0000}|{s.shopTagScale:0.00}";
		// Move & resize: sample tags over the seven shop slots, to line them up.
		if (s.editOverlays && EditMode.InBattlegrounds())
		{
			if (dragging)
			{
				return;
			}
			string key = "preview|" + view;
			if (key != shownKey)
			{
				shownKey = key;
				layer.Children.Clear();
				for (int i = 0; i < PreviewCount; i++)
				{
					var tag = MakeTag(i == 3 ? "Key" : "Add-on", i == 3, OverlayName + ": drag to line up with Bob's minions, scroll to resize");
					int slot = i;
					tag.Cursor = Cursors.SizeAll;
					tag.Background = Brushes.Transparent;
					OverlayExtensions.SetIsOverlayHitTestVisible(tag, true);
					tag.MouseLeftButtonDown += (o, e) => StartDrag(tag, slot, e);
					tag.MouseMove += (o, e) => Drag(tag, e);
					tag.MouseLeftButtonUp += (o, e) => EndDrag(tag, e);
					tag.PreviewMouseWheel += OnWheel;
					Place(tag, slot, PreviewCount);
					layer.Children.Add(tag);
				}
			}
			layer.IsHitTestVisible = true;
			layer.Visibility = Visibility.Visible;
			return;
		}
		layer.IsHitTestVisible = false;
		var game = Core.Game;
		if (game == null || !game.IsBattlegroundsMatch || game.IsInMenu || Tier7Data.InCombat())
		{
			OnHide();
			return;
		}
		var pinned = ManualComps.Pinned();
		if (pinned == null || (pinned.Core.Count == 0 && pinned.Addon.Count == 0 && pinned.Mine.Count == 0))
		{
			OnHide();
			return;
		}
		List<BoardMinion> shop = Tier7Data.ReadOpponentBoard();
		var marks = new List<(int Slot, bool Key, string Name, string Label)>();
		for (int i = 0; i < shop.Count; i++)
		{
			int dbf = shop[i].Dbf;
			if (dbf != 0 && pinned.Core.Contains(dbf))
			{
				marks.Add((i, true, shop[i].Name, "Key"));
			}
			else if (dbf != 0 && pinned.Addon.Contains(dbf))
			{
				marks.Add((i, false, shop[i].Name, "Add-on"));
			}
			else if (dbf != 0 && pinned.Mine.Contains(dbf))
			{
				// Added by hand ("my minions"): its own label, in the add-on look.
				marks.Add((i, false, shop[i].Name, "Mine"));
			}
		}
		if (marks.Count == 0)
		{
			OnHide();
			return;
		}
		// The game centres the whole row: Bob's minions and, to their right, the tavern spells on offer. Counting
		// only the minions put every tag half a slot to the right whenever a spell was in the shop.
		int cards = shop.Count + ShopSpellCount();
		string shown = "shop|" + view + "|" + cards + "|" + string.Join(",", marks.Select(m => m.Slot + m.Label));
		if (shown != shownKey)
		{
			Log.Debug("shop: " + string.Join(", ", marks.Select(m => m.Name + " (" + m.Label + ")")) + " for " + pinned.Name);
			shownKey = shown;
			layer.Children.Clear();
			foreach (var m in marks)
			{
				var tag = MakeTag(m.Label, m.Key, null);
				Place(tag, m.Slot, cards);
				layer.Children.Add(tag);
			}
		}
		layer.Visibility = Visibility.Visible;
	}

	private static int lastSpells;

	/// <summary>Tavern spells in Bob's shop now (his cards in play that are Battlegrounds spells).</summary>
	private static int ShopSpellCount()
	{
		try
		{
			var game = Core.Game;
			int bob = game?.Opponent?.Id ?? 0;
			if (bob == 0)
			{
				return 0;
			}
			return lastSpells = game.Entities.Values.ToList().Count(e =>
				e.GetTag(HearthDb.Enums.GameTag.CONTROLLER) == bob
				&& e.GetTag(HearthDb.Enums.GameTag.ZONE) == (int)HearthDb.Enums.Zone.PLAY
				&& (e.GetTag(HearthDb.Enums.GameTag.CARDTYPE) == (int)HearthDb.Enums.CardType.BATTLEGROUND_SPELL
					|| e.GetTag(HearthDb.Enums.GameTag.CARDTYPE) == (int)HearthDb.Enums.CardType.SPELL));
		}
		catch (InvalidOperationException)
		{
			// (The entity list changed while it was read: keep the last count.)
			return lastSpells;
		}
	}

	/// <summary>Puts a tag above shop slot <paramref name="slot"/> of <paramref name="count"/>: centred on it, its point at the minion's top.</summary>
	private static void Place(FrameworkElement tag, int slot, int count)
	{
		var s = Settings.Instance;
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		tag.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		Size size = tag.DesiredSize;
		double x = width / 2.0 + (slot - (count - 1) / 2.0) * s.shopTagStep * height;
		double y = s.shopTagY * height;
		Canvas.SetLeft(tag, Math.Round(x - size.Width / 2.0));
		Canvas.SetTop(tag, Math.Round(y - size.Height));
	}

	private static readonly Brush Ink = Theme.Frozen(Color.FromRgb(28, 20, 6));

	private static readonly Brush AddonFill = Theme.Frozen(Color.FromArgb(235, 30, 26, 20));

	/// <summary>A small tag with a point at the bottom: gold for key minions, dark with a gold rim for add-ons.</summary>
	private static Border MakeTag(string text, bool key, string tip)
	{
		double scale = Math.Max(0.6, Math.Min(2.0, Settings.Instance.shopTagScale));
		var label = new StackPanel { Orientation = Orientation.Horizontal };
		label.Children.Add(new TextBlock
		{
			Text = "",
			FontFamily = Theme.GlyphFont,
			FontSize = 11.0,
			Foreground = key ? Ink : Theme.Gold,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 1.0, 4.0, 0.0)
		});
		label.Children.Add(new TextBlock
		{
			Text = text,
			FontFamily = Theme.Ui,
			FontWeight = FontWeights.Bold,
			FontSize = 12.0,
			Foreground = key ? Ink : Theme.Gold,
			VerticalAlignment = VerticalAlignment.Center
		});
		var body = new Border
		{
			Child = label,
			Background = key ? Theme.Gold : AddonFill,
			BorderBrush = Theme.Gold,
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(7.0, 2.0, 8.0, 3.0)
		};
		var point = new Polygon
		{
			Points = new PointCollection { new Point(0.0, 0.0), new Point(14.0, 0.0), new Point(7.0, 8.0) },
			Fill = Theme.Gold,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, -1.0, 0.0, 0.0)
		};
		var stack = new StackPanel();
		stack.Children.Add(body);
		stack.Children.Add(point);
		return new Border
		{
			Child = stack,
			LayoutTransform = new ScaleTransform(scale, scale),
			ToolTip = tip,
			Effect = new DropShadowEffect
			{
				Color = Theme.GoldColor,
				BlurRadius = 12.0,
				ShadowDepth = 0.0,
				Opacity = 0.85
			}
		};
	}

	private void StartDrag(FrameworkElement tag, int slot, MouseButtonEventArgs e)
	{
		dragging = true;
		dragSlot = slot;
		dragStart = e.GetPosition(Core.OverlayCanvas);
		tag.CaptureMouse();
		e.Handled = true;
	}

	/// <summary>Up/down sets the height; sideways sets the spacing (the dragged tag follows the mouse).</summary>
	private void Drag(FrameworkElement tag, MouseEventArgs e)
	{
		if (!dragging)
		{
			return;
		}
		if (e.LeftButton != MouseButtonState.Pressed)
		{
			EndDrag(tag, null);
			return;
		}
		var s = Settings.Instance;
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		Point p = e.GetPosition(Core.OverlayCanvas);
		// The tag's point follows the mouse (it was grabbed somewhere on the tag: keep that offset).
		double tipY = s.shopTagY * height + (p.Y - dragStart.Y);
		dragStart.Y = p.Y;
		s.shopTagY = Math.Max(0.05, Math.Min(0.9, tipY / height));
		double fromCentre = dragSlot - (PreviewCount - 1) / 2.0;
		if (Math.Abs(fromCentre) > 0.1)
		{
			double x = width / 2.0 + fromCentre * s.shopTagStep * height + (p.X - dragStart.X);
			dragStart.X = p.X;
			s.shopTagStep = Math.Max(0.05, Math.Min(0.25, (x - width / 2.0) / fromCentre / height));
		}
		foreach (var child in layer.Children.OfType<FrameworkElement>().Select((el, i) => (el, i)))
		{
			Place(child.el, child.i, PreviewCount);
		}
	}

	private void EndDrag(FrameworkElement tag, MouseButtonEventArgs e)
	{
		if (!dragging)
		{
			return;
		}
		dragging = false;
		tag.ReleaseMouseCapture();
		Settings.Save();
		shownKey = null;
		Log.Debug($"shop tags moved: height {Settings.Instance.shopTagY:0.000}, spacing {Settings.Instance.shopTagStep:0.000}");
		if (e != null)
		{
			e.Handled = true;
		}
	}

	private void OnWheel(object sender, MouseWheelEventArgs e)
	{
		var s = Settings.Instance;
		s.shopTagScale = Math.Max(0.6, Math.Min(2.0, s.shopTagScale + (e.Delta > 0 ? 0.1 : -0.1)));
		Settings.Save();
		shownKey = null;
		e.Handled = true;
	}
}
