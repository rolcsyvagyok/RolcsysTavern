using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker;

namespace BGCompanion;

public static class Theme
{
	// The theme's accent (gold in Classic, aqua in Grotto, white in Midnight) and its see-through shades.
	// Shared and not frozen: ApplyLook changes them live and every panel and the settings window follow.
	private static Color accent = Color.FromRgb(242, 179, 61);

	public static Color GoldColor => accent;

	public static Color AccentAlpha(byte a) => Color.FromArgb(a, accent.R, accent.G, accent.B);

	public static readonly SolidColorBrush Gold = new SolidColorBrush(Color.FromRgb(242, 179, 61));

	public static readonly SolidColorBrush GoldSoft = new SolidColorBrush(Color.FromArgb(85, 242, 179, 61));

	public static readonly SolidColorBrush GoldLine = new SolidColorBrush(Color.FromArgb(144, 242, 179, 61));

	public static readonly SolidColorBrush AccentFaint = new SolidColorBrush(Color.FromArgb(40, 242, 179, 61));

	public static readonly SolidColorBrush AccentMid = new SolidColorBrush(Color.FromArgb(60, 242, 179, 61));

	public static readonly SolidColorBrush AccentStrong = new SolidColorBrush(Color.FromArgb(150, 242, 179, 61));

	/// <summary>Text on the accent colour (selected buttons): dark, tinted to the theme.</summary>
	public static readonly SolidColorBrush OnAccent = new SolidColorBrush(Color.FromRgb(20, 16, 8));

	// The settings window's own colours (also per theme).
	public static readonly SolidColorBrush WinBg = new SolidColorBrush(Color.FromRgb(0x14, 0x16, 0x18));

	public static readonly SolidColorBrush WinSide = new SolidColorBrush(Color.FromRgb(0x1A, 0x1D, 0x20));

	public static readonly SolidColorBrush WinCard = new SolidColorBrush(Color.FromRgb(0x20, 0x23, 0x27));

	public static readonly SolidColorBrush WinCardLine = new SolidColorBrush(Color.FromRgb(0x2E, 0x32, 0x37));

	public static readonly SolidColorBrush WinHover = new SolidColorBrush(Color.FromRgb(0x2A, 0x2E, 0x33));

	public static readonly SolidColorBrush WinButton = new SolidColorBrush(Color.FromRgb(0x2C, 0x30, 0x35));

	/// <summary>The accent a little lighter: the main button under the mouse.</summary>
	public static readonly SolidColorBrush AccentHover = new SolidColorBrush(Color.FromRgb(255, 201, 83));

	// The overlay's plain surfaces (battle odds, minion list, pills): the panel colours, always fully opaque.
	public static readonly SolidColorBrush Solid = new SolidColorBrush(Color.FromRgb(27, 30, 33));

	public static readonly SolidColorBrush SolidLit = new SolidColorBrush(Color.FromRgb(50, 54, 58));

	public static readonly SolidColorBrush SolidDark = new SolidColorBrush(Color.FromRgb(21, 23, 26));

	/// <summary>Small buttons on a panel.</summary>
	public static readonly SolidColorBrush SolidButton = new SolidColorBrush(Color.FromArgb(208, 27, 30, 33));

	/// <summary>The theme in use. It also picks the settings window's pictures (Scenery).</summary>
	public static string Current { get; private set; } = "classic";

	/// <summary>Another theme was picked (not raised for opacity or solid/glass).</summary>
	public static event Action ThemeChanged;

	private struct Palette
	{
		public Color Accent, OnAccent, Text, Muted, Line, BodyTop, BodyBottom, Head, Outline, Bg, Side, Card, CardLine, Hover;
		public Color Button;
	}

