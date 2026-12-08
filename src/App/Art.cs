using System;
using System.Collections.Generic;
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
					return Render(325, 311, dc => Divine(dc, false));
				case "Minion/divine-shield-empowered.png":
					return Render(325, 311, dc => Divine(dc, true));
				case "Minion/reborn.png":
					return Render(300, 350, Reborn);
				case "Minion/deathrattle.png":
					return Render(300, 350, dc => Badge(dc, new Point(152, 300), Color.FromRgb(70, 52, 92), "☠"));
				case "Minion/poisonous.png":
					return Render(300, 350, dc => Badge(dc, new Point(62, 176), Color.FromRgb(46, 140, 52), "☣"));
				case "Minion/venomous.png":
					// On the frame's left edge: under the attack gem it was hidden, and purple read as Deathrattle.
					return Render(300, 350, dc => Badge(dc, new Point(62, 176), Color.FromRgb(120, 170, 20), "☣"));
				case "Minion/rally.png":
					return Render(300, 350, dc => Badge(dc, new Point(196, 292), Color.FromRgb(170, 40, 36), "⚔"));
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
			var stone = new LinearGradientBrush(gold ? Color.FromRgb(214, 170, 70) : Color.FromRgb(150, 146, 140), gold ? Color.FromRgb(120, 80, 20) : Color.FromRgb(70, 68, 66), 90);
			dc.DrawGeometry(stone, new Pen(new SolidColorBrush(Color.FromRgb(30, 26, 22)), 5), shield);
		}

		private static void Divine(DrawingContext dc, bool empowered)
		{
			var center = new Point(164, 152);
			Color edge = empowered ? Color.FromArgb(170, 150, 220, 255) : Color.FromArgb(160, 255, 214, 70);
			var glow = new RadialGradientBrush(new GradientStopCollection
			{
				new GradientStop(Color.FromArgb(0, 255, 230, 120), 0.0),
				new GradientStop(Color.FromArgb(0, 255, 230, 120), 0.72),
				new GradientStop(edge, 0.94),
				new GradientStop(Color.FromArgb(0, edge.R, edge.G, edge.B), 1.0)
			});
			dc.DrawEllipse(glow, null, center, 122, 150);
			dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(230, 255, 240, 170)), 3), center, 110, 140);
			if (empowered)
			{
				dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(200, 180, 230, 255)), 2), center, 116, 146);
			}
		}

		private static void Reborn(DrawingContext dc)
		{
			for (int i = 0; i < 4; i++)
			{
				dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)(200 - i * 45), 120, 240, 255)), 4), Portrait, 98 + i * 4, 131 + i * 4);
			}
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
