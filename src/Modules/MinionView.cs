using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Resources;
using System.Windows.Shapes;

namespace BGCompanion;

public static class MinionView
{
	private static readonly Dictionary<string, ImageSource> images = new Dictionary<string, ImageSource>();

	private static readonly Brush StatWhite = Frozen(Colors.White);

	private static readonly Brush StatGreen = Frozen(Color.FromRgb(42, 224, 42));

	private static readonly Brush StatRed = Frozen(Color.FromRgb(240, 64, 64));

	private static readonly Brush ArtBacking = Frozen(Color.FromRgb(28, 24, 22));

	/// <summary>Height of a minion made with <see cref="Create"/> for a given width.</summary>
	public static double HeightFor(double width) => width * 296.0 / 216.0;

	private static readonly Dictionary<string, ImageSource> art = new Dictionary<string, ImageSource>();

	private static string dataUris;

	public static FrameworkElement Create(BoardMinion m, double width)
	{
		Canvas canvas = new Canvas
		{
			Width = 256.0,
			Height = 256.0
		};
		if (m.Taunt)
		{
			Layer(canvas, m.Golden ? "Minion/taunt_premium.png" : "Minion/taunt.png");
		}
		// The art a bit larger than the oval, so the creature fills it (the square pictures have empty corners);
		// a dark backing behind it in case the picture is still loading.
		var backing = new System.Windows.Shapes.Ellipse { Width = 174.0, Height = 240.0, Fill = ArtBacking };
		Canvas.SetLeft(backing, 41.0);
		Canvas.SetTop(backing, 8.0);
		canvas.Children.Add(backing);
		Image image = new Image
		{
			Width = 284.0,
			Height = 284.0,
			Source = ArtCache.Art(m.NormalId ?? m.CardId) ?? Art(m.NormalId ?? m.CardId),
			Clip = new EllipseGeometry(new Point(142.0, 142.0), 87.0, 120.0),
			Stretch = Stretch.UniformToFill
		};
		Canvas.SetLeft(image, -14.0);
		Canvas.SetTop(image, -6.0);
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		canvas.Children.Add(image);
		if (m.Stealth)
		{
			Layer(canvas, "Minion/stealth.png");
		}
		Layer(canvas, m.Golden ? "Minion/border_premium.png" : "Minion/border.png");
		if (m.Reborn)
		{
			Layer(canvas, "Minion/reborn.png");
		}
		if (m.Windfury)
		{
			Layer(canvas, "Minion/windfury.png");
		}
		if (m.Deathrattle)
		{
			// the Venomous vial / Poisonous drop takes the bottom middle
			Layer(canvas, (m.Venomous || m.Poisonous) ? "Minion/deathrattle-side.png" : "Minion/deathrattle.png");
		}
		if (m.Rally)
		{
			Layer(canvas, "Minion/rally.png");
		}
		if (m.Resilient)
		{
			Layer(canvas, "Minion/resilient.png");
		}
		if (m.Poisonous)
		{
			Layer(canvas, "Minion/poisonous.png");
		}
		if (m.Venomous)
		{
			Layer(canvas, "Minion/venomous.png");
		}
		Layer(canvas, m.Golden ? "Minion/stats_premium.png" : "Minion/stats.png");
		if (m.DivineShield > 0)
		{
			Layer(canvas, (m.DivineShield > 1) ? "Minion/divine-shield-empowered.png" : "Minion/divine-shield.png", -36.0, -24.0, 325.0, 311.0);
		}
		canvas.Children.Add(Stat(m.Attack, m.BaseAttack, 70.0, 212.0));
		canvas.Children.Add(Stat(m.Health, m.BaseHealth, 182.0, 214.0));
		if (m.Tier >= 1 && m.Tier <= 7)
		{
			Image image2 = new Image
			{
				Width = 81.0,
				Height = 81.0,
				Source = Load($"tier-{m.Tier}.png")
			};
			RenderOptions.SetBitmapScalingMode(image2, BitmapScalingMode.HighQuality);
			Canvas.SetLeft(image2, 87.0);
			Canvas.SetTop(image2, -37.0);
			canvas.Children.Add(image2);
		}
		if (m.Gifts != null && m.Gifts.Count > 0)
		{
			Polygon element = new Polygon
			{
				Points = Theme.Hex(52.0, Theme.HexHeight(52.0), 1.0),
				Fill = new RadialGradientBrush(Color.FromRgb(240, 208, byte.MaxValue), Color.FromRgb(138, 60, 200)),
				Stroke = Brushes.White,
				StrokeThickness = 3.0,
				Effect = new DropShadowEffect
				{
					Color = Color.FromRgb(176, 76, byte.MaxValue),
					BlurRadius = 14.0,
					ShadowDepth = 0.0,
					Opacity = 1.0
				}
			};
			Canvas.SetLeft(element, 190.0);
			Canvas.SetTop(element, 40.0);
			canvas.Children.Add(element);
		}
		// Only the minion itself (tier badge to stat gems), without the empty sides of the 256 square, so
		// "width" is the minion's real size and neighbours sit close without overlapping.
		canvas.Margin = new Thickness(-20.0, 40.0, -20.0, -4.0);
		Grid grid = new Grid
		{
			Width = 216.0,
			Height = 296.0
		};
		grid.Children.Add(canvas);
		return new Viewbox
		{
			Width = width,
			Child = grid,
			Stretch = Stretch.Uniform,
			ToolTip = string.Concat(m.Golden ? "Golden " : "", m.Name, $"  {m.Attack}/{m.Health}", string.Concat((m.Gifts ?? new List<DarkGift>()).Select((DarkGift g) => "\nDark Gift: " + g.Name + (string.IsNullOrWhiteSpace(g.Text) ? "" : (" (" + g.Text + ")")))))
		};
	}