	private static Palette PaletteFor(string theme)
	{
		switch (theme)
		{
		case "grotto":
			// A wreck on a glowing reef: deep blue-green with one turquoise light.
			return new Palette
			{
				Accent = Color.FromRgb(72, 201, 176), OnAccent = Color.FromRgb(4, 33, 28), Text = Color.FromRgb(227, 238, 240), Muted = Color.FromRgb(138, 163, 168), Line = Color.FromRgb(36, 54, 63),
				BodyTop = Color.FromRgb(22, 38, 46), BodyBottom = Color.FromRgb(13, 24, 30), Head = Color.FromRgb(10, 19, 24), Outline = Color.FromArgb(120, 72, 201, 176),
				Bg = Color.FromRgb(0x10, 0x1B, 0x21), Side = Color.FromRgb(0x0A, 0x13, 0x18), Card = Color.FromArgb(0xF2, 0x10, 0x25, 0x2D), CardLine = Color.FromRgb(0x24, 0x46, 0x50), Hover = Color.FromRgb(0x1C, 0x3A, 0x44),
				Button = Color.FromRgb(0x1B, 0x3C, 0x46)
			};
		case "midnight":
			// A moonlit keep in the mountains: neutral greys, a light grey accent, nothing pure black or pure white.
			return new Palette
			{
				Accent = Color.FromRgb(205, 208, 214), OnAccent = Color.FromRgb(26, 27, 30), Text = Color.FromRgb(232, 233, 236), Muted = Color.FromRgb(148, 151, 158), Line = Color.FromRgb(66, 68, 74),
				BodyTop = Color.FromRgb(46, 47, 51), BodyBottom = Color.FromRgb(34, 35, 38), Head = Color.FromRgb(28, 29, 32), Outline = Color.FromArgb(200, 92, 94, 101),
				Bg = Color.FromRgb(0x23, 0x24, 0x27), Side = Color.FromRgb(0x1C, 0x1D, 0x20), Card = Color.FromArgb(0xF2, 0x2A, 0x2B, 0x30), CardLine = Color.FromRgb(0x45, 0x47, 0x4F), Hover = Color.FromRgb(0x3B, 0x3D, 0x44),
				Button = Color.FromRgb(0x3E, 0x40, 0x48)
			};
		case "crystal":
			// A dark cave with rose crystals.
			return new Palette
			{
				Accent = Color.FromRgb(255, 125, 161), OnAccent = Color.FromRgb(42, 7, 22), Text = Color.FromRgb(246, 238, 243), Muted = Color.FromRgb(172, 166, 194), Line = Color.FromRgb(64, 58, 92),
				BodyTop = Color.FromRgb(30, 33, 60), BodyBottom = Color.FromRgb(15, 18, 36), Head = Color.FromRgb(11, 13, 27), Outline = Color.FromArgb(150, 255, 125, 161),
				Bg = Color.FromRgb(0x0D, 0x12, 0x22), Side = Color.FromRgb(0x09, 0x0C, 0x18), Card = Color.FromArgb(0xF2, 0x15, 0x1A, 0x30), CardLine = Color.FromRgb(0x3A, 0x33, 0x55), Hover = Color.FromRgb(0x2A, 0x28, 0x4A),
				Button = Color.FromRgb(0x2B, 0x2A, 0x4C)
			};
		default:
			// By the fire in Bob's tavern: gold, with warm wood in the settings window.
			return new Palette
			{
				Accent = Color.FromRgb(242, 179, 61), OnAccent = Color.FromRgb(20, 16, 8), Text = Color.FromRgb(237, 239, 244), Muted = Color.FromRgb(154, 163, 167), Line = Color.FromRgb(74, 82, 86),
				BodyTop = Color.FromRgb(40, 44, 48), BodyBottom = Color.FromRgb(27, 30, 33), Head = Color.FromRgb(21, 23, 26), Outline = Color.FromArgb(170, 242, 179, 61),
				Bg = Color.FromRgb(0x16, 0x10, 0x0A), Side = Color.FromRgb(0x12, 0x0C, 0x08), Card = Color.FromArgb(0xF2, 0x22, 0x19, 0x11), CardLine = Color.FromRgb(0x4A, 0x37, 0x20), Hover = Color.FromRgb(0x3A, 0x2A, 0x19),
				Button = Color.FromRgb(0x3D, 0x2D, 0x1B)
			};
		}
	}

	// Overlay look: nearly opaque dark panels (the game behind no longer shows through and muddies the text),
	// a darker header with a gold rule, and a thin gold outline.
	// Shared, not frozen: OverlayLayout changes them live (panel opacity, solid or glass) and every panel follows.
	public static readonly SolidColorBrush Header = new SolidColorBrush(Color.FromArgb(255, 21, 23, 26));

