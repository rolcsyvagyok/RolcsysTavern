// Stand-ins for the small HDT helpers the overlay code uses: the overlay canvas, the settings folder,
// XML settings files, "clickable on the overlay" flags and the outlined Hearthstone-style text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Xml.Serialization;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Windows;

namespace Hearthstone_Deck_Tracker.API
{
	public static class Core
	{
		public static OverlayWindow OverlayWindow { get; internal set; }

		public static Canvas OverlayCanvas => OverlayWindow?.Canvas;

		public static GameV2 Game { get; } = new GameV2();
	}
}

namespace Hearthstone_Deck_Tracker
{
	public static class Config
	{
		// An explicit static constructor: the paths are worked out on first use, not earlier, so --selfcheck can set
		// TAVERN_DATA first.
		static Config()
		{
		}

		/// <summary>The app's own data folder (%AppData%\RolcsysTavern): settings, logs, match history, stats.
		/// TAVERN_DATA points it elsewhere (the --selfcheck run, so it never touches real data).</summary>
		public static string AppDataPath { get; } = Environment.GetEnvironmentVariable("TAVERN_DATA")
			?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RolcsysTavern");

		/// <summary>Where the HDT plugin kept its data. Only read once, to bring old data over.</summary>
		public static string OldPluginPath { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HearthstoneDeckTracker");

		/// <summary>Copies the plugin's settings and history into the app's folder the first time the app runs.</summary>
		public static void MigrateOldData()
		{
			try
			{
				string old = Path.Combine(OldPluginPath, "BGCompanion");
				if (Directory.Exists(AppDataPath) || !Directory.Exists(old))
				{
					Directory.CreateDirectory(AppDataPath);
					return;
				}
				foreach (string file in Directory.GetFiles(old, "*", SearchOption.AllDirectories))
				{
					string target = Path.Combine(AppDataPath, file.Substring(old.Length).TrimStart('\\', '/'));
					Directory.CreateDirectory(Path.GetDirectoryName(target));
					File.Copy(file, target, false);
				}
			}
			catch
			{
			}
		}
	}

	public static class XmlManager<T>
	{
		public static T Load(string path)
		{
			using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			return (T)new XmlSerializer(typeof(T)).Deserialize(stream);
		}

		public static void Save(string path, object obj) => SafeFile.Write(path, stream => new XmlSerializer(typeof(T)).Serialize(stream, obj));
	}

