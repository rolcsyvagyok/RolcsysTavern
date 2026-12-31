using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Hearthstone_Deck_Tracker.API;

namespace BGCompanion;

/// <summary>When a panel is wanted: in the menu, in the shop (recruit phase), in combat.</summary>
[Flags]
public enum OverlayScene
{
	Menu = 1,
	Shop = 2,
	Combat = 4,
	Game = Shop | Combat,
	All = Menu | Shop | Combat
}

/// <summary>
/// Shared layout for the overlay panels, run every tick after the modules:
/// <list type="bullet">
/// <item>only what fits the moment (menu / shop / combat) is shown, fading in and out;</item>
/// <item>the left-hand panels sit in one tidy column;</item>
/// <item>one overall size for every panel;</item>
/// <item>the panel look (opacity, solid or glass) follows the settings live.</item>
/// </list>
/// Everything shows while overlays are being moved.
/// </summary>
public static class OverlayLayout
{
	private class Entry
	{
		public WeakReference<FrameworkElement> Element;

		public OverlayScene Show;

		public int Column;

		public bool Shown = true;

		public double AppliedScale = 1.0;
	}

	private static readonly List<Entry> entries = new List<Entry>();

	private class Blocker
	{
		public WeakReference<FrameworkElement> Owner;

		public Func<Rect> Area;

		/// <summary>Which panels step aside for it (null: every other panel).</summary>
		public Func<FrameworkElement, bool> Affects;
	}

	private static readonly List<Blocker> blockers = new List<Blocker>();

	/// <summary>
	/// A panel that opens over the others (the minion list): while it is open, panels it would cover fade out,
	/// and come back when it closes.
	/// </summary>
	public static void SetBlocker(FrameworkElement owner, Func<Rect> area, Func<FrameworkElement, bool> affects = null)
	{
		blockers.RemoveAll(b => !b.Owner.TryGetTarget(out var o) || o == owner);
		blockers.Add(new Blocker { Owner = new WeakReference<FrameworkElement>(owner), Area = area, Affects = affects });
	}

	/// <summary>Where a panel is on the overlay right now (empty when it is hidden).</summary>
	public static Rect BoundsOf(FrameworkElement el)
	{
		try
		{
			if (el == null || !el.IsVisible || el.ActualWidth <= 0 || el.Opacity < 0.05 || PresentationSource.FromVisual(el) == null)
			{
				return Rect.Empty;
			}
			return el.TransformToAncestor(Core.OverlayCanvas).TransformBounds(new Rect(0, 0, el.ActualWidth, el.ActualHeight));
		}
		catch
		{
			return Rect.Empty;
		}
	}

	/// <summary>The left position, moved in if the panel would stick out of the screen's right edge.</summary>
	public static double KeepIn(FrameworkElement el, double left)
	{
		// DesiredSize includes the panel's own scale; the overall size comes on top.
		double width = el.DesiredSize.Width * Math.Max(0.6, Math.Min(1.6, Settings.Instance.overlayScale));
		return Math.Max(0.0, Math.Min(left, Core.OverlayWindow.ViewWidth - width));
	}

	/// <summary>The game's friends list is open: what is on the left steps aside (not while moving overlays).</summary>
	public static bool FriendsListOpen => !Settings.Instance.editOverlays && RolcsysBGHelper.Game.Memory.FriendsListOpen();

	private static string appliedStyle;

	/// <param name="column">Place in the left column (0 = top), or -1 when the panel keeps its own position.</param>
	public static void Register(FrameworkElement element, OverlayScene show, int column = -1)
	{
		if (element == null)
		{
			return;
		}
		entries.RemoveAll(e => !e.Element.TryGetTarget(out var el) || el == element);
		entries.Add(new Entry { Element = new WeakReference<FrameworkElement>(element), Show = show, Column = column });
	}

	public static OverlayScene CurrentScene
	{
		get
		{
			var game = Core.Game;
			if (game == null || game.IsInMenu || !game.IsBattlegroundsMatch)
			{
				return OverlayScene.Menu;
			}
			return Tier7Data.InCombat() ? OverlayScene.Combat : OverlayScene.Shop;
		}
	}