	public static readonly LinearGradientBrush Body = new LinearGradientBrush(Color.FromArgb(250, 40, 44, 48), Color.FromArgb(250, 27, 30, 33), 90.0);

	public static readonly SolidColorBrush Outline = new SolidColorBrush(Color.FromArgb(170, 242, 179, 61));

	/// <summary>
	/// Solid: dark, nearly opaque panels. Glass: lighter, cooler and see-through, with a pale rim.
	/// <paramref name="opacity"/> is how opaque the panel backgrounds are (text is always fully opaque).
	/// </summary>
	/// <summary>Changes a shared brush's colour (skipped if something has locked it, instead of failing).</summary>
	private static void Set(SolidColorBrush brush, string name, Color color)
	{
		if (!brush.IsFrozen)
		{
			brush.Color = color;
		}
		else if (warnedLocked.Add(name))
		{
			Log.Core.Warn("theme: the shared colour '" + name + "' is locked (used in a template?), it keeps its old colour");
		}
	}

	private static readonly System.Collections.Generic.HashSet<string> warnedLocked = new System.Collections.Generic.HashSet<string>();

	public static void ApplyLook(bool glass, double opacity, string theme = "classic")
	{
		var p = PaletteFor(theme);
		accent = p.Accent;
		Set(Gold, "Gold", p.Accent);
		Set(OnAccent, "OnAccent", p.OnAccent);
		Set(GoldSoft, "GoldSoft", AccentAlpha(85));
		Set(GoldLine, "GoldLine", AccentAlpha(144));
		Set(AccentFaint, "AccentFaint", AccentAlpha(40));
		Set(AccentMid, "AccentMid", AccentAlpha(60));
		Set(AccentStrong, "AccentStrong", AccentAlpha(150));
		Set(RowHover, "RowHover", AccentAlpha(56));
		Set(Text, "Text", p.Text);
		Set(Muted, "Muted", p.Muted);
		Set(Line, "Line", p.Line);
		Set(WinBg, "WinBg", p.Bg);
		Set(WinSide, "WinSide", p.Side);
		Set(WinCard, "WinCard", p.Card);
		Set(WinCardLine, "WinCardLine", p.CardLine);
		Set(WinHover, "WinHover", p.Hover);
		Set(WinButton, "WinButton", p.Button);
		byte a = (byte)Math.Round(255 * opacity);
		Color Lift(Color c, int by) => Color.FromRgb((byte)Math.Min(255, c.R + by), (byte)Math.Min(255, c.G + by), (byte)Math.Min(255, c.B + by));
		Set(AccentHover, "AccentHover", Lift(p.Accent, 22));
		Set(Solid, "Solid", p.BodyBottom);
		Set(SolidLit, "SolidLit", Lift(p.BodyTop, 10));
		Set(SolidDark, "SolidDark", p.Head);
		Set(SolidButton, "SolidButton", Color.FromArgb(208, p.BodyBottom.R, p.BodyBottom.G, p.BodyBottom.B));
		if (glass)
		{
			// Glass: the theme's colours a little lighter and see-through, with a pale rim.
			byte ga = (byte)Math.Round(255 * Math.Min(opacity, 0.82));
			var top = Lift(p.BodyTop, 12);
			var bottom = Lift(p.BodyBottom, 4);
			if (!Body.IsFrozen) Body.GradientStops[0].Color = Color.FromArgb(ga, top.R, top.G, top.B);
			if (!Body.IsFrozen) Body.GradientStops[1].Color = Color.FromArgb(ga, bottom.R, bottom.G, bottom.B);
			Set(Header, "Header", Color.FromArgb((byte)Math.Min(255, ga + 30), p.Head.R, p.Head.G, p.Head.B));
			Set(Outline, "Outline", Color.FromArgb(150, 200, 215, 235));
		}
		else
		{
			if (!Body.IsFrozen) Body.GradientStops[0].Color = Color.FromArgb(a, p.BodyTop.R, p.BodyTop.G, p.BodyTop.B);
			if (!Body.IsFrozen) Body.GradientStops[1].Color = Color.FromArgb(a, p.BodyBottom.R, p.BodyBottom.G, p.BodyBottom.B);
			Set(Header, "Header", Color.FromArgb((byte)Math.Min(255, a + 5), p.Head.R, p.Head.G, p.Head.B));
			Set(Outline, "Outline", p.Outline);
		}
		if (Current != (theme ?? "classic"))
		{
			Current = theme ?? "classic";
			ThemeChanged?.Invoke();
		}
	}

