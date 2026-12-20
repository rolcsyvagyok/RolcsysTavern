using System;
using System.Windows;
using System.Windows.Media;

namespace RolcsysBGHelper.App
{
	/// <summary>The places of Classic, Grotto and Midnight (Crystal's is in Scenery.cs). Backdrops are 1600 x 1000 (the page covers the left), banners 900 x 260, seams 40 x 520.</summary>
	internal static partial class Scenery
	{
		private static readonly Color Brass = Rgb(0xF2B33D);
		private static readonly Color Aqua = Rgb(0x48C9B0);
		private static readonly Color Foam = Rgb(0xB8FFF0);
		private static readonly Color Moon = Rgb(0xE4E7EE);

		// ---------- Classic: inside Bob's tavern, by the fire ----------

		private static void TavernBackdrop(DrawingContext dc)
		{
			const double floor = 840;
			Wall(dc, 1600, floor, 1000, 92);
			Glow(dc, 1300, 720, 620, 460, Amber, 120);
			Hearth(dc, 1300, floor, 1.5);
			Shelf(dc, 1010, 470, 5);
			Shelf(dc, 1510, 520, 4);
			Shelf(dc, 1510, 400, 4);
			// Roof beams.
			dc.DrawRectangle(Fade(Rgb(0x2B1A0D), Rgb(0x120A05), 90), null, new Rect(0, 0, 1600, 54));
			foreach (double x in new[] { 120.0, 860, 1570 })
			{
				dc.DrawRectangle(Fade(Rgb(0x24160B), Rgb(0x150C06), 0), null, new Rect(x - 20, 0, 40, floor));
				foreach (int side in new[] { -1, 1 })
				{
					dc.DrawGeometry(Solid(Rgb(0x1C1108)), null, Shape(new Point(x + side * 20, 170), new Point(x + side * 120, 54), new Point(x + side * 82, 54), new Point(x + side * 20, 124)));
				}
			}
			foreach (var (x, length) in new[] { (330.0, 110.0), (640, 160), (1060, 130), (1440, 100) })
			{
				Lantern(dc, x, 54, length, 1.3);
			}
			Barrel(dc, 1530, 985, 1.7);
			Barrel(dc, 1020, 960, 1.3);
			Coins(dc, 1160, 975, 1.6);
			Barrel(dc, 130, 990, 1.6);
			Coins(dc, 480, 985, 1.4);
			Glints(dc, 1600, floor, 40, Brass, Amber);
		}

		private static void TavernBanner(DrawingContext dc)
		{
			const double floor = 222;
			Wall(dc, 900, floor, 260, 52);
			Glow(dc, 690, 170, 320, 190, Amber, 130);
			Hearth(dc, 690, floor, 0.78);
			Shelf(dc, 530, 130, 4);
			dc.DrawRectangle(Solid(Rgb(0x170D06)), null, new Rect(0, 0, 900, 16));
			Lantern(dc, 575, 16, 30, 0.75);
			Lantern(dc, 826, 16, 46, 0.75);
			Barrel(dc, 850, 246, 0.85);
			Coins(dc, 785, 250, 0.7);
			Glints(dc, 900, floor, 18, Brass, Amber);
		}

		/// <summary>A candle and some coins.</summary>
		private static void TavernOrnament(DrawingContext dc)
		{
			Coins(dc, 22, 18.5, 0.42);
			Glow(dc, 50, 6, 10, 10, Amber, 150);
			dc.DrawRectangle(Solid(Rgb(0xE9D9B5)), null, new Rect(48, 9, 4, 9));
			Flame(dc, Solid(Rgb(0xFFE08A)), 50, 9, 4, 8);
		}

		/// <summary>A brass rod with the app's hexagons as studs.</summary>
		private static void TavernSeam(DrawingContext dc)
		{
			SeamGlow(dc, Brass);
			dc.DrawRectangle(Metal(), null, new Rect(17.5, 0, 5, 520));
			foreach (double y in new[] { 65.0, 195, 325, 455 })
			{
				dc.DrawRectangle(Metal(), null, new Rect(14, y - 22, 12, 4));
				dc.DrawRectangle(Metal(), null, new Rect(14, y + 18, 12, 4));
				dc.DrawGeometry(Solid(Rgb(0x1A1008)), new Pen(Solid(Brass), 2), Hexagon(20, y, 12));
				dc.DrawGeometry(Fade(Rgb(0xFFE3A0), Rgb(0xD98A1F), 90), null, Hexagon(20, y, 6));
			}
		}

