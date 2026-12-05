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
					var tag = MakeTag(OverlayName + ": drag to line up with Bob's minions, scroll to resize");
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
		// The "Tracking" switch off: no stars at all.
		if (!s.trackMinions || game == null || !game.IsBattlegroundsMatch || game.IsInMenu || Tier7Data.InCombat())
		{
			OnHide();
			return;
		}
		var pinned = ManualComps.Pinned();
		bool comp = pinned != null && (pinned.Core.Count > 0 || pinned.Addon.Count > 0 || pinned.Mine.Count > 0);
		// "Track" (Scam panel or "Track scam" in the menu): scam minions are tagged too, also with no comp pinned or the Scam panel hidden.
		bool scam = s.trackScam;
		if (!comp && !scam)
		{
			OnHide();
			return;
		}
		List<BoardMinion> shop = Tier7Data.ReadOpponentBoard();
		var marks = new List<(int Slot, TagKind Kind, string Name)>();
		for (int i = 0; i < shop.Count; i++)
		{
			int dbf = shop[i].Dbf;
			// A golden copy in the shop counts as its minion (the lists hold the normal cards).
			if (shop[i].Golden && RolcsysBGHelper.Game.CardDb.ById(shop[i].NormalId) is { } normal && normal.DbfId > 0)
			{
				dbf = normal.DbfId;
			}
			if (dbf == 0)
			{
				continue;
			}
			// One tag per minion: the comp's own kinds first, then scam.
			if (comp && pinned.Core.Contains(dbf))
			{
				marks.Add((i, TagKind.Key, shop[i].Name));
			}
			else if (comp && pinned.Addon.Contains(dbf))
			{
				marks.Add((i, TagKind.Addon, shop[i].Name));
			}
			else if (comp && pinned.Mine.Contains(dbf))
			{
				marks.Add((i, TagKind.Mine, shop[i].Name));
			}
			else if (scam && RolcsysBGHelper.Game.CardDb.ById(shop[i].NormalId ?? shop[i].CardId) is { } card && ScamModule.IsScam(card))
			{
				marks.Add((i, TagKind.Scam, shop[i].Name));
			}
		}
		// Each new shop goes in the log with what was tracked in it, so a missing star can be told apart from a shop
		// with nothing tracked (a Timewarp turn's shop is all Timewarped minions, none of them on a comp list).
		string shopKey = string.Join(", ", shop.Select(m => m.Name));
		if (shopKey != loggedShop)
		{
			loggedShop = shopKey;
			Log.Debug($"shop pins: Bob has {(shop.Count == 0 ? "no minions" : shopKey)}; tracked: {marks.Count}"
				+ (comp ? $" (pinned {pinned.Name}: {pinned.Core.Count} core, {pinned.Addon.Count} add-ons, {pinned.Mine.Count} mine)" : "") + (scam ? ", scam on" : ""));
		}
		if (marks.Count == 0)
		{
			OnHide();
			return;
		}
		// The game centres the whole row: Bob's minions and, to their right, the tavern spells on offer. Counting
		// only the minions put every tag half a slot to the right whenever a spell was in the shop.
		int cards = shop.Count + ShopSpellCount();
		string shown = "shop|" + view + "|" + cards + "|" + string.Join(",", marks.Select(m => m.Slot + ":" + m.Kind));
		if (shown != shownKey)
		{
			Log.Debug("shop: " + string.Join(", ", marks.Select(m => m.Name + " (" + Label(m.Kind) + ")")) + (comp ? " for " + pinned.Name : ""));
			shownKey = shown;
			layer.Children.Clear();
			foreach (var m in marks)
			{
				var tag = MakeTag(null);
				Place(tag, m.Slot, cards);
				layer.Children.Add(tag);
			}
		}
		layer.Visibility = Visibility.Visible;
	}

	private static string loggedShop;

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

	/// <summary>What a shop tag marks: the pinned comp's key minions, add-ons, "my minions", or a tracked scam minion.</summary>
	public enum TagKind
	{
		Key,
		Addon,
		Mine,
		Scam
	}
	public static string Label(TagKind kind) => kind == TagKind.Key ? "Key" : kind == TagKind.Addon ? "Add-on" : kind == TagKind.Mine ? "Mine" : "Scam";

	/// <summary>
	/// The one colour of every shop tag (fixed gold, not the theme accent: it sits on the game board). The Scam
	/// panel's Track button uses it too.
	/// </summary>
	public static readonly Color TagColor = Color.FromRgb(242, 193, 78);

	private static readonly Brush Ink = Theme.Frozen(Color.FromRgb(24, 18, 8));

	/// <summary>
	/// The shop tag: the same small gold star badge with a point down to the minion, whatever the kind (the owner
	/// asked for one marker: "a pin is enough"; the kinds were separate labels and colours in 2.6.30's draft).
	/// The kind only shows in the log.
	/// </summary>
	private static Border MakeTag(string tip)
	{
		double scale = Math.Max(0.6, Math.Min(2.0, Settings.Instance.shopTagScale));
		var gold = Theme.Frozen(TagColor);
		// The star is drawn (not a font glyph, which sat off-centre): five points around the badge's exact centre,
		// nudged down a little so it looks centred (a star's mass sits low).
		const double size = 34.0;
		var star = Star(size, 10.5, Ink);
		var badge = new Border
		{
			Width = size,
			Height = size,
			CornerRadius = new CornerRadius(size / 2.0),
			Background = gold,
			BorderBrush = Ink,
			BorderThickness = new Thickness(2.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			// The star is laid out over the whole badge (border included), so its centre is the badge's.
			Child = new Canvas { Width = size, Height = size, Margin = new Thickness(-2.0), Children = { star } }
		};
		// The pin's leg: a long gold point from the badge down to the minion, its sides edged dark like the badge.
		// It overlaps the badge's rim a little so the two read as one pin.
		const double legWidth = 16.0, legLength = 22.0;
		var leg = new Canvas { Width = legWidth, Height = legLength, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0.0, -3.0, 0.0, 0.0) };
		leg.Children.Add(new Polygon
		{
			Points = new PointCollection { new Point(0.0, 0.0), new Point(legWidth, 0.0), new Point(legWidth / 2.0, legLength) },
			Fill = gold
		});
		leg.Children.Add(new Polyline
		{
			Points = new PointCollection { new Point(1.2, 2.5), new Point(legWidth / 2.0, legLength - 0.5), new Point(legWidth - 1.2, 2.5) },
			Stroke = Ink,
			StrokeThickness = 1.5,
			StrokeLineJoin = PenLineJoin.Round
		});
		var stack = new StackPanel();
		stack.Children.Add(badge);
		stack.Children.Add(leg);
		return new Border
		{
			Child = stack,
			LayoutTransform = new ScaleTransform(scale, scale),
			ToolTip = tip,
			Effect = new DropShadowEffect
			{
				Color = TagColor,
				BlurRadius = 12.0,
				ShadowDepth = 0.0,
				Opacity = 0.8
			}
		};
	}

	/// <summary>A five-pointed star centred in a <paramref name="size"/> square (a hair low, so it looks centred). Also the Track switch's icon.</summary>
	internal static Polygon Star(double size, double outer, Brush fill)
	{
		double inner = outer * 0.41;
		var points = new PointCollection();
		for (int i = 0; i < 10; i++)
		{
			double r = i % 2 == 0 ? outer : inner;
			double a = -Math.PI / 2.0 + i * Math.PI / 5.0;
			points.Add(new Point(size / 2.0 + r * Math.Cos(a), size / 2.0 + outer * 0.1 + r * Math.Sin(a)));
		}
		return new Polygon { Points = points, Fill = fill, Width = size, Height = size };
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