	/// <summary>Panel background for code that builds its own frame (same as <see cref="Body"/>).</summary>
	public static Brush PanelBackground => Body;

	public static readonly SolidColorBrush Line = new SolidColorBrush(Color.FromRgb(74, 82, 86));

	public static readonly Brush Row = Frozen(Color.FromArgb(112, 0, 0, 0));

	public static readonly SolidColorBrush RowHover = new SolidColorBrush(Color.FromArgb(56, 242, 179, 61));

	public static readonly SolidColorBrush Text = new SolidColorBrush(Color.FromRgb(237, 239, 244));

	public static readonly SolidColorBrush Muted = new SolidColorBrush(Color.FromRgb(154, 163, 167));

	public static readonly Brush Win = Frozen(Color.FromRgb(109, 235, 108));

	public static readonly Brush Loss = Frozen(Color.FromRgb(236, 105, 105));

	public static readonly Brush Up = Frozen(Color.FromRgb(139, 210, 134));

	public static readonly FontFamily Ui = new FontFamily("Segoe UI");

	public const double PanelWidth = 260.0;

	public const double Cut = 9.0;

	public static readonly FontFamily TitleFont = RolcsysBGHelper.App.Fonts.Title;

	public static readonly FontFamily GlyphFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets, Segoe UI Symbol, Segoe UI");

	public static PointCollection Hex(double w, double h, double inset = 0.0)
	{
		return new PointCollection
		{
			new Point(w / 2.0, inset),
			new Point(w - inset, h / 4.0 + inset / 2.0),
			new Point(w - inset, h * 3.0 / 4.0 - inset / 2.0),
			new Point(w / 2.0, h - inset),
			new Point(inset, h * 3.0 / 4.0 - inset / 2.0),
			new Point(inset, h / 4.0 + inset / 2.0)
		};
	}

	public static double HexHeight(double width)
	{
		return width * 2.0 / Math.Sqrt(3.0);
	}

	public static Geometry Chamfer(double w, double h, double cut = 9.0)
	{
		cut = Math.Min(cut, Math.Min(w, h) / 2.0);
		PathFigure pathFigure = new PathFigure
		{
			StartPoint = new Point(cut, 0.0),
			IsClosed = true,
			IsFilled = true
		};
		Point[] array = new Point[7]
		{
			new Point(w - cut, 0.0),
			new Point(w, cut),
			new Point(w, h - cut),
			new Point(w - cut, h),
			new Point(cut, h),
			new Point(0.0, h - cut),
			new Point(0.0, cut)
		};
		foreach (Point point in array)
		{
			pathFigure.Segments.Add(new LineSegment(point, isStroked: true));
		}
		PathGeometry pathGeometry = new PathGeometry();
		pathGeometry.Figures.Add(pathFigure);
		pathGeometry.Freeze();
		return pathGeometry;
	}

	public static Grid HexBadge(string text, Brush fill, double width, Brush rim = null, bool glow = false, double fontSize = 0.0, Brush textBrush = null, bool hearthstoneFont = true)
	{
		double num = HexHeight(width);
		Grid grid = new Grid
		{
			Width = width,
			Height = num
		};
		grid.Children.Add(new Polygon
		{
			Points = Hex(width, num, 0.8),
			Fill = fill
		});
		Polygon polygon = new Polygon
		{
			Points = Hex(width, num, 0.8),
			Stroke = (rim ?? Frozen(Color.FromArgb(192, 230, 220, 228))),
			StrokeThickness = 1.3,
			StrokeLineJoin = PenLineJoin.Round
		};
		if (glow)
		{
			polygon.Effect = new DropShadowEffect
			{
				Color = GoldColor,
				BlurRadius = 9.0,
				ShadowDepth = 0.0,
				Opacity = 0.9
			};
		}
		grid.Children.Add(polygon);
		if (!string.IsNullOrEmpty(text))
		{
			double size = ((fontSize > 0.0) ? fontSize : (width * 0.5));
			grid.Children.Add(hearthstoneFont ? CenteredText(text, TitleFont, size, textBrush ?? Brushes.White, outline: true) : CenteredText(text, GlyphFont, size, textBrush ?? Brushes.White, outline: false));
		}
		return grid;
	}

