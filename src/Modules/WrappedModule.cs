using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

/// <summary>
/// "Your Wrapped is ready" in the game's menu, in December and January. It stays until it is clicked, which plays the
/// year's slide show on the stats page; after that it does not come back until the next year.
/// </summary>
public class WrappedModule : Module
{
	/// <summary>With fewer games there is little to show yet.</summary>
	private const int MinGames = 10;

	private Border root;

	private bool enoughGames;

	private DateTime nextLook;

	public override string Name => "Wrapped";

	public override ModuleLog Log => BGCompanion.Log.Session;

	public override bool EnabledInSettings => YearFor(DateTime.Now) > Settings.Instance.wrappedOpened;

	/// <summary>The year to look back on: this one in December, the last one in January, none (0) otherwise.</summary>
	internal static int YearFor(DateTime now) => now.Month == 12 ? now.Year : now.Month == 1 ? now.Year - 1 : 0;

	protected override void OnStart()
	{
		int year = YearFor(DateTime.Now);
		var play = new TextBlock { Text = "\uE768", FontFamily = Theme.GlyphFont, FontSize = 24.0, Foreground = Theme.OnAccent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
		var badge = new Border { Child = play, Width = 52.0, Height = 52.0, CornerRadius = new CornerRadius(26.0), Background = Theme.Gold, Margin = new Thickness(0, 0, 14, 0) };
		var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		words.Children.Add(new TextBlock { Text = $"Your {year} Wrapped is ready", FontFamily = Theme.TitleFont, FontSize = 21.0, Foreground = Theme.Gold });
		words.Children.Add(new TextBlock { Text = "Click to watch your year in Battlegrounds", FontFamily = Theme.Ui, FontSize = 13.0, Foreground = Theme.Text, Margin = new Thickness(0, 3, 0, 0) });
		var row = new StackPanel { Orientation = Orientation.Horizontal };
		row.Children.Add(badge);
		row.Children.Add(words);
		root = new Border
		{
			Child = row,
			Background = Theme.PanelBackground,
			BorderBrush = Theme.Gold,
			BorderThickness = new Thickness(2.0),
			CornerRadius = new CornerRadius(14.0),
			Padding = new Thickness(16.0, 12.0, 22.0, 12.0),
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
				OnHide(); // the next tick stops the module
			}
		};
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Menu);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		Panel.SetZIndex(root, 1500);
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
		if (!Core.Game.IsInMenu || Hiding.AllHidden)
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
		root.Visibility = Visibility.Visible;
		root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		double scale = Math.Max(0.6, Math.Min(1.6, Settings.Instance.overlayScale));
		Canvas.SetLeft(root, Math.Round((Core.OverlayWindow.ViewWidth - root.DesiredSize.Width * scale) / 2.0));
		Canvas.SetTop(root, Math.Round(Core.OverlayWindow.ViewHeight * 0.14));
	}
}
