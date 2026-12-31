using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

/// <summary>
/// "2026 Wrapped is ready": a tall card at the bottom right of the game's Battlegrounds screen, in December and January. A click plays the year's slide show;
/// from then on it is a small quiet button in the same place, to watch it again.
/// </summary>
public class WrappedModule : Module
{
	/// <summary>With fewer games there is little to show yet.</summary>
	private const int MinGames = 10;

	private const double CardWidth = 148.0;

	private Border root;

	private readonly ScaleTransform scale = new ScaleTransform(1.0, 1.0);

	private bool? quiet;

	private bool enoughGames;

	private DateTime nextLook;

	public override string Name => "Wrapped";

	public override ModuleLog Log => BGCompanion.Log.Session;

	public override bool EnabledInSettings => YearFor(DateTime.Now) > 0;

	/// <summary>The year to look back on: this one in December, the last one in January, none (0) otherwise.</summary>
	internal static int YearFor(DateTime now) => now.Month == 12 ? now.Year : now.Month == 1 ? now.Year - 1 : 0;

	protected override void OnStart()
	{
		int year = YearFor(DateTime.Now);
		root = new Border
		{
			LayoutTransform = scale,
			Cursor = Cursors.Hand,
			Visibility = Visibility.Collapsed
		};
		root.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			e.Handled = true;
			if (StatsPage.OpenWrapped())
			{
				Settings.Instance.wrappedOpened = year;
				Settings.Save();
			}
		};
		root.MouseEnter += delegate { root.BorderBrush = Theme.Text; };
		root.MouseLeave += delegate { root.BorderBrush = Theme.Gold; };
		quiet = null;
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Menu);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		Panel.SetZIndex(root, 1050); // under the ⚙ menu when that opens over it
	}

	protected override void OnStop()
	{
		if (root != null)
		{
			Core.OverlayCanvas.Children.Remove(root);
		}
		root = null;
	}

	protected override void OnHide()
	{
		if (root != null)
		{
			root.Visibility = Visibility.Collapsed;
		}
	}

	protected override void OnUpdate()
	{
		if (!Core.Game.IsInMenu || !EditMode.InBattlegrounds() || Hiding.AllHidden)
		{
			OnHide();
			return;
		}
		if (!enoughGames && DateTime.Now >= nextLook)
		{
			nextLook = DateTime.Now.AddSeconds(30.0);
			int year = YearFor(DateTime.Now);
			enoughGames = SessionData.LoadSavedGames().Count(g => g.Start.Year == year) >= MinGames;
		}
		if (!enoughGames)
		{
			return;
		}
		bool watched = Settings.Instance.wrappedOpened >= YearFor(DateTime.Now);
		if (quiet != watched)
		{
			quiet = watched;
			Fill(watched);
		}
		root.Visibility = Visibility.Visible;
		Position();
	}

	/// <summary>The tall card, or once watched only a "▶ 2026 Wrapped" button.</summary>
	private void Fill(bool watched)
	{
		int year = YearFor(DateTime.Now);
		TextBlock Line(string text, FontFamily font, double size, Brush brush) => new TextBlock { Text = text, FontFamily = font, FontSize = size, Foreground = brush, HorizontalAlignment = HorizontalAlignment.Center };
		StackPanel Play(string text, Brush glyph, Brush brush)
		{
			var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
			row.Children.Add(new Polygon { Points = new PointCollection { new Point(0, 0), new Point(9, 5.5), new Point(0, 11) }, Fill = glyph, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 7, 0) });
			row.Children.Add(new TextBlock { Text = text, FontFamily = Theme.Ui, FontSize = 15.0, FontWeight = FontWeights.SemiBold, Foreground = brush });
			return row;
		}
		if (watched)
		{
			root.Child = Play($"{year} Wrapped", Theme.OnAccent, Theme.OnAccent);
			root.Width = CardWidth;
			root.Background = Theme.Gold;
			root.Padding = new Thickness(0.0, 7.0, 0.0, 8.0);
			root.CornerRadius = new CornerRadius(20.0);
			root.BorderBrush = Theme.Gold;
			root.BorderThickness = new Thickness(2.0);
			root.ToolTip = $"Watch your {year} Wrapped again";
			return;
		}
		var column = new StackPanel();
		column.Children.Add(new Image { Source = RolcsysBGHelper.App.MainWindow.LogoImage(72.0), Width = 72.0, Height = 72.0, Margin = new Thickness(0, 0, 0, 6) });
		column.Children.Add(Line(year.ToString(), Theme.TitleFont, 36.0, Theme.Gold));
		column.Children.Add(Line("Wrapped", Theme.TitleFont, 25.0, Theme.Text));
		column.Children.Add(Line("is ready", Theme.Ui, 14.0, Theme.Muted));
		column.Children.Add(new Border { Child = Play("Watch", Theme.OnAccent, Theme.OnAccent), Background = Theme.Gold, CornerRadius = new CornerRadius(17.0), Padding = new Thickness(0, 6, 0, 7), Margin = new Thickness(0, 14, 0, 0) });
		root.Child = column;
		root.Width = CardWidth;
		root.Background = Theme.PanelBackground;
		root.Padding = new Thickness(13.0, 14.0, 13.0, 14.0);
		root.CornerRadius = new CornerRadius(14.0);
		root.BorderBrush = Theme.Gold;
		root.BorderThickness = new Thickness(2.0);
		root.ToolTip = "Your year in Battlegrounds as a short slide show with music";
	}

	/// <summary>In the free strip right of the game's own menu (as wide as the window leaves it), above the ⚙ button.</summary>
	private void Position()
	{
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		double overall = Math.Max(0.6, Math.Min(1.6, Settings.Instance.overlayScale)); // OverlayLayout puts this on top
		double wanted = CardScale(width, height, overall);
		scale.ScaleX = scale.ScaleY = wanted / overall;
		root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		double w = root.DesiredSize.Width * overall;
		double h = root.DesiredSize.Height * overall;
		double left = width - w - Edge;
		double bottom = height - Edge;
		Rect gear = OverlayLayout.BoundsOf(OverlayMenu.Button);
		if (!gear.IsEmpty && gear.Right > left && gear.Top - Edge - h >= 0.0)
		{
			bottom = gear.Top - Edge;
		}
		Canvas.SetLeft(root, Math.Round(left));
		Canvas.SetTop(root, Math.Round(Math.Max(0.0, bottom - h)));
	}

	private const double Edge = 8.0;

	/// <summary>The game's menu is drawn in the middle, 0.705 of the window's height to each side: the card fits what is left.</summary>
	internal static double CardScale(double width, double height, double overall)
	{
		return Math.Max(0.6, Math.Min(overall, (width / 2.0 - height * 0.705 - 2.0 * Edge) / CardWidth));
	}
}