	public static FrameworkElement CenteredText(string text, FontFamily family, double size, Brush fill, bool outline, FontWeight? weight = null, double outlineWidth = 0.0)
	{
		try
		{
			Typeface typeface = new Typeface(family, FontStyles.Normal, weight ?? FontWeights.Normal, FontStretches.Normal);
			Geometry geometry = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, fill).BuildGeometry(new Point(0.0, 0.0));
			Rect bounds = geometry.Bounds;
			if (bounds.IsEmpty)
			{
				throw new InvalidOperationException("no glyphs");
			}
			geometry.Transform = new TranslateTransform(0.0 - bounds.X, 0.0 - bounds.Y);
			Grid grid = new Grid
			{
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				IsHitTestVisible = false
			};
			if (outline)
			{
				grid.Children.Add(new Path
				{
					Data = geometry,
					Stroke = Brushes.Black,
					StrokeThickness = ((outlineWidth > 0.0) ? outlineWidth : Math.Max(1.2, size * 0.16)),
					StrokeLineJoin = PenLineJoin.Round,
					Stretch = Stretch.None
				});
			}
			grid.Children.Add(new Path
			{
				Data = geometry,
				Fill = fill,
				Stretch = Stretch.None
			});
			return grid;
		}
		catch
		{
			return new TextBlock
			{
				Text = text,
				FontSize = size,
				Foreground = fill,
				FontFamily = family,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
		}
	}