	public static FrameworkElement Board(IEnumerable<BoardMinion> board, double minionWidth)
	{
		WrapPanel wrapPanel = new WrapPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0)
		};
		foreach (BoardMinion item in board)
		{
			FrameworkElement frameworkElement = Create(item, minionWidth);
			frameworkElement.Margin = new Thickness(minionWidth * 0.04, 0.0, minionWidth * 0.04, 2.0);
			wrapPanel.Children.Add(frameworkElement);
		}
		return wrapPanel;
	}

	private static void Layer(Canvas canvas, string file, double left = -24.0, double top = -36.0, double width = 300.0, double height = 350.0)
	{
		ImageSource imageSource = Load(file);
		if (imageSource != null)
		{
			Image image = new Image
			{
				Source = imageSource,
				Width = width,
				Height = height
			};
			RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
			Canvas.SetLeft(image, left);
			Canvas.SetTop(image, top);
			canvas.Children.Add(image);
		}
	}

	private static UIElement Stat(int value, int baseValue, double centerX, double centerY)
	{
		Brush fill = ((baseValue > 0 && value > baseValue) ? StatGreen : ((baseValue > 0 && value < baseValue) ? StatRed : StatWhite));
		string text = StatText(value);
		FrameworkElement frameworkElement = Theme.CenteredText(text, Theme.TitleFont, 54.0, fill, outline: true, null, 8.0);
		double num = ((text.Length >= 4) ? 0.6 : ((text.Length == 3) ? 0.76 : 1.0));
		if (num < 1.0)
		{
			frameworkElement.RenderTransform = new ScaleTransform(num, 1.0);
			frameworkElement.RenderTransformOrigin = new Point(0.5, 0.5);
		}
		Grid obj = new Grid
		{
			Width = 120.0,
			Height = 80.0,
			Children = { (UIElement)frameworkElement }
		};
		Canvas.SetLeft(obj, centerX - 60.0);
		Canvas.SetTop(obj, centerY - 40.0);
		return obj;
	}

	internal static string StatText(int n)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		int num = Math.Abs(n);
		if (num < 1000)
		{
			return n.ToString(invariantCulture);
		}
		if (num < 10000)
		{
			return ((double)n / 1000.0).ToString("0.#", invariantCulture) + "k";
		}
		if (num < 1000000)
		{
			return Math.Round((double)n / 1000.0).ToString("0", invariantCulture) + "k";
		}
		return ((double)n / 1000000.0).ToString("0.#", invariantCulture) + "M";
	}

	internal static ImageSource Load(string file)
	{
		if (images.TryGetValue(file, out var value))
		{
			return value;
		}
		ImageSource imageSource = RolcsysBGHelper.App.Art.Get(file);
		images[file] = imageSource;
		return imageSource;
	}

	private static ImageSource Art(string cardId)
	{
		if (string.IsNullOrEmpty(cardId))
		{
			return null;
		}
		if (art.TryGetValue(cardId, out var value))
		{
			return value;
		}
		ImageSource imageSource = null;
		try
		{
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.UriSource = new Uri("https://art.hearthstonejson.com/v1/256x/" + cardId + ".jpg");
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.EndInit();
			imageSource = bitmapImage;
		}
		catch (Exception ex)
		{
			Log.Core.Debug("no art for " + cardId + ": " + ex.Message);
		}
		art[cardId] = imageSource;
		return imageSource;
	}

	public static string DataUrisJson()
	{
		if (dataUris != null)
		{
			return dataUris;
		}
		Dictionary<string, string> dictionary = new Dictionary<string, string>
		{
			{ "border", "Minion/border.png" },
			{ "borderGold", "Minion/border_premium.png" },
			{ "stats", "Minion/stats.png" },
			{ "statsGold", "Minion/stats_premium.png" },
			{ "taunt", "Minion/taunt.png" },
			{ "tauntGold", "Minion/taunt_premium.png" },
			{ "divine", "Minion/divine-shield.png" },
			{ "divineEmpowered", "Minion/divine-shield-empowered.png" },
			{ "reborn", "Minion/reborn.png" },
			{ "deathrattle", "Minion/deathrattle.png" },
			{ "deathrattleSide", "Minion/deathrattle-side.png" },
			{ "poisonous", "Minion/poisonous.png" },
			{ "venomous", "Minion/venomous.png" },
			{ "rally", "Minion/rally.png" },
			{ "windfury", "Minion/windfury.png" },
			{ "stealth", "Minion/stealth.png" },
			{ "resilient", "Minion/resilient.png" }
		};
		for (int i = 1; i <= 7; i++)
		{
			dictionary["tier" + i] = $"tier-{i}.png";
		}
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, string> item in dictionary)
		{
			try
			{
				BitmapSource source = RolcsysBGHelper.App.Art.Get(item.Value);
				if (source != null)
				{
					// the drawn pictures are twice their layout size: 0.5 gives the old 0.5/0.6-scaled size
					double num = (item.Key.StartsWith("tier") ? 0.6 : 0.5) / 2.0 * (source.PixelWidth / source.Width * 96.0 / source.DpiX);
					TransformedBitmap source2 = new TransformedBitmap(source, new ScaleTransform(num, num));
					PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder();
					pngBitmapEncoder.Frames.Add(BitmapFrame.Create(source2));
					using MemoryStream memoryStream = new MemoryStream();
					pngBitmapEncoder.Save(memoryStream);
					list.Add(Json.Str(item.Key) + ":" + Json.Str("data:image/png;base64," + Convert.ToBase64String(memoryStream.ToArray())));
				}
			}
			catch (Exception ex)
			{
				Log.Core.Debug("stats page: no " + item.Value + ": " + ex.Message);
			}
		}
		try
		{
			StreamResourceInfo resourceStream2 = Application.GetResourceStream(new Uri(RolcsysBGHelper.App.Fonts.ChunkFiveResource));
			if (resourceStream2 != null)
			{
				using Stream stream = resourceStream2.Stream;
				using MemoryStream memoryStream2 = new MemoryStream();
				stream.CopyTo(memoryStream2);
				list.Add(Json.Str("font") + ":" + Json.Str("data:font/ttf;base64," + Convert.ToBase64String(memoryStream2.ToArray())));
			}
		}
		catch (Exception ex2)
		{
			Log.Core.Debug("stats page: no title font: " + ex2.Message);
		}
		dataUris = "{" + string.Join(",", list) + "}";
		Log.Core.Debug($"stats page: {list.Count} minion pictures embedded ({dataUris.Length / 1024} KB)");
		return dataUris;
	}

	private static Brush Frozen(Color c)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(c);
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
}
