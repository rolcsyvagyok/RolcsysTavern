using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using HearthDb.Enums;

namespace BGCompanion;

/// <summary>
/// The lobby's anomaly: a small purple-edged hexagon at the end of the tribe strip, the full card on hover,
/// and a short banner at the start of the game saying what it does (it fades on its own and lets clicks through).
/// </summary>
public class AnomalyModule : Module
{
	private Canvas host;

	private Border icon;

	private Path hex;

	private Border popup;

	private Image popupCard;

	private TextBlock popupName;

	private TextBlock popupText;

	private Border banner;

	private TextBlock bannerName;

	private TextBlock bannerText;

	private string shownId;

	private DateTime bannerGame;

	private static readonly Brush Purple = Theme.Frozen(Color.FromRgb(190, 110, 255));

	private static readonly Brush PanelBack = Theme.Frozen(Color.FromArgb(240, 20, 22, 28));

	public override string Name => "Anomaly";

	public override ModuleLog Log => BGCompanion.Log.Tribes;

	public override bool EnabledInSettings => Settings.Instance.showAnomaly;

	protected override void OnStart()
	{
		host = new Canvas { Visibility = Visibility.Collapsed };
		const double size = 44.0;
		hex = new Path
		{
			Data = Hexagon(size),
			Stroke = Purple,
			StrokeThickness = 2.5,
			Fill = Theme.Frozen(Color.FromRgb(40, 30, 50)),
			Effect = new DropShadowEffect { Color = Color.FromRgb(150, 70, 230), BlurRadius = 10, ShadowDepth = 0, Opacity = 0.8 }
		};
		icon = new Border { Background = Brushes.Transparent, Child = hex, Width = size, Height = size * 1.1547, ToolTip = null };
		popupName = new TextBlock { FontFamily = Theme.TitleFont, FontSize = 15.0, Foreground = Purple, TextWrapping = TextWrapping.Wrap };
		popupText = new TextBlock { FontSize = 12.5, Foreground = Theme.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
		popupCard = new Image { Width = 190.0, Margin = new Thickness(0, 0, 0, 6), HorizontalAlignment = HorizontalAlignment.Center };
		var popupStack = new StackPanel { Width = 230.0 };
		popupStack.Children.Add(popupCard);
		popupStack.Children.Add(popupName);
		popupStack.Children.Add(popupText);
		popup = new Border
		{
			Child = popupStack,
			Background = PanelBack,
			BorderBrush = Purple,
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(8),
			Padding = new Thickness(10),
			Visibility = Visibility.Collapsed,
			IsHitTestVisible = false,
			Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = 0.7 }
		};
		icon.MouseEnter += delegate { popup.Visibility = Visibility.Visible; };
		icon.MouseLeave += delegate { popup.Visibility = Visibility.Collapsed; };
		// Resize with the wheel in Move & resize mode (it moves with the tribe strip).
		icon.PreviewMouseWheel += (sender, e) =>
		{
			if (Settings.Instance.editOverlays)
			{
				double now = Settings.Instance.anomalyScale;
				Settings.Instance.anomalyScale = Math.Round(Math.Max(0.6, Math.Min(2.0, now + (e.Delta > 0 ? 0.1 : -0.1))), 3);
				Settings.Save();
				Place();
				e.Handled = true;
			}
		};
		host.Children.Add(icon);
		host.Children.Add(popup);
		Canvas.SetTop(popup, size * 1.1547 + 6.0);
		Core.OverlayCanvas.Children.Add(host);
		OverlayLayout.Register(host, OverlayScene.Game);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)icon, true);

		// The start-of-game banner: not clickable, so it never gets in the way.
		bannerName = new TextBlock { FontFamily = Theme.TitleFont, FontSize = 18.0, Foreground = Purple, HorizontalAlignment = HorizontalAlignment.Center };
		bannerText = new TextBlock { FontSize = 13.5, Foreground = Theme.Text, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 460.0, Margin = new Thickness(0, 3, 0, 0) };
		var bannerStack = new StackPanel();
		bannerStack.Children.Add(bannerName);
		bannerStack.Children.Add(bannerText);
		banner = new Border
		{
			Child = bannerStack,
			Background = PanelBack,
			BorderBrush = Purple,
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(10),
			Padding = new Thickness(18, 10, 18, 12),
			IsHitTestVisible = false,
			Opacity = 0.0,
			Visibility = Visibility.Collapsed,
			Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.75 }
		};
		Core.OverlayCanvas.Children.Add(banner);
	}

	protected override void OnStop()
	{
		Core.OverlayCanvas.Children.Remove(host);
		Core.OverlayCanvas.Children.Remove(banner);
		host = null;
		banner = null;
		shownId = null;
	}

	protected override void OnHide()
	{
		if (host != null)
		{
			host.Visibility = Visibility.Collapsed;
		}
		if (popup != null)
		{
			popup.Visibility = Visibility.Collapsed;
		}
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		Card card = null;
		if (game.IsBattlegroundsMatch && !game.IsInMenu)
		{
			int dbf = game.GameEntity?.GetTag(GameTag.BACON_GLOBAL_ANOMALY_DBID) ?? 0;
			card = dbf > 0 ? Database.GetCardFromDbfId(dbf, false) : null;
		}
		if (card == null)
		{
			OnHide();
			return;
		}
		if (card.Id != shownId)
		{
			shownId = card.Id;
			string text = Clean(card.Text);
			var art = ArtCache.Art(card.Id);
			if (art != null)
			{
				hex.Fill = new ImageBrush(art) { Stretch = Stretch.UniformToFill };
			}
			popupCard.Source = ArtCache.Card(card.Id);
			popupName.Text = "Anomaly: " + card.Name;
			popupText.Text = text;
			Log.Info("lobby anomaly: " + card.Name + " (" + card.Id + ")");
			if (Settings.Instance.anomalyBanner && game.StartTime != bannerGame)
			{
				bannerGame = game.StartTime;
				ShowBanner(card.Name, text);
			}
		}
		Place();
		if (banner.Visibility == Visibility.Visible)
		{
			var window = Core.OverlayWindow;
			banner.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			Canvas.SetLeft(banner, Math.Round((window.ViewWidth - banner.DesiredSize.Width) / 2.0));
			Canvas.SetTop(banner, Math.Round(window.ViewHeight * 0.14));
			Panel.SetZIndex(banner, 1200);
		}
		host.Visibility = Visibility.Visible;
	}

	/// <summary>Right after the tribe strip (it moves with it), or at the top middle without one.</summary>
	private void Place()
	{
		var window = Core.OverlayWindow;
		double scale = Math.Max(0.6, Math.Min(1.6, Settings.Instance.overlayScale)) * Math.Max(0.5, Math.Min(2.0, Settings.Instance.anomalyScale));
		host.LayoutTransform = new ScaleTransform(Settings.Instance.anomalyScale, Settings.Instance.anomalyScale);
		Rect strip = TribesStrip.Bounds;
		double left, top;
		if (Settings.Instance.showTribes && strip.Width > 0)
		{
			left = strip.Right + 6.0;
			top = strip.Top + Math.Max(0.0, (Math.Min(strip.Height, 70.0 * scale) - icon.Height * scale) / 2.0) + 6.0;
		}
		else
		{
			left = window.ViewWidth / 2.0 + window.ViewHeight * 0.32;
			top = window.ViewHeight * 0.02;
		}
		Canvas.SetLeft(host, Math.Round(left));
		Canvas.SetTop(host, Math.Round(top));
		Panel.SetZIndex(host, 1100);
		// The card opens to the left near the right edge of the screen.
		Canvas.SetLeft(popup, left + 260.0 * scale > window.ViewWidth ? icon.Width - 252.0 : 0.0);
	}

	private void ShowBanner(string name, string text)
	{
		bannerName.Text = "Anomaly: " + name;
		bannerText.Text = text;
		banner.Visibility = Visibility.Visible;
		var anim = new DoubleAnimationUsingKeyFrames();
		anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(300))));
		anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(8.0))));
		anim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(8.8))));
		anim.Completed += delegate
		{
			if (banner != null)
			{
				banner.Visibility = Visibility.Collapsed;
			}
		};
		banner.BeginAnimation(UIElement.OpacityProperty, anim);
	}

	/// <summary>Card text without the game's markup ("&lt;b&gt;", "[x]", "$3" for spell damage and so on).</summary>
	public static string Clean(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		text = text.Replace("[x]", "").Replace("\\n", " ").Replace("\n", " ");
		text = Regex.Replace(text, "<[^>]+>", "");
		text = Regex.Replace(text, "[$#](\\d)", "$1");
		text = Regex.Replace(text, "\\s+", " ");
		return text.Trim();
	}

	private static Geometry Hexagon(double w)
	{
		double h = w * 1.1547;
		var g = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture,
			"M {0},0 L {1},{2} L {1},{3} L {0},{4} L 0,{3} L 0,{2} Z", w / 2, w, h * 0.25, h * 0.75, h));
		g.Freeze();
		return g;
	}
}