	public static Grid HexButton(string glyph, double width, Action click, bool iconFont = true)
	{
		Grid grid = HexBadge(glyph, SolidButton, width, Line, glow: false, width * 0.42, Text, !iconFont);
		grid.Cursor = Cursors.Hand;
		Polygon outline = (Polygon)grid.Children[1];
		grid.MouseEnter += delegate
		{
			outline.Stroke = Gold;
			outline.Effect = new DropShadowEffect
			{
				Color = GoldColor,
				BlurRadius = 8.0,
				ShadowDepth = 0.0,
				Opacity = 0.9
			};
		};
		grid.MouseLeave += delegate
		{
			outline.Stroke = Line;
			outline.Effect = null;
		};
		grid.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			e.Handled = true;
		};
		grid.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
		{
			click();
			e.Handled = true;
		};
		return grid;
	}

	public static Border LabelButton(FrameworkElement icon, string text, Action click)
	{
		TextBlock label = new TextBlock
		{
			Text = text,
			FontFamily = Ui,
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold,
			Foreground = Text,
			VerticalAlignment = VerticalAlignment.Center
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		icon.VerticalAlignment = VerticalAlignment.Center;
		icon.Margin = new Thickness(0.0, 0.0, 5.0, 0.0);
		stackPanel.Children.Add(icon);
		stackPanel.Children.Add(label);
		Border button = new Border
		{
			Child = stackPanel,
			Background = SolidButton,
			BorderBrush = Line,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(2.0),
			Padding = new Thickness(6.0, 2.0, 7.0, 3.0),
			Cursor = Cursors.Hand
		};
		button.MouseEnter += delegate
		{
			button.BorderBrush = Gold;
			label.Foreground = Gold;
			button.Effect = new DropShadowEffect
			{
				Color = GoldColor,
				BlurRadius = 8.0,
				ShadowDepth = 0.0,
				Opacity = 0.7
			};
		};
		button.MouseLeave += delegate
		{
			button.BorderBrush = Line;
			label.Foreground = Text;
			button.Effect = null;
		};
		button.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			e.Handled = true;
		};
		button.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
		{
			click();
			e.Handled = true;
		};
		return button;
	}

	public static FrameworkElement BarChartIcon(double size)
	{
		Canvas canvas = new Canvas
		{
			Width = size,
			Height = size
		};
		double num = size * 0.24;
		double num2 = (size - 3.0 * num) / 2.0;
		double[] array = new double[3] { 0.45, 0.72, 1.0 };
		for (int i = 0; i < 3; i++)
		{
			Rectangle rectangle = new Rectangle
			{
				Width = num,
				Height = size * array[i],
				Fill = Gold,
				RadiusX = 0.5,
				RadiusY = 0.5
			};
			Canvas.SetLeft(rectangle, (double)i * (num + num2));
			Canvas.SetTop(rectangle, size - rectangle.Height);
			canvas.Children.Add(rectangle);
		}
		return canvas;
	}

	public static Brush PlaceFill(int place, bool duos)
	{
		uint[] array = new uint[8] { 1941066u, 5020202u, 8164898u, 11046940u, 12087838u, 11358752u, 9974820u, 8003366u };
		if (place <= 0)
		{
			return Frozen(Color.FromArgb(208, 85, 85, 85));
		}
		int num = (duos ? (new int[4] { 0, 2, 5, 7 })[Math.Min(place, 4) - 1] : (Math.Min(place, 8) - 1));
		uint num2 = array[num];
		return Frozen(Color.FromArgb(224, (byte)(num2 >> 16), (byte)(num2 >> 8), (byte)num2));
	}

	public static Brush TierFill(int tier)
	{
		Color startColor;
		Color endColor;
		switch (tier)
		{
		case 1:
			startColor = Color.FromRgb(64, 138, 191);
			endColor = Color.FromRgb(46, 82, 110);
			break;
		case 2:
			startColor = Color.FromRgb(107, 160, 54);
			endColor = Color.FromRgb(70, 104, 42);
			break;
		case 3:
			startColor = Color.FromRgb(146, 160, 54);
			endColor = Color.FromRgb(96, 108, 44);
			break;
		case 4:
			startColor = Color.FromRgb(176, 132, 54);
			endColor = Color.FromRgb(112, 84, 44);
			break;
		case 5:
			startColor = Color.FromRgb(176, 72, 54);
			endColor = Color.FromRgb(112, 52, 44);
			break;
		default:
			startColor = Color.FromRgb(112, 112, 112);
			endColor = Color.FromRgb(64, 64, 64);
			break;
		}
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush(startColor, endColor, 90.0);
		linearGradientBrush.Freeze();
		return linearGradientBrush;
	}

	public static FrameworkElement Frame(string title, UIElement body, out FrameworkElement header, UIElement headerRight = null, double width = double.NaN)
	{
		//IL_00c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e4: Expected O, but got Unknown
		//IL_00e5: Expected O, but got Unknown
		Grid grid = new Grid
		{
			Height = 30.0
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		FrameworkElement frameworkElement = Emblem(16.0);
		frameworkElement.Margin = new Thickness(9.0, 0.0, 6.0, 0.0);
		frameworkElement.VerticalAlignment = VerticalAlignment.Center;
		grid.Children.Add(frameworkElement);
		HearthstoneTextBlock val = new HearthstoneTextBlock
		{
			Text = title,
			FontSize = 14.0
		};
		((FrameworkElement)val).VerticalAlignment = VerticalAlignment.Center;
		HearthstoneTextBlock element = val;
		Grid.SetColumn((UIElement)(object)element, 1);
		grid.Children.Add((UIElement)(object)element);
		if (headerRight != null)
		{
			if (headerRight is FrameworkElement frameworkElement2)
			{
				frameworkElement2.VerticalAlignment = VerticalAlignment.Center;
				frameworkElement2.Margin = new Thickness(0.0, 0.0, 7.0, 0.0);
			}
			Grid.SetColumn(headerRight, 2);
			grid.Children.Add(headerRight);
		}
		Border element2 = (Border)(header = new Border
		{
			Child = grid,
			Background = Header,
			BorderBrush = GoldLine,
			BorderThickness = new Thickness(0.0, 0.0, 0.0, 1.0),
			Cursor = Cursors.SizeAll
		});
		Grid shell = Shell(new StackPanel
		{
			Children = 
			{
				(UIElement)element2,
				body
			}
		}, width);
		// The theme's little picture stands on the panel's top edge, outside it, so it is never behind text.
		shell.Children.Add(RolcsysBGHelper.App.Scenery.Ornament());
		return shell;
	}

	public static Grid Shell(UIElement content, double width = double.NaN, Brush background = null)
	{
		Border holder = new Border
		{
			Child = content,
			Padding = new Thickness(1.0),
			Background = (background ?? Body)
		};
		Path outline = new Path
		{
			Stroke = Outline,
			StrokeThickness = 1.0,
			IsHitTestVisible = false
		};
		Canvas canvas = new Canvas
		{
			IsHitTestVisible = false
		};
		canvas.Children.Add(outline);
		Grid grid = new Grid
		{
			Width = width,
			Effect = new DropShadowEffect
			{
				Color = Colors.Black,
				BlurRadius = 16.0,
				ShadowDepth = 2.0,
				Direction = 270.0,
				Opacity = 0.75
			}
		};
		grid.Children.Add(holder);
		grid.Children.Add(canvas);
		grid.SizeChanged += delegate
		{
			double actualWidth = grid.ActualWidth;
			double actualHeight = grid.ActualHeight;
			if (!(actualWidth <= 0.0) && !(actualHeight <= 0.0))
			{
				holder.Clip = Chamfer(actualWidth, actualHeight);
				outline.Data = Chamfer(actualWidth - 1.0, actualHeight - 1.0);
				Canvas.SetLeft(outline, 0.5);
				Canvas.SetTop(outline, 0.5);
			}
		};
		return grid;
	}

	public static FrameworkElement Emblem(double width)
	{
		double num = HexHeight(width);
		Grid obj = new Grid
		{
			Width = width,
			Height = num,
			Children = { (UIElement)new Polygon
			{
				Points = Hex(width, num, 0.8),
				Stroke = Gold,
				StrokeThickness = 1.5,
				StrokeLineJoin = PenLineJoin.Round,
				Fill = AccentMid
			} }
		};
		double num2 = width * 0.42;
		double num3 = HexHeight(num2);
		obj.Children.Add(new Polygon
		{
			Points = Hex(num2, num3),
			Fill = Gold,
			Width = num2,
			Height = num3,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		});
		obj.Effect = new DropShadowEffect
		{
			Color = GoldColor,
			BlurRadius = 6.0,
			ShadowDepth = 0.0,
			Opacity = 0.6
		};
		return obj;
	}

	public static FrameworkElement HexPip(bool on, double width)
	{
		double num = HexHeight(width);
		Polygon polygon = new Polygon
		{
			Points = Hex(width, num, 0.5),
			Fill = (on ? Gold : Frozen(Color.FromArgb(64, byte.MaxValue, byte.MaxValue, byte.MaxValue))),
			Stroke = (on ? Frozen(Color.FromRgb(byte.MaxValue, 226, 154)) : Frozen(Color.FromArgb(128, byte.MaxValue, byte.MaxValue, byte.MaxValue))),
			StrokeThickness = 0.8,
			Width = width,
			Height = num
		};
		if (on)
		{
			polygon.Effect = new DropShadowEffect
			{
				Color = GoldColor,
				BlurRadius = 5.0,
				ShadowDepth = 0.0,
				Opacity = 0.8
			};
		}
		return polygon;
	}

	public static TextBlock Label(string text, double size = 12.0, Brush brush = null, bool bold = false)
	{
		return new TextBlock
		{
			Text = text,
			FontFamily = Ui,
			FontSize = size,
			Foreground = (brush ?? Text),
			FontWeight = (bold ? FontWeights.SemiBold : FontWeights.Normal)
		};
	}

	public static TextBlock SectionLabel(string text)
	{
		return new TextBlock
		{
			Text = text,
			FontFamily = Ui,
			FontSize = 10.0,
			FontWeight = FontWeights.Bold,
			Foreground = Muted,
			Margin = new Thickness(8.0, 8.0, 8.0, 3.0)
		};
	}

	public static Brush FrozenGradient(Color top, Color bottom)
	{
		var b = new LinearGradientBrush(top, bottom, 90.0);
		b.Freeze();
		return b;
	}

	public static Brush Frozen(Color c)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(c);
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
}
