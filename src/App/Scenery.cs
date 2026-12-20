using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RolcsysBGHelper.App
{
	/// <summary>
	/// The settings window's pictures, drawn in code, one place per theme: what is behind the page, the banner on Home
	/// and the strip beside the menu. A new theme needs a colour set in Theme.cs and a scene here.
	/// </summary>
	internal static partial class Scenery
	{
		private class Scene
		{
			public Action<DrawingContext> Backdrop, Banner, Seam, Ornament;

			/// <summary>The theme's darkest colour, laid over the picture where text goes.</summary>
			public Color Dark;

			/// <summary>The selected menu item.</summary>
			public Brush NavOn;
		}

		private static readonly Color Ink = Rgb(0x070A15);
		private static readonly Color Rose = Rgb(0xFF5C8A);
		private static readonly Color Amber = Rgb(0xFFB35C);
		private static readonly Color Water = Rgb(0x1B5468);

		private static readonly Dictionary<string, Scene> scenes = new Dictionary<string, Scene>
		{
			["classic"] = new Scene { Backdrop = TavernBackdrop, Banner = TavernBanner, Seam = TavernSeam, Ornament = TavernOrnament, Dark = Rgb(0x0C0805), NavOn = Fade(Rgb(0x6B3F0E), Rgb(0xB0711A), 0) },
			["grotto"] = new Scene { Backdrop = ReefBackdrop, Banner = ReefBanner, Seam = ReefSeam, Ornament = ReefOrnament, Dark = Rgb(0x050F14), NavOn = Fade(Rgb(0x0B504D), Rgb(0x1A8577), 0) },
			["midnight"] = new Scene { Backdrop = PeaksBackdrop, Banner = PeaksBanner, Seam = PeaksSeam, Ornament = PeaksOrnament, Dark = Rgb(0x121317), NavOn = Fade(Rgb(0x3A3C44), Rgb(0x666A76), 0) },
			["crystal"] = new Scene { Backdrop = CrystalBackdrop, Banner = CrystalBanner, Seam = CrystalSeam, Ornament = CrystalOrnament, Dark = Ink, NavOn = Fade(Rgb(0x8E1F4C), Rgb(0xD63E74), 0) }
		};

		private static readonly Dictionary<string, Drawing> drawn = new Dictionary<string, Drawing>();

		private static readonly Rect ornamentSize = new Rect(0, 0, 60, 18);

		// One brush for every overlay panel, not frozen: a new theme puts another drawing in it and all panels follow.
		private static readonly DrawingBrush ornament = new DrawingBrush { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = ornamentSize };

		static Scenery()
		{
			void Change() => ornament.Drawing = Draw("ornament", ornamentSize.Width, ornamentSize.Height, Now.Ornament);
			Change();
			BGCompanion.Theme.ThemeChanged += Change;
		}

		/// <summary>The small picture on the top edge of an overlay panel.</summary>
		public static FrameworkElement Ornament() => new Rectangle
		{
			Width = ornamentSize.Width,
			Height = ornamentSize.Height,
			Fill = ornament,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0, 1 - ornamentSize.Height, 14, 0),
			IsHitTestVisible = false
		};

		private static Scene Now => scenes.TryGetValue(BGCompanion.Theme.Current, out var scene) ? scene : scenes["classic"];

		public static Brush NavOn => Now.NavOn;

		/// <summary>The picture behind the pages.</summary>
		public static FrameworkElement Backdrop() => new Rectangle { Fill = Cover(Draw("backdrop", 1600, 1000, Now.Backdrop), AlignmentY.Bottom) };

		/// <summary>The picture for the banner on Home; dark on the left, where the text goes.</summary>
		public static Brush Banner()
		{
			var scene = Now;
			return Cover(Draw("banner", 900, 260, dc =>
			{
				scene.Banner(dc);
				dc.DrawRectangle(Fade(Alpha(235, scene.Dark), Alpha(0, scene.Dark), 0), null, new Rect(0, 0, 560, 260));
			}), AlignmentY.Center);
		}

		/// <summary>Darkens the picture behind the page (at most 820 wide), so the text on it reads; the rest stays bright.</summary>
		public static FrameworkElement Veil()
		{
			Color dark = Alpha(185, Now.Dark);
			return new Rectangle
			{
				Fill = new LinearGradientBrush(new GradientStopCollection { new GradientStop(dark, 0), new GradientStop(dark, 0.82), new GradientStop(Alpha(0, dark), 1) }, 0),
				Width = 1000,
				HorizontalAlignment = HorizontalAlignment.Left
			};
		}

		/// <summary>The strip between the menu and the page: one 40 x 520 piece, repeated downwards.</summary>
		public static FrameworkElement Seam()
		{
			var piece = new Rect(0, 0, 40, 520);
			var brush = new DrawingBrush(Draw("seam", 40, 520, Now.Seam)) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = piece, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = piece };
			brush.Freeze();
			return new Rectangle { Width = 40, Fill = brush };
		}

		private static Brush Cover(Drawing drawing, AlignmentY y)
		{
			var brush = new DrawingBrush(drawing) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Right, AlignmentY = y };
			brush.Freeze();
			return brush;
		}

		private static Drawing Draw(string what, double width, double height, Action<DrawingContext> draw)
		{
			string key = BGCompanion.Theme.Current + " " + what;
			if (drawn.TryGetValue(key, out var ready))
			{
				return ready;
			}
			var group = new DrawingGroup();
			using (var dc = group.Open())
			{
				dc.PushClip(new RectangleGeometry(new Rect(0, 0, width, height)));
				draw(dc);
				dc.Pop();
			}
			group.Freeze();
			return drawn[key] = group;
		}

		private static void SeamGlow(DrawingContext dc, Color color)
		{
			dc.DrawRectangle(new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(Alpha(0, color), 0), new GradientStop(Alpha(80, color), 0.5), new GradientStop(Alpha(0, color), 1)
			}, 0), null, new Rect(0, 0, 40, 520));
		}

		// ---------- Crystal: the tavern in a crystal cave ----------

		private static void CrystalBackdrop(DrawingContext dc)
		{
			const double shore = 780;
			dc.DrawRectangle(Fade(Rgb(0x0A0E1C), Rgb(0x1D2749), 90), null, new Rect(0, 0, 1600, shore));
			Glow(dc, 1180, 640, 620, 420, Rose, 95);
			Glow(dc, 420, 740, 560, 300, Water, 120);
			// Far rock: pillars and hanging stone.
			var far = Solid(Rgb(0x121831));
			foreach (var (x, w, h) in new[] { (90.0, 190.0, 420.0), (330, 130, 250), (560, 210, 360), (800, 120, 190), (960, 170, 300), (1400, 180, 340), (1560, 190, 460) })
			{
				Spike(dc, far, x, 0, w, h);
				Spike(dc, far, x + 12, shore, w * 1.2, -h * 0.55);
			}
			// The lake.
			dc.DrawRectangle(Fade(Rgb(0x1A4A5E), Rgb(0x0A1124), 90), null, new Rect(0, shore, 1600, 1000 - shore));
			Tavern(dc, 1180, shore, 1.35);
			Ripples(dc, 1600, shore, 1000, 34);
			Cluster(dc, 800, shore + 14, 0.75);
			Cluster(dc, 1530, shore + 60, 1.9);
			Cluster(dc, 1010, 1010, 1.35);
			Cluster(dc, 130, 1010, 1.8);
			Cluster(dc, 560, 1012, 1.0);
			// Near rock, hanging from the roof.
			var near = Solid(Ink);
			dc.DrawRectangle(near, null, new Rect(0, 0, 1600, 14));
			foreach (var (x, w, h) in new[] { (40.0, 150.0, 210.0), (190, 90, 110), (430, 110, 150), (690, 80, 90), (880, 120, 170), (1090, 70, 80), (1290, 130, 190), (1450, 90, 120), (1570, 140, 260) })
			{
				Spike(dc, near, x, 10, w, h);
			}
			Glints(dc, 1600, shore, 46, Amber, Rgb(0xFFC9D9));
		}

		private static void CrystalBanner(DrawingContext dc)
		{
			const double shore = 206;
			dc.DrawRectangle(Fade(Rgb(0x0B1020), Rgb(0x2A2450), 0), null, new Rect(0, 0, 900, 260));
			Glow(dc, 690, 150, 330, 190, Rose, 130);
			var far = Solid(Rgb(0x171A38));
			foreach (var (x, w, h) in new[] { (420.0, 70.0, 90.0), (520, 90, 130), (610, 50, 60), (800, 80, 110), (880, 90, 150) })
			{
				Spike(dc, far, x, 0, w, h);
			}
			dc.DrawRectangle(Fade(Rgb(0x1A4A5E), Rgb(0x0C1428), 90), null, new Rect(0, shore, 900, 260 - shore));
			Tavern(dc, 690, shore, 1.0);
			Ripples(dc, 900, shore, 260, 14);
			Cluster(dc, 530, shore + 14, 0.75);
			Cluster(dc, 850, shore + 34, 1.15);
			Glints(dc, 900, shore, 22, Amber, Rgb(0xFFC9D9));
		}

		private static void CrystalOrnament(DrawingContext dc)
		{
			foreach (var (x, height, angle) in new[] { (14.0, 9.0, -38.0), (48, 10, 36), (21, 13, -16), (41, 14, 15), (31, 17, 0) })
			{
				Crystal(dc, x, 18, height, 6.5, angle);
			}
		}

		private static void CrystalSeam(DrawingContext dc)
		{
			SeamGlow(dc, Rose);
			// Closed at the same x top and bottom, so the pieces join.
			var left = new[] { (18.0, 0.0), (16, 60), (19, 130), (14, 200), (18, 270), (16, 350), (19, 430), (18, 520) };
			var right = new[] { (22.0, 520.0), (24, 460), (21, 390), (25, 310), (22, 240), (26, 160), (21, 90), (22, 0) };
			var points = new Point[left.Length + right.Length];
			for (int i = 0; i < left.Length; i++)
			{
				points[i] = new Point(left[i].Item1, left[i].Item2);
				points[left.Length + i] = new Point(right[i].Item1, right[i].Item2);
			}
			dc.DrawGeometry(Solid(Rgb(0xE0447A)), new Pen(Solid(Alpha(200, Rgb(0xFFB9CE))), 1), Shape(points));
			foreach (var (y, size, angle) in new[] { (70.0, 24.0, 62.0), (84, 17, 118), (205, 20, -64), (322, 26, 58), (336, 18, -112), (452, 21, -60) })
			{
				Crystal(dc, 20, y, size, size * 0.34, angle);
			}
		}

		// ---------- the pieces ----------

		/// <summary>Bob's tavern: a timber house with lit windows and its light on the water.</summary>
		private static void Tavern(DrawingContext dc, double x, double ground, double scale)
		{
			dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, ground));
			Glow(dc, 0, -40, 150, 100, Amber, 110);
			var wall = Solid(Rgb(0x2A1B2C));
			var roof = Solid(Rgb(0x120D1E));
			var beam = new Pen(Solid(Rgb(0x160F20)), 4);
			var light = Fade(Rgb(0xFFE2A6), Rgb(0xF08C3C), 90);
			dc.DrawRectangle(roof, null, new Rect(40, -128, 13, 40));
			dc.DrawRectangle(wall, beam, new Rect(-62, -66, 124, 66));
			dc.DrawGeometry(roof, null, Shape(new Point(-80, -60), new Point(-50, -112), new Point(50, -112), new Point(80, -60)));
			dc.DrawGeometry(wall, beam, Shape(new Point(-26, -64), new Point(0, -104), new Point(26, -64)));
			dc.DrawEllipse(light, null, new Point(0, -78), 7, 7);
			foreach (double wx in new[] { -50.0, 24 })
			{
				dc.DrawRectangle(light, null, new Rect(wx, -50, 26, 24));
				dc.DrawLine(new Pen(beam.Brush, 2), new Point(wx + 13, -50), new Point(wx + 13, -26));
				dc.DrawLine(new Pen(beam.Brush, 2), new Point(wx, -38), new Point(wx + 26, -38));
			}
			dc.DrawRoundedRectangle(light, null, new Rect(-13, -44, 26, 44), 12, 12);
			dc.DrawRectangle(Solid(Rgb(0x0B0914)), null, new Rect(-100, -3, 200, 7));
			foreach (var (lx, w) in new[] { (-37.0, 22.0), (0, 24), (37, 22) })
			{
				dc.DrawRectangle(Fade(Alpha(150, Amber), Alpha(0, Amber), 90), null, new Rect(lx - w / 2, 5, w, 60));
			}
			dc.Pop();
		}

		private static void Cluster(DrawingContext dc, double x, double y, double scale)
		{
			dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));
			Glow(dc, 0, -40, 130, 95, Rose, 100);
			Crystal(dc, -34, 4, 82, 24, -34);
			Crystal(dc, 36, 4, 92, 26, 30);
			Crystal(dc, -14, 4, 124, 32, -10);
			Crystal(dc, 16, 6, 100, 28, 12);
			Crystal(dc, -48, 6, 44, 17, -52);
			Crystal(dc, 52, 6, 48, 18, 50);
			dc.DrawGeometry(Solid(Ink), null, Shape(new Point(-84, 14), new Point(-52, -6), new Point(-20, 0), new Point(12, -8), new Point(50, -2), new Point(86, 14)));
			dc.Pop();
		}

		/// <summary>One crystal standing on (x, y), leaning by <paramref name="angle"/> degrees: a lit and a dark side and a bright edge.</summary>
		private static void Crystal(DrawingContext dc, double x, double y, double height, double width, double angle)
		{
			dc.PushTransform(new TranslateTransform(x, y));
			dc.PushTransform(new RotateTransform(angle));
			double w = width / 2, shoulder = -height * 0.76, edge = w * 0.2;
			var tip = new Point(edge, -height);
			dc.DrawGeometry(Fade(Rgb(0xFFA3BE), Rgb(0xB02C62), 90), null, Shape(new Point(-w * 0.7, 0), new Point(-w, shoulder), tip, new Point(edge, shoulder * 0.94), new Point(edge, 0)));
			dc.DrawGeometry(Fade(Rgb(0xE0447A), Rgb(0x5A1843), 90), null, Shape(new Point(edge, 0), new Point(edge, shoulder * 0.94), tip, new Point(w, shoulder), new Point(w * 0.7, 0)));
			dc.DrawLine(new Pen(Solid(Alpha(190, Rgb(0xFFE3EC))), Math.Max(0.6, width * 0.04)), new Point(edge, shoulder * 0.3), tip);
			dc.Pop();
			dc.Pop();
		}

		/// <summary>Rock from a wide foot to a point: hanging (height above 0) or standing (below 0).</summary>
		private static void Spike(DrawingContext dc, Brush fill, double x, double y, double width, double height)
		{
			var g = new StreamGeometry();
			using (var c = g.Open())
			{
				c.BeginFigure(new Point(x - width / 2, y), true, true);
				c.QuadraticBezierTo(new Point(x - width * 0.12, y + height * 0.25), new Point(x, y + height), false, false);
				c.QuadraticBezierTo(new Point(x + width * 0.16, y + height * 0.3), new Point(x + width / 2, y), false, false);
			}
			dc.DrawGeometry(fill, null, g);
		}

		private static void Ripples(DrawingContext dc, double width, double top, double bottom, int count)
		{
			var random = new Random(11);
			for (int i = 0; i < count; i++)
			{
				double depth = (i + 1.0) / count, length = 40 + random.NextDouble() * 150 * depth;
				double x = random.NextDouble() * width, y = top + 4 + depth * (bottom - top - 8);
				dc.DrawLine(new Pen(Solid(Alpha(45, Rgb(0x9FE3EE))), 1.2), new Point(x, y), new Point(x + length, y));
			}
		}

		private static void Glints(DrawingContext dc, double width, double height, int count, Color some, Color most)
		{
			var random = new Random(7);
			for (int i = 0; i < count; i++)
			{
				double r = 0.8 + random.NextDouble() * 1.3;
				var color = Alpha((byte)random.Next(90, 210), i % 4 == 0 ? some : most);
				dc.DrawEllipse(Solid(color), null, new Point(random.NextDouble() * width, height * (0.15 + 0.8 * random.NextDouble())), r, r);
			}
		}

		private static void Glow(DrawingContext dc, double x, double y, double rx, double ry, Color color, byte strength) =>
			dc.DrawEllipse(new RadialGradientBrush(Alpha(strength, color), Alpha(0, color)), null, new Point(x, y), rx, ry);

		private static Geometry Shape(params Point[] points)
		{
			var g = new StreamGeometry();
			using (var c = g.Open())
			{
				c.BeginFigure(points[0], true, true);
				c.PolyLineTo(points, true, true);
			}
			return g;
		}

		private static Brush Solid(Color c) => BGCompanion.Theme.Frozen(c);

		private static Brush Fade(Color from, Color to, double angle)
		{
			var b = new LinearGradientBrush(from, to, angle);
			b.Freeze();
			return b;
		}

		private static Color Alpha(byte a, Color c) => Color.FromArgb(a, c.R, c.G, c.B);

		private static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
	}
}