	/// <summary>
	/// Writes a file through a .tmp copy that then replaces it, so a crash or a killed app mid-write never leaves a
	/// cut-off file (the old one stays whole).
	/// </summary>
	public static class SafeFile
	{
		public static void Write(string path, System.Action<Stream> write)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string tmp = path + ".tmp";
			using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write))
			{
				write(stream);
			}
			if (File.Exists(path))
			{
				File.Replace(tmp, path, null);
			}
			else
			{
				File.Move(tmp, path);
			}
		}

		/// <summary>Like File.WriteAllText (UTF-8 without a BOM).</summary>
		public static void WriteAllText(string path, string text) => Write(path, stream =>
		{
			byte[] bytes = new System.Text.UTF8Encoding(false).GetBytes(text);
			stream.Write(bytes, 0, bytes.Length);
		});
	}

	/// <summary>Hearthstone-style outlined text (Belwe when available).</summary>
	public class HearthstoneTextBlock : OutlinedTextBlock
	{
		public HearthstoneTextBlock()
		{
			FontFamily = RolcsysBGHelper.App.Fonts.Belwe;
			Fill = Brushes.White;
			Stroke = Brushes.Black;
			StrokeThickness = 2.0;
			FontSize = 14.0;
		}
	}

	/// <summary>Text drawn with an outline, like the text on Hearthstone cards.</summary>
	public class OutlinedTextBlock : FrameworkElement
	{
		public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OutlinedTextBlock)d).Invalidate()));

		public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

		public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

		public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OutlinedTextBlock)d).Invalidate()));

		public static readonly DependencyProperty FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner(typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(SystemFonts.MessageFontFamily, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OutlinedTextBlock)d).Invalidate()));

		public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OutlinedTextBlock)d).Invalidate()));

		public static readonly DependencyProperty FontWeightProperty = TextElement.FontWeightProperty.AddOwner(typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(FontWeights.Normal, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OutlinedTextBlock)d).Invalidate()));

		public static readonly DependencyProperty FontStyleProperty = TextElement.FontStyleProperty.AddOwner(typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(FontStyles.Normal, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OutlinedTextBlock)d).Invalidate()));

		public static readonly DependencyProperty FontStretchProperty = TextElement.FontStretchProperty.AddOwner(typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(FontStretches.Normal, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OutlinedTextBlock)d).Invalidate()));

		public static readonly DependencyProperty TextAlignmentProperty = DependencyProperty.Register(nameof(TextAlignment), typeof(TextAlignment), typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(TextAlignment.Left, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OutlinedTextBlock)d).Invalidate()));

		public static readonly DependencyProperty TextWrappingProperty = DependencyProperty.Register(nameof(TextWrapping), typeof(TextWrapping), typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(TextWrapping.NoWrap, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OutlinedTextBlock)d).Invalidate()));

		public static readonly DependencyProperty TextTrimmingProperty = DependencyProperty.Register(nameof(TextTrimming), typeof(TextTrimming), typeof(OutlinedTextBlock),
			new FrameworkPropertyMetadata(TextTrimming.None, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((OutlinedTextBlock)d).Invalidate()));

		private FormattedText formatted;

		private Geometry geometry;

		public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

		public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }

		public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

		public double StrokeThickness { get => (double)GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }

		public FontFamily FontFamily { get => (FontFamily)GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

		public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }

		public FontWeight FontWeight { get => (FontWeight)GetValue(FontWeightProperty); set => SetValue(FontWeightProperty, value); }

		public FontStyle FontStyle { get => (FontStyle)GetValue(FontStyleProperty); set => SetValue(FontStyleProperty, value); }

		public FontStretch FontStretch { get => (FontStretch)GetValue(FontStretchProperty); set => SetValue(FontStretchProperty, value); }

		public TextAlignment TextAlignment { get => (TextAlignment)GetValue(TextAlignmentProperty); set => SetValue(TextAlignmentProperty, value); }

		public TextWrapping TextWrapping { get => (TextWrapping)GetValue(TextWrappingProperty); set => SetValue(TextWrappingProperty, value); }

		public TextTrimming TextTrimming { get => (TextTrimming)GetValue(TextTrimmingProperty); set => SetValue(TextTrimmingProperty, value); }

		private void Invalidate()
		{
			formatted = null;
			geometry = null;
		}

		private void Build(double maxWidth)
		{
			if (formatted != null)
			{
				return;
			}
			double dpi = 1.0;
			try
			{
				dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
			}
			catch
			{
			}
			formatted = new FormattedText(Text ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
				new Typeface(FontFamily ?? SystemFonts.MessageFontFamily, FontStyle, FontWeight, FontStretch), Math.Max(1.0, FontSize), Brushes.Black, dpi)
			{
				TextAlignment = TextAlignment,
				Trimming = TextTrimming
			};
			if (TextWrapping != TextWrapping.NoWrap && !double.IsInfinity(maxWidth) && maxWidth > 0)
			{
				formatted.MaxTextWidth = maxWidth;
			}
			else if (TextTrimming != TextTrimming.None && !double.IsInfinity(maxWidth) && maxWidth > 0)
			{
				formatted.MaxTextWidth = maxWidth;
				formatted.MaxLineCount = 1;
			}
		}

		protected override Size MeasureOverride(Size availableSize)
		{
			Invalidate();
			Build(availableSize.Width);
			return new Size(Math.Min(availableSize.Width, formatted.WidthIncludingTrailingWhitespace + StrokeThickness), formatted.Height);
		}

		protected override Size ArrangeOverride(Size finalSize)
		{
			Invalidate();
			Build(finalSize.Width);
			if (TextAlignment != TextAlignment.Left)
			{
				formatted.MaxTextWidth = Math.Max(1.0, finalSize.Width);
			}
			geometry = formatted.BuildGeometry(new Point(StrokeThickness / 2.0, 0));
			return finalSize;
		}

		protected override void OnRender(DrawingContext dc)
		{
			if (geometry == null)
			{
				Build(ActualWidth);
				geometry = formatted.BuildGeometry(new Point(StrokeThickness / 2.0, 0));
			}
			if (StrokeThickness > 0 && Stroke != null)
			{
				dc.DrawGeometry(null, new Pen(Stroke, StrokeThickness) { LineJoin = PenLineJoin.Round }, geometry);
			}
			dc.DrawGeometry(Fill, null, geometry);
		}
	}
}

namespace Hearthstone_Deck_Tracker.Utility.Extensions
{
	/// <summary>Marks overlay elements the mouse can interact with; everything else lets clicks through to Hearthstone.</summary>
	public static class OverlayExtensions
	{
		public static readonly DependencyProperty IsOverlayHitTestVisibleProperty = DependencyProperty.RegisterAttached("IsOverlayHitTestVisible", typeof(bool), typeof(OverlayExtensions),
			new PropertyMetadata(false, Changed));

		internal static readonly List<WeakReference<FrameworkElement>> Elements = new List<WeakReference<FrameworkElement>>();

		public static void SetIsOverlayHitTestVisible(DependencyObject element, bool value) => element.SetValue(IsOverlayHitTestVisibleProperty, value);

		public static bool GetIsOverlayHitTestVisible(DependencyObject element) => (bool)element.GetValue(IsOverlayHitTestVisibleProperty);

		private static void Changed(DependencyObject d, DependencyPropertyChangedEventArgs e)
		{
			if (d is FrameworkElement fe && (bool)e.NewValue)
			{
				lock (Elements)
				{
					Elements.RemoveAll(w => !w.TryGetTarget(out var t) || t == fe);
					Elements.Add(new WeakReference<FrameworkElement>(fe));
				}
			}
		}
	}
}