	public static void Tick()
	{
		var s = Settings.Instance;
		ApplyStyle();
		bool editing = s.editOverlays;
		bool smart = s.smartOverlays && !editing;
		var scene = CurrentScene;
		double scale = Math.Max(0.6, Math.Min(1.6, s.overlayScale));
		var column = new List<(Entry Entry, FrameworkElement Element)>();
		// Open panels that others step aside for (only those that are themselves shown).
		var blocks = new List<(FrameworkElement Owner, Rect Area, Func<FrameworkElement, bool> Affects)>();
		if (!editing)
		{
			foreach (var b in blockers.ToList())
			{
				if (!b.Owner.TryGetTarget(out var o))
				{
					blockers.Remove(b);
					continue;
				}
				var ownerEntry = entries.FirstOrDefault(e => e.Element.TryGetTarget(out var oe) && oe == o);
				if (ownerEntry != null && !ownerEntry.Shown)
				{
					continue;
				}
				Rect area;
				try
				{
					area = b.Area();
				}
				catch
				{
					area = Rect.Empty;
				}
				if (!area.IsEmpty)
				{
					blocks.Add((o, area, b.Affects));
				}
			}
		}
		if (FriendsListOpen)
		{
			// (The list fills the left edge, top to bottom; its width follows the screen's height. 0.45 is an estimate.)
			blocks.Add((null, new Rect(0.0, 0.0, Core.OverlayWindow.ViewHeight * 0.45, Core.OverlayWindow.ViewHeight), null));
		}
		foreach (var entry in entries.ToList())
		{
			if (!entry.Element.TryGetTarget(out var el))
			{
				entries.Remove(entry);
				continue;
			}
			// Show or hide, with a short fade.
			bool wanted = !smart || (entry.Show & scene) != 0;
			if (wanted && blocks.Any(b => b.Owner != el && (b.Affects == null || b.Affects(el)) && Covered(el, b.Area)))
			{
				wanted = false;
			}
			if (wanted != entry.Shown)
			{
				entry.Shown = wanted;
				Fade(el, wanted);
			}
			// One overall size on top of each panel's own size (render-only, so the panels' own layout is untouched).
			if (Math.Abs(entry.AppliedScale - scale) > 0.001 || !(el.RenderTransform is ScaleTransform))
			{
				entry.AppliedScale = scale;
				el.RenderTransform = Math.Abs(scale - 1.0) < 0.001 ? Transform.Identity : new ScaleTransform(scale, scale);
				el.RenderTransformOrigin = new Point(0.0, 0.0);
			}
			if (entry.Column >= 0 && wanted && el.IsVisible && el.ActualHeight > 0)
			{
				column.Add((entry, el));
			}
		}
		// The column: panels one under the other, evenly spaced. Dragging any of them (while moving overlays)
		// moves the whole column, so it can sit anywhere on the screen.
		if (s.dockColumn && column.Count > 0)
		{
			var window = Core.OverlayWindow;
			var ordered = column.OrderBy(c => c.Entry.Column).ToList();
			if (editing)
			{
				double offset = 0.0;
				foreach (var (_, el) in ordered)
				{
					if (el.IsMouseCaptureWithin)
					{
						double l = Canvas.GetLeft(el), t = Canvas.GetTop(el);
						if (!double.IsNaN(l) && !double.IsNaN(t))
						{
							s.columnX = Math.Max(0.0, Math.Min(0.95, l / window.ViewWidth));
							s.columnY = Math.Max(0.0, Math.Min(0.95, (t - offset) / window.ViewHeight));
						}
						break;
					}
					offset += Math.Round(el.DesiredSize.Height * scale) + 8.0;
				}
			}
			double left = Math.Round(s.columnX * window.ViewWidth);
			double top = Math.Round(s.columnY * window.ViewHeight);
			foreach (var (_, el) in ordered)
			{
				Canvas.SetLeft(el, left);
				Canvas.SetTop(el, top);
				// DesiredSize includes the panel's own scale; the overall size comes on top.
				top += Math.Round(el.DesiredSize.Height * scale) + 8.0;
			}
		}
	}

	private static bool Covered(FrameworkElement el, Rect block)
	{
		try
		{
			// (The Team MMR panel spans from the corner of the screen to its card: only the card counts.)
			if (el is LeaderBoardPanel lb && lb.Card != null)
			{
				el = lb.Card;
			}
			if (el.ActualWidth <= 0 || PresentationSource.FromVisual(el) == null)
			{
				return false;
			}
			var r = el.TransformToAncestor(Core.OverlayCanvas).TransformBounds(new Rect(0, 0, el.ActualWidth, el.ActualHeight));
			return r.IntersectsWith(block);
		}
		catch
		{
			return false;
		}
	}

	/// <summary>Panels whose clicks were switched off while faded out (switched back on when they return).</summary>
	private static readonly HashSet<FrameworkElement> hitOff = new HashSet<FrameworkElement>();

	private static void Fade(FrameworkElement el, bool show)
	{
		var anim = new DoubleAnimation(show ? 1.0 : 0.0, TimeSpan.FromMilliseconds(220))
		{
			EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
		};
		// A faded-out panel must not catch clicks: it can lie (invisible) over another panel, e.g. the Scam list
		// over the comps, and took their clicks. (The overlay window also skips faded elements.)
		if (!show && el.IsHitTestVisible)
		{
			el.IsHitTestVisible = false;
			hitOff.Add(el);
		}
		else if (show && hitOff.Remove(el))
		{
			el.IsHitTestVisible = true;
		}
		el.BeginAnimation(UIElement.OpacityProperty, anim);
	}

	/// <summary>Whether the element (or a parent) has been faded out.</summary>
	public static bool IsFaded(DependencyObject d)
	{
		while (d != null)
		{
			if (d is UIElement u && u.Opacity < 0.05)
			{
				return true;
			}
			d = VisualTreeHelper.GetParent(d);
		}
		return false;
	}

	/// <summary>Applies the panel look (opacity, solid or glass) to the shared brushes, which updates every panel.</summary>
	private static void ApplyStyle()
	{
		var s = Settings.Instance;
		double opacity = Math.Max(0.4, Math.Min(1.0, s.panelOpacity));
		string key = s.panelStyle + "|" + opacity.ToString("0.00") + "|" + s.panelTheme;
		if (key == appliedStyle)
		{
			return;
		}
		appliedStyle = key;
		Theme.ApplyLook(s.panelStyle == "glass", opacity, s.panelTheme);
	}
}