		private static void Wall(DrawingContext dc, double width, double floor, double bottom, double plank)
		{
			dc.DrawRectangle(Fade(Rgb(0x1A1009), Rgb(0x3A2413), 90), null, new Rect(0, 0, width, floor));
			var gap = new Pen(Solid(Alpha(120, Rgb(0x0C0704))), 3);
			for (double x = plank / 2; x < width; x += plank)
			{
				dc.DrawLine(gap, new Point(x, 0), new Point(x, floor));
			}
			dc.DrawRectangle(Fade(Rgb(0x3B2412), Rgb(0x0F0905), 90), null, new Rect(0, floor, width, bottom - floor));
			// The floor boards run towards the fire.
			for (int i = -14; i <= 14; i++)
			{
				dc.DrawLine(gap, new Point(width * 0.8 + i * plank * 0.7, floor), new Point(width * 0.8 + i * plank * 1.5, bottom));
			}
		}

		private static void Hearth(DrawingContext dc, double x, double ground, double scale)
		{
			dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, ground));
			var joint = new Pen(Solid(Rgb(0x221A15)), 2);
			dc.DrawRectangle(Fade(Rgb(0x2A211B), Rgb(0x43362C), 90), null, new Rect(-72, -560, 144, 410));
			dc.DrawRectangle(Fade(Rgb(0x4D3F34), Rgb(0x66503D), 90), null, new Rect(-110, -150, 220, 150));
			for (int row = 0; row < 6; row++)
			{
				double y = -150 + row * 25;
				dc.DrawLine(joint, new Point(-110, y), new Point(110, y));
				for (double sx = -110 + row % 2 * 18; sx <= 110; sx += 36)
				{
					dc.DrawLine(joint, new Point(sx, y), new Point(sx, y + 25));
				}
			}
			// The opening and the fire.
			dc.DrawRoundedRectangle(Solid(Rgb(0x120A07)), new Pen(Solid(Rgb(0x2B201A)), 6), new Rect(-66, -108, 132, 130), 54, 54);
			dc.PushClip(new RectangleGeometry(new Rect(-63, -105, 126, 130), 51, 51));
			Glow(dc, 0, -14, 78, 84, Rgb(0xFF7A1F), 210);
			foreach (var (fx, w, h, color) in new[]
			{
				(-28.0, 38.0, 56.0, 0xD9480F), (30, 40, 62, 0xD9480F), (0, 58, 88, 0xF06A14), (-16, 30, 50, 0xFFA033), (18, 28, 46, 0xFFA033), (0, 26, 44, 0xFFE08A)
			})
			{
				Flame(dc, Solid(Rgb(color)), fx, -8, w, h);
			}
			dc.Pop();
			dc.DrawRoundedRectangle(Solid(Rgb(0x3A2110)), null, new Rect(-48, -15, 96, 11), 5, 5);
			dc.DrawRoundedRectangle(Solid(Rgb(0x52301A)), null, new Rect(-36, -23, 72, 10), 5, 5);
			dc.DrawRectangle(Solid(Rgb(0x2B201A)), null, new Rect(-124, -4, 248, 27));
			// The mantel and the sign of the house.
			dc.DrawRectangle(Fade(Rgb(0x6B4220), Rgb(0x3B2310), 90), null, new Rect(-128, -166, 256, 18));
			dc.DrawGeometry(Solid(Rgb(0x1A1008)), new Pen(Solid(Brass), 5), Hexagon(0, -222, 34));
			dc.DrawGeometry(Fade(Rgb(0xFFE3A0), Rgb(0xD98A1F), 90), null, Hexagon(0, -222, 15));
			foreach (double cx in new[] { -104.0, -88, 96 })
			{
				dc.DrawRectangle(Solid(Rgb(0xE9D9B5)), null, new Rect(cx - 4, -186, 8, 20));
				Glow(dc, cx, -192, 22, 22, Amber, 150);
				Flame(dc, Solid(Rgb(0xFFE08A)), cx, -186, 6, 13);
			}
			dc.Pop();
		}

		private static void Flame(DrawingContext dc, Brush fill, double x, double y, double width, double height)
		{
			var g = new StreamGeometry();
			using (var c = g.Open())
			{
				c.BeginFigure(new Point(x, y - height), true, true);
				c.BezierTo(new Point(x + width * 0.1, y - height * 0.6), new Point(x + width * 0.9, y - height * 0.35), new Point(x, y), false, false);
				c.BezierTo(new Point(x - width * 0.9, y - height * 0.2), new Point(x - width * 0.35, y - height * 0.6), new Point(x, y - height), false, false);
			}
			dc.DrawGeometry(fill, null, g);
		}

		private static void Lantern(DrawingContext dc, double x, double top, double length, double scale)
		{
			dc.DrawLine(new Pen(Solid(Rgb(0x0B0704)), 2), new Point(x, top), new Point(x, top + length));
			dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, top + length));
			Glow(dc, 0, 20, 76, 76, Amber, 130);
			dc.DrawRectangle(Fade(Rgb(0xFFE9B8), Rgb(0xF09A38), 90), null, new Rect(-9, 6, 18, 26));
			var frame = Solid(Rgb(0x4A3013));
			dc.DrawGeometry(frame, null, Shape(new Point(-13, 7), new Point(-5, -3), new Point(5, -3), new Point(13, 7)));
			dc.DrawRectangle(frame, null, new Rect(-12, 31, 24, 5));
			dc.DrawRectangle(frame, null, new Rect(-10, 6, 2.5, 26));
			dc.DrawRectangle(frame, null, new Rect(7.5, 6, 2.5, 26));
			dc.Pop();
		}

		private static void Shelf(DrawingContext dc, double x, double y, int count)
		{
			var colors = new[] { 0x5E8C4A, 0xB0562E, 0x3F7C86, 0xC79A3A, 0x7B4A86 };
			for (int i = 0; i < count; i++)
			{
				double bx = x - count * 11 + i * 22 + 11, h = 22 + i * 7 % 12;
				var glass = Fade(Rgb(colors[i % colors.Length]), Rgb(0x2A1A10), 90);
				dc.DrawRoundedRectangle(glass, null, new Rect(bx - 7, y - h, 14, h), 3, 3);
				dc.DrawRectangle(glass, null, new Rect(bx - 2.5, y - h - 10, 5, 11));
			}
			dc.DrawRectangle(Fade(Rgb(0x5A381B), Rgb(0x2B190B), 90), null, new Rect(x - count * 11 - 10, y, count * 22 + 20, 8));
		}

		private static void Barrel(DrawingContext dc, double x, double ground, double scale)
		{
			dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, ground));
			var g = new StreamGeometry();
			using (var c = g.Open())
			{
				c.BeginFigure(new Point(-26, 0), true, true);
				c.QuadraticBezierTo(new Point(-40, -38), new Point(-26, -76), false, false);
				c.LineTo(new Point(26, -76), false, false);
				c.QuadraticBezierTo(new Point(40, -38), new Point(26, 0), false, false);
			}
			dc.DrawGeometry(Fade(Rgb(0x7A4B22), Rgb(0x2C190B), 0), null, g);
			var gap = new Pen(Solid(Alpha(130, Rgb(0x1A0E06))), 1.5);
			foreach (double bx in new[] { -13.0, 0, 13 })
			{
				dc.DrawLine(gap, new Point(bx, -76), new Point(bx, 0));
			}
			dc.DrawRectangle(Metal(), null, new Rect(-31, -62, 62, 5));
			dc.DrawRectangle(Metal(), null, new Rect(-31, -19, 62, 5));
			dc.DrawEllipse(Solid(Rgb(0x8B5A2B)), null, new Point(0, -76), 26, 5);
			dc.Pop();
		}

		private static void Coins(DrawingContext dc, double x, double ground, double scale)
		{
			dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, ground));
			Glow(dc, 0, -8, 60, 34, Brass, 90);
			var rim = new Pen(Solid(Rgb(0x8A5A14)), 1);
			foreach (var (cx, stack) in new[] { (-24.0, 4), (0, 7), (22, 3), (42, 1), (-42, 1) })
			{
				for (int i = 0; i < stack; i++)
				{
					dc.DrawEllipse(Solid(i == stack - 1 ? Rgb(0xFFD873) : Brass), rim, new Point(cx, -3 - i * 5), 11, 4.5);
				}
			}
			dc.Pop();
		}

		private static Brush Metal() => Fade(Rgb(0xFFDD8A), Rgb(0x7A4C10), 0);

		private static Geometry Hexagon(double x, double y, double r)
		{
			var points = new Point[6];
			for (int i = 0; i < 6; i++)
			{
				double a = Math.PI / 3 * i - Math.PI / 2;
				points[i] = new Point(x + r * Math.Cos(a), y + r * Math.Sin(a));
			}
			return Shape(points);
		}

		// ---------- Grotto: a wreck on a glowing reef ----------

		private static void ReefBackdrop(DrawingContext dc)
		{
			Sea(dc, 1600, 1000);
			var far = Solid(Rgb(0x0D3641));
			foreach (var (x, w, h) in new[] { (60.0, 300.0, 420.0), (420, 260, 240), (760, 320, 330), (1120, 260, 260), (1580, 320, 520) })
			{
				Spike(dc, far, x, 1000, w, -h);
			}
			Wreck(dc, 1270, 880, 1.45);
			// The sea floor.
			dc.DrawEllipse(Fade(Rgb(0x12444A), Rgb(0x06161B), 90), null, new Point(1280, 1010), 620, 140);
			dc.DrawEllipse(Fade(Rgb(0x0E373E), Rgb(0x06161B), 90), null, new Point(300, 1030), 760, 130);
			foreach (var (x, y, s) in new[] { (1090.0, 300.0, 1.5), (1450, 210, 1.1), (1530, 470, 0.8), (640, 330, 1.0) })
			{
				Jelly(dc, x, y, s);
			}
			foreach (var (x, h) in new[] { (40.0, 420.0), (95, 300), (150, 360), (700, 260), (750, 190), (1030, 250), (1070, 330), (1500, 380), (1545, 520), (1585, 430) })
			{
				Kelp(dc, x, 1000, h);
			}
			Coral(dc, 1160, 950, 1.2, Rgb(0x2FB5A0));
			Coral(dc, 1440, 960, 1.5, Rgb(0xE08A6A));
			Coral(dc, 420, 985, 1.4, Rgb(0x2FB5A0));
			Bubbles(dc, 1600, 1000, 60);
		}

		private static void ReefBanner(DrawingContext dc)
		{
			Sea(dc, 900, 260);
			var far = Solid(Rgb(0x0D3641));
			foreach (var (x, w, h) in new[] { (470.0, 120.0, 110.0), (600, 110, 90), (870, 130, 190) })
			{
				Spike(dc, far, x, 260, w, -h);
			}
			Wreck(dc, 705, 226, 0.78);
			dc.DrawEllipse(Fade(Rgb(0x12444A), Rgb(0x06161B), 90), null, new Point(700, 266), 330, 44);
			Jelly(dc, 560, 62, 0.65);
			Jelly(dc, 850, 78, 0.8);
			foreach (var (x, h) in new[] { (540.0, 90.0), (560, 130), (842, 110), (866, 160), (886, 120) })
			{
				Kelp(dc, x, 260, h);
			}
			Coral(dc, 610, 246, 0.6, Rgb(0xE08A6A));
			Coral(dc, 806, 250, 0.7, Rgb(0x2FB5A0));
			Bubbles(dc, 900, 260, 26);
		}

		private static void ReefOrnament(DrawingContext dc)
		{
			Kelp(dc, 14, 19, 14);
			Kelp(dc, 47, 19, 16);
			Coral(dc, 30, 18, 0.2, Rgb(0xE08A6A));
		}

		/// <summary>A kelp stem with leaves and lights.</summary>
		private static void ReefSeam(DrawingContext dc)
		{
			SeamGlow(dc, Aqua);
			// Two whole waves, so the pieces join.
			double Stem(double y) => 20 + 4 * Math.Sin(y / 520 * Math.PI * 4);
			var points = new Point[53];
			for (int i = 0; i < points.Length; i++)
			{
				points[i] = new Point(Stem(i * 10), i * 10);
			}
			for (int i = 0; i < 8; i++)
			{
				double y = 35 + i * 60;
				Leaf(dc, Stem(y), y, 19, i % 2 == 0 ? 38 : 142);
			}
			dc.DrawGeometry(null, new Pen(Solid(Rgb(0x2FA892)), 4), Line(points));
			for (int i = 0; i < 4; i++)
			{
				double y = 68 + i * 130;
				Glow(dc, Stem(y), y, 15, 15, Foam, 190);
				dc.DrawEllipse(Solid(Foam), null, new Point(Stem(y), y), 4, 4);
			}
		}

		private static void Sea(DrawingContext dc, double width, double height)
		{
			dc.DrawRectangle(new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(Rgb(0x2C9C98), 0), new GradientStop(Rgb(0x14596A), 0.35), new GradientStop(Rgb(0x071A22), 1)
			}, 90), null, new Rect(0, 0, width, height));
			// Daylight through the water.
			var ray = Fade(Alpha(70, Foam), Alpha(0, Foam), 90);
			foreach (var (at, w) in new[] { (0.12, 0.05), (0.34, 0.03), (0.62, 0.04), (0.72, 0.07), (0.88, 0.03) })
			{
				double x = at * width, wide = w * width, lean = height * 0.25;
				dc.DrawGeometry(ray, null, Shape(new Point(x, 0), new Point(x + wide, 0), new Point(x + wide * 1.6 - lean, height * 0.85), new Point(x - wide - lean, height * 0.85)));
			}
		}

		private static void Wreck(DrawingContext dc, double x, double ground, double scale)
		{
			dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, ground));
			Glow(dc, 0, -50, 210, 130, Aqua, 90);
			dc.PushTransform(new RotateTransform(-9));
			var wood = Solid(Rgb(0x0A252D));
			// Masts, a torn sail and the rigging.
			dc.DrawLine(new Pen(wood, 7), new Point(-30, -60), new Point(-36, -210));
			dc.DrawLine(new Pen(wood, 7), new Point(52, -60), new Point(60, -150));
			dc.DrawLine(new Pen(wood, 5), new Point(-84, -180), new Point(14, -176));
			dc.DrawGeometry(Solid(Alpha(170, Rgb(0x1C5A62))), null, Shape(new Point(-78, -178), new Point(10, -174), new Point(2, -120), new Point(-14, -132), new Point(-26, -104), new Point(-44, -126), new Point(-66, -110)));
			var rope = new Pen(wood, 1.5);
			dc.DrawLine(rope, new Point(-36, -208), new Point(-128, -82));
			dc.DrawLine(rope, new Point(-36, -208), new Point(58, -148));
			dc.DrawLine(rope, new Point(60, -150), new Point(138, -78));
			// The hull, with a hole in its side.
			var hull = new StreamGeometry();
			using (var c = hull.Open())
			{
				c.BeginFigure(new Point(-138, -86), true, true);
				c.PolyLineTo(new[] { new Point(-84, -84), new Point(-76, -60), new Point(84, -58), new Point(96, -84), new Point(146, -80) }, true, true);
				c.BezierTo(new Point(132, -20), new Point(96, 14), new Point(40, 18), true, true);
				c.LineTo(new Point(-66, 18), true, true);
				c.BezierTo(new Point(-108, 6), new Point(-132, -36), new Point(-138, -86), true, true);
			}
			dc.DrawGeometry(Fade(Rgb(0x123C45), Rgb(0x081D24), 90), new Pen(Solid(Rgb(0x1C5A62)), 2), hull);
			dc.DrawLine(new Pen(wood, 2), new Point(-126, -40), new Point(130, -38));
			dc.DrawLine(new Pen(wood, 2), new Point(-108, -14), new Point(106, -12));
			dc.DrawGeometry(Solid(Rgb(0x04110F)), null, Shape(new Point(26, -34), new Point(44, -26), new Point(60, -34), new Point(70, -12), new Point(56, 4), new Point(36, -2), new Point(24, -12)));
			Glow(dc, 47, -14, 26, 20, Foam, 120);
			foreach (var (px, py) in new[] { (-100.0, -56.0), (-58, -49), (-18, -49), (108, -56) })
			{
				Glow(dc, px, py, 17, 17, Foam, 140);
				dc.DrawEllipse(Solid(Foam), new Pen(wood, 2), new Point(px, py), 6, 6);
			}
			dc.Pop();
			dc.Pop();
		}

		private static void Jelly(DrawingContext dc, double x, double y, double scale)
		{
			dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));
			Glow(dc, 0, 0, 80, 80, Aqua, 130);
			var thread = new Pen(Solid(Alpha(150, Foam)), 1.6);
			for (int i = -3; i <= 3; i++)
			{
				double tx = i * 7, length = 70 - Math.Abs(i) * 9;
				var g = new StreamGeometry();
				using (var c = g.Open())
				{
					c.BeginFigure(new Point(tx, 2), false, false);
					c.BezierTo(new Point(tx + 9, length * 0.35), new Point(tx - 9, length * 0.65), new Point(tx + 4, length), true, false);
				}
				dc.DrawGeometry(null, thread, g);
			}
			var dome = new StreamGeometry();
			using (var c = dome.Open())
			{
				c.BeginFigure(new Point(-28, 6), true, true);
				c.BezierTo(new Point(-28, -36), new Point(28, -36), new Point(28, 6), false, false);
				c.QuadraticBezierTo(new Point(0, -4), new Point(-28, 6), false, false);
			}
			dc.DrawGeometry(Fade(Alpha(235, Foam), Alpha(150, Aqua), 90), null, dome);
			dc.Pop();
		}

		private static void Kelp(DrawingContext dc, double x, double ground, double height)
		{
			var points = new Point[25];
			for (int i = 0; i < points.Length; i++)
			{
				double up = height * i / (points.Length - 1);
				points[i] = new Point(x + Math.Sin(up / 46 + x) * height * 0.03, ground - up);
			}
			double size = Math.Min(34, 10 + height * 0.06);
			for (int i = 2; i < points.Length; i += 2)
			{
				Leaf(dc, points[i].X, points[i].Y, size * (1.1 - i / 40.0), i % 4 == 0 ? -35 : -145);
			}
			dc.DrawGeometry(null, new Pen(Solid(Rgb(0x14695F)), Math.Max(2, size * 0.14)), Line(points));
		}

		private static void Leaf(DrawingContext dc, double x, double y, double length, double angle)
		{
			dc.PushTransform(new TranslateTransform(x, y));
			dc.PushTransform(new RotateTransform(angle));
			var g = new StreamGeometry();
			using (var c = g.Open())
			{
				c.BeginFigure(new Point(0, 0), true, true);
				c.QuadraticBezierTo(new Point(length * 0.45, -length * 0.36), new Point(length, 0), false, false);
				c.QuadraticBezierTo(new Point(length * 0.45, length * 0.22), new Point(0, 0), false, false);
			}
			dc.DrawGeometry(Fade(Rgb(0x15786B), Rgb(0x3CC0A6), 0), null, g);
			dc.Pop();
			dc.Pop();
		}

		private static void Coral(DrawingContext dc, double x, double ground, double scale, Color color)
		{
			dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, ground));
			var pen = new Pen(Solid(color), 8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
			foreach (var (x1, y1, x2, y2) in new[]
			{
				(0.0, 4.0, 0.0, -58.0), (0, -18, -24, -40), (-24, -40, -26, -66), (0, -30, 22, -50), (22, -50, 26, -78), (-24, -40, -42, -50), (22, -50, 42, -56)
			})
			{
				dc.DrawLine(pen, new Point(x1, y1), new Point(x2, y2));
			}
			dc.Pop();
		}

		private static void Bubbles(DrawingContext dc, double width, double height, int count)
		{
			var random = new Random(5);
			var rim = new Pen(Solid(Alpha(120, Foam)), 1);
			for (int i = 0; i < count; i++)
			{
				double r = 1.5 + random.NextDouble() * 5;
				dc.DrawEllipse(Solid(Alpha(28, Foam)), rim, new Point(random.NextDouble() * width, random.NextDouble() * height * 0.95), r, r);
			}
		}

		// ---------- Midnight: a keep in the mountains under a full moon ----------

		private static void PeaksBackdrop(DrawingContext dc)
		{
			Night(dc, 1600, 1000, 1180, 260, 105);
			foreach (var (x, w, h) in new[] { (80.0, 560.0, 380.0), (460, 620, 300), (860, 560, 400), (1220, 520, 280), (1560, 640, 460) })
			{
				Peak(dc, x, 830, w, h, Rgb(0x5B5F6B), Rgb(0x474A54));
			}
			Mist(dc, 1600, 690, 180);
			foreach (var (x, w, h) in new[] { (240.0, 620.0, 260.0), (720, 560, 210), (1340, 640, 360) })
			{
				Peak(dc, x, 930, w, h, Rgb(0x41444D), Rgb(0x2E3037));
			}
			Keep(dc, 1340, 700, 1.25);
			Mist(dc, 1600, 800, 170);
			Pines(dc, 1600, 1004, 46, 60, 150);
			Snow(dc, 1600, 1000, 120);
		}

		private static void PeaksBanner(DrawingContext dc)
		{
			Night(dc, 900, 260, 600, 66, 34);
			foreach (var (x, w, h) in new[] { (470.0, 220.0, 120.0), (620, 210, 90), (870, 240, 170) })
			{
				Peak(dc, x, 226, w, h, Rgb(0x5B5F6B), Rgb(0x474A54));
			}
			Mist(dc, 900, 170, 60);
			Peak(dc, 740, 262, 300, 126, Rgb(0x41444D), Rgb(0x2E3037));
			Keep(dc, 740, 180, 0.62);
			Mist(dc, 900, 206, 50);
			Pines(dc, 900, 262, 30, 22, 50);
			Snow(dc, 900, 260, 50);
		}

		private static void PeaksOrnament(DrawingContext dc)
		{
			Peak(dc, 44, 18, 28, 11, Rgb(0x8A8F9C), Rgb(0x5B5F6B));
			Peak(dc, 24, 18, 38, 17, Rgb(0x9CA1AE), Rgb(0x666A76));
		}

		/// <summary>A silver thread with the phases of the moon.</summary>
		private static void PeaksSeam(DrawingContext dc)
		{
			SeamGlow(dc, Moon);
			dc.DrawRectangle(Fade(Rgb(0xF2F4F8), Rgb(0x7C808C), 0), null, new Rect(18.8, 0, 2.4, 520));
			double y = 52;
			// How far the shadow has moved off the moon, and to which side (0: full moon).
			foreach (double shadow in new[] { -5.0, -10, 0, 10, 5 })
			{
				var at = new Point(20, y);
				y += 104;
				Glow(dc, at.X, at.Y, 19, 19, Moon, 110);
				dc.DrawEllipse(Solid(Rgb(0x2A2C33)), new Pen(Solid(Rgb(0x9CA0AC)), 1), at, 10, 10);
				Geometry lit = new EllipseGeometry(at, 9.5, 9.5);
				if (shadow != 0)
				{
					lit = new CombinedGeometry(GeometryCombineMode.Exclude, lit, new EllipseGeometry(new Point(at.X + shadow, at.Y), 9.5, 9.5));
				}
				dc.DrawGeometry(Solid(Moon), null, lit);
			}
		}

		private static void Night(DrawingContext dc, double width, double height, double moonX, double moonY, double r)
		{
			dc.DrawRectangle(Fade(Rgb(0x1B1D23), Rgb(0x747A88), 90), null, new Rect(0, 0, width, height));
			Glints(dc, width, height * 0.5, (int)(width / 12), Moon, Colors.White);
			Glow(dc, moonX, moonY, r * 4.2, r * 4.2, Moon, 110);
			dc.DrawEllipse(Fade(Rgb(0xF5F6F9), Rgb(0xC3C7D1), 60), null, new Point(moonX, moonY), r, r);
			foreach (var (x, y, size) in new[] { (-0.35, -0.2, 0.2), (0.25, 0.3, 0.26), (0.35, -0.4, 0.12), (-0.2, 0.5, 0.13), (0.05, -0.05, 0.09) })
			{
				dc.DrawEllipse(Solid(Alpha(110, Rgb(0x9DA2AF))), null, new Point(moonX + x * r, moonY + y * r), size * r, size * r);
			}
			// Thin clouds across the moon.
			foreach (var (x, y, w) in new[] { (-1.3, 0.5, 2.2), (1.2, 0.15, 1.9), (0.2, 0.85, 2.6) })
			{
				dc.DrawEllipse(Solid(Alpha(70, Rgb(0x555A67))), null, new Point(moonX + x * r, moonY + y * r), w * r, r * 0.13);
			}
		}

		/// <summary>A mountain with a lit and a dark side and snow on top.</summary>
		private static void Peak(DrawingContext dc, double x, double ground, double width, double height, Color lit, Color dark)
		{
			// Across: -1 (left foot) to 1 (right foot). Down: 0 (top) to 1 (ground).
			Point At(double across, double down) => new Point(x + width / 2 * across, ground - height * (1 - down));
			dc.DrawGeometry(Solid(lit), null, Shape(At(0, 0), At(-1, 1), At(0.2, 1), At(0.1, 0.55)));
			dc.DrawGeometry(Solid(dark), null, Shape(At(0, 0), At(1, 1), At(0.2, 1), At(0.1, 0.55)));
			dc.DrawGeometry(Solid(Rgb(0xDDE0E8)), null, Shape(At(0, 0), At(-0.3, 0.3), At(-0.18, 0.24), At(-0.1, 0.36), At(-0.03, 0.24), At(0.055, 0.3)));
			dc.DrawGeometry(Solid(Rgb(0x9EA3B0)), null, Shape(At(0, 0), At(0.28, 0.28), At(0.16, 0.22), At(0.1, 0.32), At(0.055, 0.3)));
		}

		private static void Keep(DrawingContext dc, double x, double ground, double scale)
		{
			dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, ground));
			Glow(dc, 0, -60, 170, 130, Moon, 60);
			var stone = Fade(Rgb(0x2B2D34), Rgb(0x1D1E23), 90);
			var roof = Solid(Rgb(0x15161A));
			var window = Solid(Rgb(0xFFF3D0));
			foreach (var (tx, w, h) in new[] { (-74.0, 26.0, 80.0), (74, 26, 92), (-36, 30, 128), (38, 28, 112), (0, 38, 170) })
			{
				dc.DrawRectangle(stone, null, new Rect(tx - w / 2, -h, w, h + 34));
				dc.DrawGeometry(roof, null, Shape(new Point(tx - w * 0.68, -h), new Point(tx, -h - w * 1.9), new Point(tx + w * 0.68, -h)));
				Glow(dc, tx, -h + 24, 15, 18, Rgb(0xFFF3D0), 120);
				dc.DrawRoundedRectangle(window, null, new Rect(tx - 3, -h + 16, 6, 15), 3, 3);
			}
			dc.DrawRectangle(stone, null, new Rect(-92, -38, 184, 74));
			for (double bx = -92; bx < 90; bx += 17.4)
			{
				dc.DrawRectangle(stone, null, new Rect(bx, -46, 10, 9));
			}
			dc.DrawRoundedRectangle(window, null, new Rect(-10, -10, 20, 46), 10, 10);
			dc.Pop();
		}

		private static void Mist(DrawingContext dc, double width, double y, double height)
		{
			var mist = Rgb(0x8A8F9C);
			dc.DrawRectangle(new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(Alpha(0, mist), 0), new GradientStop(Alpha(105, mist), 0.55), new GradientStop(Alpha(0, mist), 1)
			}, 90), null, new Rect(0, y, width, height));
		}

		private static void Pines(DrawingContext dc, double width, double ground, int count, double low, double high)
		{
			var random = new Random(3);
			var dark = Solid(Rgb(0x17181C));
			for (int i = 0; i < count; i++)
			{
				double x = (i + random.NextDouble()) * width / count, h = low + random.NextDouble() * (high - low), w = h * 0.42;
				for (int layer = 0; layer < 3; layer++)
				{
					double top = ground - h + layer * h * 0.22, half = w * (0.22 + layer * 0.14);
					dc.DrawGeometry(dark, null, Shape(new Point(x, top), new Point(x + half, top + h * 0.42), new Point(x - half, top + h * 0.42)));
				}
				dc.DrawRectangle(dark, null, new Rect(x - w * 0.06, ground - h * 0.2, w * 0.12, h * 0.2));
			}
			dc.DrawRectangle(dark, null, new Rect(0, ground - low * 0.9, width, low * 0.9));
		}

		private static void Snow(DrawingContext dc, double width, double height, int count)
		{
			var random = new Random(9);
			for (int i = 0; i < count; i++)
			{
				double r = 0.8 + random.NextDouble() * 1.8;
				dc.DrawEllipse(Solid(Alpha((byte)random.Next(60, 170), Colors.White)), null, new Point(random.NextDouble() * width, random.NextDouble() * height), r, r);
			}
		}

		private static Geometry Line(Point[] points)
		{
			var g = new StreamGeometry();
			using (var c = g.Open())
			{
				c.BeginFigure(points[0], false, false);
				c.PolyLineTo(points, true, true);
			}
			return g;
		}
	}
}
