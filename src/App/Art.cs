using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RolcsysBGHelper.App
{
	/// <summary>
	/// The minion card pieces (frame, stat gems, keyword marks) and tavern tier icons, drawn in code.
	/// Each picture keeps the size and layout the overlay and the stats page place it with:
	/// minion layers are 300x350 with the portrait oval centred at (152,164), 87x120 radius;
	/// the divine shield is 325x311 (portrait at 164,152); tier icons are 81x81.
	/// </summary>
	public static class Art
	{
		private const double Scale = 2.0;

		private static readonly Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>();

		private static readonly Point Portrait = new Point(152, 164);

		public static BitmapSource Get(string file)
		{
			if (cache.TryGetValue(file, out var image))
			{
				return image;
			}
			try
			{
				image = Draw(file);
			}
			catch (Exception ex)
			{
				BGCompanion.Log.Core.Debug("picture " + file + " failed: " + ex.Message);
				image = null;
			}
			cache[file] = image;
			return image;
		}

		private static BitmapSource Draw(string file)
		{
			bool gold = file.Contains("premium");
			switch (file)
			{
				case "Minion/border.png":
				case "Minion/border_premium.png":
					return Render(300, 350, dc => Border(dc, gold));
				case "Minion/stats.png":
				case "Minion/stats_premium.png":
					return Render(300, 350, dc => Stats(dc, gold));
				case "Minion/taunt.png":
				case "Minion/taunt_premium.png":
					return Render(300, 350, dc => Taunt(dc, gold));
				case "Minion/divine-shield.png":
					return Render(325, 311, Divine);
				case "Minion/reborn.png":
					return Render(300, 350, Reborn);
				case "Minion/deathrattle.png":
					return Render(300, 350, dc => Badge(dc, new Point(152, 300), Color.FromRgb(70, 52, 92), "☠"));
				case "Minion/deathrattle-side.png":
					// Deathrattle next to a Venomous / Poisonous minion's mark, which takes the bottom middle
					return Render(300, 350, dc => Badge(dc, new Point(62, 176), Color.FromRgb(70, 52, 92), "☠"));
				case "Minion/poisonous.png":
					return Render(300, 350, PoisonDrop);
				case "Minion/venomous.png":
					return Render(300, 350, Vial);
				case "Minion/windfury.png":
					return Render(300, 350, Windfury);
				case "Minion/stealth.png":
					return Render(300, 350, Stealth);
				case "Minion/resilient.png":
					return Render(300, 350, Resilient);
				case "Minion/rally.png":
					return Render(300, 350, Bolt);
			}
			if (file.StartsWith("tier-", StringComparison.Ordinal) && int.TryParse(file.Substring(5, 1), out int tier))
			{
				return Render(81, 81, dc => Tier(dc, tier));
			}
			return null;
		}

		private static BitmapSource Render(int width, int height, Action<DrawingContext> draw)
		{
			var visual = new DrawingVisual();
			using (var dc = visual.RenderOpen())
			{
				// The bitmap's DPI already renders at Scale x: drawing units stay 1:1 with layout units.
				draw(dc);
			}
			var bitmap = new RenderTargetBitmap((int)(width * Scale), (int)(height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
			bitmap.Render(visual);
			bitmap.Freeze();
			return bitmap;
		}

		private static Brush Metal(bool gold)
		{
			var brush = gold
				? new LinearGradientBrush(new GradientStopCollection
				{
					new GradientStop(Color.FromRgb(255, 236, 150), 0.0),
					new GradientStop(Color.FromRgb(232, 170, 40), 0.45),
					new GradientStop(Color.FromRgb(150, 96, 12), 1.0)
				}, new Point(0, 0), new Point(1, 1))
				: new LinearGradientBrush(new GradientStopCollection
				{
					new GradientStop(Color.FromRgb(196, 196, 200), 0.0),
					new GradientStop(Color.FromRgb(120, 122, 128), 0.5),
					new GradientStop(Color.FromRgb(62, 62, 68), 1.0)
				}, new Point(0, 0), new Point(1, 1));
			brush.Freeze();
			return brush;
		}

		private static void Border(DrawingContext dc, bool gold)
		{
			// Like the game's: a dark shadow round the edge of the picture, then a bevelled stone rim (gold for
			// golden minions) - dark and narrow enough not to look like a Divine Shield.
			var vignette = new RadialGradientBrush(new GradientStopCollection
			{
				new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.0),
				new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.78),
				new GradientStop(Color.FromArgb(150, 0, 0, 0), 1.0)
			});
			dc.DrawEllipse(vignette, null, Portrait, 87.5, 120.5);
			dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), 15), Portrait, 92, 125);
			var rim = gold
				? new LinearGradientBrush(new GradientStopCollection
				{
					new GradientStop(Color.FromRgb(255, 233, 150), 0.0),
					new GradientStop(Color.FromRgb(214, 158, 48), 0.5),
					new GradientStop(Color.FromRgb(120, 76, 12), 1.0)
				}, new Point(0, 0), new Point(0, 1))
				: new LinearGradientBrush(new GradientStopCollection
				{
					new GradientStop(Color.FromRgb(150, 136, 118), 0.0),
					new GradientStop(Color.FromRgb(96, 84, 70), 0.5),
					new GradientStop(Color.FromRgb(48, 40, 34), 1.0)
				}, new Point(0, 0), new Point(0, 1));
			dc.DrawEllipse(null, new Pen(rim, gold ? 8 : 7), Portrait, 91.5, 124.5);
			// Bevel: a light line on the outer edge, a dark one where the rim meets the picture.
			dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(gold ? (byte)150 : (byte)90, 255, 255, 255)), 1.2), Portrait, 95, 128);
			dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(230, 10, 8, 6)), 2), Portrait, 87.8, 120.8);
		}

		private static void Gem(DrawingContext dc, Point center, Color light, Color dark, bool gold)
		{
			var fill = new RadialGradientBrush(light, dark) { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.45, 0.4) };
			dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(160, 0, 0, 0)), null, new Point(center.X + 2, center.Y + 3), 38, 38);
			dc.DrawEllipse(fill, new Pen(gold ? Metal(true) : new SolidColorBrush(Color.FromRgb(40, 30, 24)), gold ? 7 : 5), center, 34, 34);
		}

		/// <summary>The health gem: a drop, as in the game.</summary>
		private static void Drop(DrawingContext dc, Point c, Color light, Color dark, bool gold)
		{
			StreamGeometry Shape(double dx, double dy, double r)
			{
				var g = new StreamGeometry();
				using (var ctx = g.Open())
				{
					var tip = new Point(c.X + dx, c.Y + dy - r * 1.55);
					ctx.BeginFigure(tip, true, true);
					ctx.BezierTo(new Point(c.X + dx + r * 0.35, c.Y + dy - r * 1.05), new Point(c.X + dx + r, c.Y + dy - r * 0.55), new Point(c.X + dx + r, c.Y + dy), true, true);
					ctx.ArcTo(new Point(c.X + dx - r, c.Y + dy), new Size(r, r), 0, true, SweepDirection.Clockwise, true, true);
					ctx.BezierTo(new Point(c.X + dx - r, c.Y + dy - r * 0.55), new Point(c.X + dx - r * 0.35, c.Y + dy - r * 1.05), tip, true, true);
				}
				g.Freeze();
				return g;
			}
			var fill = new RadialGradientBrush(light, dark) { GradientOrigin = new Point(0.35, 0.45), Center = new Point(0.45, 0.55) };
			dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(160, 0, 0, 0)), null, Shape(2, 3, 37));
			dc.DrawGeometry(fill, new Pen(gold ? Metal(true) : new SolidColorBrush(Color.FromRgb(40, 30, 24)), gold ? 7 : 5), Shape(0, 0, 34));
		}

		private static void Stats(DrawingContext dc, bool gold)
		{
			Gem(dc, new Point(94, 248), Color.FromRgb(255, 222, 92), Color.FromRgb(196, 120, 0), gold);
			Drop(dc, new Point(206, 250), Color.FromRgb(255, 96, 80), Color.FromRgb(140, 18, 14), gold);
		}

		private static void Taunt(DrawingContext dc, bool gold)
		{
			var shield = new StreamGeometry();
			using (var g = shield.Open())
			{
				g.BeginFigure(new Point(152, 28), true, true);
				g.BezierTo(new Point(208, 44), new Point(248, 40), new Point(262, 56), true, true);
				g.BezierTo(new Point(270, 170), new Point(248, 268), new Point(152, 336), true, true);
				g.BezierTo(new Point(56, 268), new Point(34, 170), new Point(42, 56), true, true);
				g.BezierTo(new Point(56, 40), new Point(96, 44), new Point(152, 28), true, true);
			}
			shield.Freeze();
			// The game's Taunt: a big stone shield behind the portrait with a metal rim and rivets.
			dc.PushTransform(new TranslateTransform(2, 4));
			dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), null, shield);
			dc.Pop();
			var stone = new RadialGradientBrush(gold ? Color.FromRgb(236, 196, 100) : Color.FromRgb(176, 172, 164), gold ? Color.FromRgb(110, 70, 14) : Color.FromRgb(58, 56, 54))
			{
				GradientOrigin = new Point(0.5, 0.3), Center = new Point(0.5, 0.4), RadiusX = 0.7, RadiusY = 0.7
			};
			var join = new Pen(new SolidColorBrush(Color.FromRgb(24, 20, 16)), 15) { LineJoin = PenLineJoin.Round };
			dc.DrawGeometry(null, join, shield);
			dc.DrawGeometry(stone, new Pen(Metal(gold), 9) { LineJoin = PenLineJoin.Round }, shield);
			foreach (var p in new[] { new Point(50, 64), new Point(254, 64), new Point(152, 38), new Point(56, 210), new Point(248, 210) })
			{
				dc.DrawEllipse(new RadialGradientBrush(Color.FromRgb(240, 236, 226), Color.FromRgb(90, 86, 80)) { GradientOrigin = new Point(0.3, 0.3) },
					new Pen(new SolidColorBrush(Color.FromRgb(30, 26, 22)), 1.5), p, 5, 5);
			}
		}

		private static Color Alpha(byte a, Color c) => Color.FromArgb(a, c.R, c.G, c.B);

		/// <summary>The game's Divine Shield: a golden bubble over the whole minion, clear in the middle, bright at its edge.</summary>
		private static void Divine(DrawingContext dc)
		{
			var c = new Point(164, 152);
			Color tint = Color.FromRgb(255, 210, 70);
			dc.DrawEllipse(new RadialGradientBrush(new GradientStopCollection
			{
				new GradientStop(Alpha(0, tint), 0.82),
				new GradientStop(Alpha(160, tint), 0.9),
				new GradientStop(Alpha(0, tint), 1.0)
			}), null, c, 132, 156);
			dc.DrawEllipse(new RadialGradientBrush(new GradientStopCollection
			{
				new GradientStop(Alpha(15, tint), 0.0),
				new GradientStop(Alpha(55, tint), 0.6),
				new GradientStop(Alpha(150, tint), 0.9),
				new GradientStop(Alpha(220, Lighter(tint)), 1.0)
			}), new Pen(new SolidColorBrush(Alpha(240, Lighter(tint))), 3), c, 114, 142);
			// light on the glass: a long shine top left, a small one bottom right
			dc.PushTransform(new RotateTransform(-32, 108, 62));
			dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(220, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)), null, new Point(108, 62), 40, 13);
			dc.Pop();
			dc.PushTransform(new RotateTransform(-32, 232, 238));
			dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(170, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)), null, new Point(232, 238), 20, 7);
			dc.Pop();
		}

		/// <summary>Reborn: as in the game, a cyan glow round the rim and over the edge of the portrait, with crackling
		/// energy reaching in from the rim; the middle of the portrait stays clear.</summary>
		private static void Reborn(DrawingContext dc)
		{
			Color cyan = Color.FromRgb(110, 225, 255);
			dc.DrawEllipse(null, new Pen(new SolidColorBrush(Alpha(70, cyan)), 16), Portrait, 93, 126);
			dc.DrawEllipse(null, new Pen(new SolidColorBrush(Alpha(150, cyan)), 7), Portrait, 92, 125);
			dc.DrawEllipse(null, new Pen(new SolidColorBrush(Alpha(240, Lighter(cyan))), 2.5), Portrait, 92, 125);
			var rnd = new Random(11); // fixed seed: the same crackles every time
			Point At(double a, double f) => new Point(Portrait.X + 87 * f * Math.Cos(a), Portrait.Y + 120 * f * Math.Sin(a));
			var crackle = new StreamGeometry();
			using (var g = crackle.Open())
			{
				// veins: from the rim inwards, bending as they go, some with a branch
				for (int i = 0; i < 14; i++)
				{
					double a = 2 * Math.PI * i / 14 + (rnd.NextDouble() - 0.5) * 0.3, bend = (rnd.NextDouble() - 0.5) * 0.5;
					double reach = 0.55 + rnd.NextDouble() * 0.2;
					g.BeginFigure(At(a, 1.02), false, false);
					g.QuadraticBezierTo(At(a + bend, (1 + reach) / 2), At(a + bend * 1.6, reach), true, true);
					if (rnd.NextDouble() < 0.5)
					{
						g.BeginFigure(At(a + bend * 0.7, 0.85), false, false);
						g.LineTo(At(a + bend * 0.7 + (rnd.NextDouble() < 0.5 ? -0.2 : 0.2), 0.74), true, true);
					}
				}
				// arcs running along the edge, as the energy swirls round
				for (int i = 0; i < 5; i++)
				{
					double a = 2 * Math.PI * i / 5 + rnd.NextDouble(), f = 0.84 + rnd.NextDouble() * 0.06;
					g.BeginFigure(At(a, f), false, false);
					g.ArcTo(At(a + 0.7, f), new Size(87 * f, 120 * f), 0, false, SweepDirection.Clockwise, true, true);
				}
			}
			crackle.Freeze();
			dc.PushClip(new EllipseGeometry(Portrait, 87, 120));
			dc.DrawEllipse(new RadialGradientBrush(new GradientStopCollection
			{
				new GradientStop(Alpha(0, cyan), 0.45),
				new GradientStop(Alpha(70, cyan), 0.8),
				new GradientStop(Alpha(160, cyan), 1.0)
			}), null, Portrait, 87, 120);
			Pen Line(byte a, double w) => new Pen(new SolidColorBrush(a > 200 ? Color.FromArgb(a, 230, 252, 255) : Alpha(a, cyan)), w)
			{
				StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
			};
			dc.DrawGeometry(null, Line(90, 7), crackle);
			dc.DrawGeometry(null, Line(235, 1.8), crackle);
			dc.Pop();
		}

		/// <summary>Part of an ellipse round the portrait, from angle a0 to a1 (degrees, clockwise from the right).</summary>
		private static void Arc(DrawingContext dc, Pen pen, double rx, double ry, double a0, double a1)
		{
			Point At(double a) => new Point(Portrait.X + rx * Math.Cos(a * Math.PI / 180), Portrait.Y + ry * Math.Sin(a * Math.PI / 180));
			var g = new StreamGeometry();
			using (var ctx = g.Open())
			{
				ctx.BeginFigure(At(a0), false, false);
				ctx.ArcTo(At(a1), new Size(rx, ry), 0, a1 - a0 > 180, SweepDirection.Clockwise, true, true);
			}
			g.Freeze();
			dc.DrawGeometry(null, pen, g);
		}

		/// <summary>Windfury: as in the game, pale green gusts sweeping across the middle of the portrait, and round its sides.</summary>
		private static void Windfury(DrawingContext dc)
		{
			Pen P(byte a, double w) => new Pen(new SolidColorBrush(Color.FromArgb(a, 215, 255, 215)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
			foreach (double mid in new[] { 180.0, 0.0 })
			{
				Arc(dc, P(90, 12), 104, 137, mid - 38, mid + 30);
				Arc(dc, P(220, 5), 104, 137, mid - 34, mid + 26);
			}
			// the gusts: S-curves through the middle, a wide soft glow under a bright line
			var gusts = new StreamGeometry();
			using (var g = gusts.Open())
			{
				g.BeginFigure(new Point(78, 128), false, false);
				g.BezierTo(new Point(120, 78), new Point(170, 150), new Point(226, 98), true, true);
				g.BeginFigure(new Point(70, 182), false, false);
				g.BezierTo(new Point(125, 228), new Point(180, 126), new Point(234, 166), true, true);
				g.BeginFigure(new Point(96, 232), false, false);
				g.BezierTo(new Point(140, 200), new Point(170, 262), new Point(212, 222), true, true);
			}
			gusts.Freeze();
			dc.PushClip(new EllipseGeometry(Portrait, 87, 120));
			dc.DrawGeometry(null, P(70, 16), gusts);
			dc.DrawGeometry(null, P(130, 8), gusts);
			dc.DrawGeometry(null, P(245, 3.5), gusts);
			dc.Pop();
		}

		/// <summary>Stealth: the portrait greyed out behind a smoky haze, as the game hides the minion.</summary>
		private static void Stealth(DrawingContext dc)
		{
			dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(130, 150, 150, 150), Color.FromArgb(200, 70, 70, 70)), null, Portrait, 87, 120);
			var fog = new RadialGradientBrush(Color.FromArgb(110, 215, 215, 215), Color.FromArgb(0, 215, 215, 215));
			foreach (var (x, y, rx, ry) in new[] { (122.0, 110.0, 60.0, 22.0), (182.0, 176.0, 58.0, 20.0), (140.0, 236.0, 50.0, 16.0) })
			{
				dc.DrawEllipse(fog, null, new Point(x, y), rx, ry);
			}
		}

		/// <summary>Resilient: a purple badge with a white shield on the frame's right edge (the Dark Gift gem is higher up).</summary>
		private static void Resilient(DrawingContext dc)
		{
			var c = new Point(242, 176);
			Badge(dc, c, Color.FromRgb(140, 70, 200), "");
			var shield = new StreamGeometry();
			using (var g = shield.Open())
			{
				g.BeginFigure(new Point(c.X, c.Y - 13), true, true);
				g.LineTo(new Point(c.X + 11, c.Y - 9), true, true);
				g.BezierTo(new Point(c.X + 11, c.Y + 3), new Point(c.X + 6, c.Y + 10), new Point(c.X, c.Y + 14), true, true);
				g.BezierTo(new Point(c.X - 6, c.Y + 10), new Point(c.X - 11, c.Y + 3), new Point(c.X - 11, c.Y - 9), true, true);
			}
			shield.Freeze();
			dc.DrawGeometry(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(50, 20, 80)), 1.5), shield);
		}

		/// <summary>Poisonous: a green drop at the bottom of the portrait.</summary>
		private static void PoisonDrop(DrawingContext dc)
		{
			dc.PushTransform(new ScaleTransform(0.85, 0.85, 152, 300));
			Drop(dc, new Point(152, 288), Color.FromRgb(170, 255, 120), Color.FromRgb(20, 110, 30), false);
			dc.Pop();
		}

		/// <summary>Venomous: the game's little glass vial of green venom at the bottom of the portrait.</summary>
		private static void Vial(DrawingContext dc)
		{
			// as big as in the game next to the stat gems; its foot stays at the gems' bottom
			dc.PushTransform(new ScaleTransform(1.5, 1.5, 152, 300));
			var bulb = new EllipseGeometry(new Point(152, 284), 17, 17);
			var neck = new RectangleGeometry(new Rect(145, 249, 14, 30), 3, 3);
			var glass = new CombinedGeometry(GeometryCombineMode.Union, bulb, neck);
			var liquid = new CombinedGeometry(GeometryCombineMode.Intersect, glass, new RectangleGeometry(new Rect(120, 262, 64, 60)));
			dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(150, 120, 255, 90), Color.FromArgb(0, 120, 255, 90)), null, new Point(152, 278), 32, 36);
			dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(120, 200, 230, 240)), new Pen(new SolidColorBrush(Color.FromRgb(24, 30, 28)), 4), glass);
			dc.DrawGeometry(new RadialGradientBrush(Color.FromRgb(200, 255, 140), Color.FromRgb(40, 170, 40)) { GradientOrigin = new Point(0.4, 0.35) }, null, liquid);
			dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), 1.5), glass);
			dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(196, 140, 84), Color.FromRgb(110, 66, 30), 90),
				new Pen(new SolidColorBrush(Color.FromRgb(40, 24, 12)), 2), new Rect(143, 241, 18, 11), 3, 3);
			dc.PushTransform(new RotateTransform(-35, 143, 280));
			dc.DrawEllipse(Brushes.White, null, new Point(143, 280), 3, 7);
			dc.Pop();
			dc.Pop();
		}

		/// <summary>Rally: the game's golden lightning bolt at the bottom middle, between the stat gems.</summary>
		private static void Bolt(DrawingContext dc)
		{
			var bolt = new StreamGeometry();
			using (var g = bolt.Open())
			{
				Point[] p = { new Point(2, -30), new Point(20, -30), new Point(9, -8), new Point(20, -8), new Point(-13, 30), new Point(-4, 5), new Point(-16, 5) };
				g.BeginFigure(new Point(152 + p[0].X * 1.55, 288 + p[0].Y * 1.55), true, true);
				foreach (Point q in p.Skip(1))
				{
					g.LineTo(new Point(152 + q.X * 1.55, 288 + q.Y * 1.55), true, true);
				}
			}
			bolt.Freeze();
			dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(190, 255, 210, 60), Color.FromArgb(0, 255, 210, 60)), null, new Point(152, 288), 40, 54);
			dc.DrawGeometry(new LinearGradientBrush(Color.FromRgb(255, 248, 160), Color.FromRgb(255, 165, 25), 90), new Pen(new SolidColorBrush(Color.FromRgb(70, 35, 5)), 5) { LineJoin = PenLineJoin.Round }, bolt);
			dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(170, 255, 255, 230)), 1.5) { LineJoin = PenLineJoin.Round }, bolt);
		}

		private static void Badge(DrawingContext dc, Point center, Color color, string glyph)
		{
			dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), null, new Point(center.X + 1.5, center.Y + 2), 25, 25);
			dc.DrawEllipse(new RadialGradientBrush(Lighter(color), color), new Pen(Metal(false), 4), center, 23, 23);
			var text = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Symbol"), 28, Brushes.White, 1.0);
			dc.DrawText(text, new Point(center.X - text.Width / 2, center.Y - text.Height / 2));
		}

		private static Color Lighter(Color c) => Color.FromRgb((byte)Math.Min(255, c.R + 70), (byte)Math.Min(255, c.G + 70), (byte)Math.Min(255, c.B + 70));

		private static void Tier(DrawingContext dc, int tier)
		{
			var hex = new StreamGeometry();
			using (var g = hex.Open())
			{
				for (int i = 0; i < 6; i++)
				{
					double a = Math.PI / 3 * i - Math.PI / 2;
					var p = new Point(40.5 + 33 * Math.Cos(a), 40.5 + 36 * Math.Sin(a));
					if (i == 0)
					{
						g.BeginFigure(p, true, true);
					}
					else
					{
						g.LineTo(p, true, true);
					}
				}
			}
			hex.Freeze();
			dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), null, hex);
			dc.PushTransform(new TranslateTransform(0, -1.5));
			var fill = new LinearGradientBrush(Color.FromRgb(70, 112, 170), Color.FromRgb(24, 40, 70), 90);
			dc.DrawGeometry(fill, new Pen(Metal(true), 4), hex);
			var text = new FormattedText(tier.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
				new Typeface(Fonts.Title, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 40, Brushes.White, 1.0);
			var geometry = text.BuildGeometry(new Point(40.5 - text.Width / 2, 40.5 - text.Height / 2));
			dc.DrawGeometry(null, new Pen(Brushes.Black, 5) { LineJoin = PenLineJoin.Round }, geometry);
			dc.DrawGeometry(Brushes.White, null, geometry);
			dc.Pop();
		}
	}
}
