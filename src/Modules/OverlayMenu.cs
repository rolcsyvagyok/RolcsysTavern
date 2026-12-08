using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

public class OverlayMenu
{
	private static Color GoldColor => Theme.GoldColor;

	private static readonly Brush Gold = Theme.Gold;

	private static readonly Brush TextBrush = Theme.Text;

	private static readonly Brush Muted = Theme.Muted;

	private static readonly Brush PanelBg = Theme.Header;

	private static readonly Brush RowHover = Theme.RowHover;

	private static readonly Brush Line = Theme.Line;

	private static readonly Brush SwitchOff = Frozen(Color.FromRgb(74, 82, 86));

	private readonly Border button;

	private readonly Border menu;

	private readonly StackPanel items;

	private bool open;

	private const double ButtonWidth = 52.0;

	private Polygon gearRim;

	private bool pressed;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	private static readonly Brush RimStroke = Theme.Frozen(Color.FromRgb(42, 36, 34));

	private static Grid StoneGear(double width, out Polygon rimOutline)
	{
		double num = Theme.HexHeight(width);
		Grid obj = new Grid
		{
			Width = width,
			Height = num
		};
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush
		{
			StartPoint = new Point(0.5, 0.0),
			EndPoint = new Point(0.5, 1.0)
		};
		linearGradientBrush.GradientStops.Add(new GradientStop(Color.FromRgb(201, 194, 184), 0.0));
		linearGradientBrush.GradientStops.Add(new GradientStop(Color.FromRgb(140, 132, 122), 0.45));
		linearGradientBrush.GradientStops.Add(new GradientStop(Color.FromRgb(74, 67, 61), 1.0));
		linearGradientBrush.Freeze();
		obj.Children.Add(new Polygon
		{
			Points = Theme.Hex(width, num, 0.5),
			Fill = linearGradientBrush
		});
		obj.Children.Add(new Polygon
		{
			Points = Theme.Hex(width, num, 4.2),
			Fill = Theme.Frozen(Color.FromRgb(30, 26, 24))
		});
		RadialGradientBrush radialGradientBrush = new RadialGradientBrush
		{
			GradientOrigin = new Point(0.5, 0.25),
			Center = new Point(0.5, 0.4),
			RadiusX = 0.75,
			RadiusY = 0.75
		};
		radialGradientBrush.GradientStops.Add(new GradientStop(Color.FromRgb(106, 95, 88), 0.0));
		radialGradientBrush.GradientStops.Add(new GradientStop(Color.FromRgb(62, 54, 49), 0.55));
		radialGradientBrush.GradientStops.Add(new GradientStop(Color.FromRgb(36, 31, 28), 1.0));
		radialGradientBrush.Freeze();
		obj.Children.Add(new Polygon
		{
			Points = Theme.Hex(width, num, 5.6),
			Fill = radialGradientBrush
		});
		LinearGradientBrush linearGradientBrush2 = new LinearGradientBrush
		{
			StartPoint = new Point(0.5, 0.0),
			EndPoint = new Point(0.5, 1.0)
		};
		linearGradientBrush2.GradientStops.Add(new GradientStop(Color.FromRgb(byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0));
		linearGradientBrush2.GradientStops.Add(new GradientStop(Color.FromRgb(216, 212, 204), 0.5));
		linearGradientBrush2.GradientStops.Add(new GradientStop(Color.FromRgb(156, 150, 140), 1.0));
		linearGradientBrush2.Freeze();
		FrameworkElement frameworkElement = Theme.CenteredText("\ue713", Theme.GlyphFont, width * 0.66, linearGradientBrush2, outline: true, null, 2.4);
		frameworkElement.Effect = new DropShadowEffect
		{
			Color = Colors.Black,
			BlurRadius = 4.0,
			ShadowDepth = 1.5,
			Direction = 270.0,
			Opacity = 0.8
		};
		obj.Children.Add(frameworkElement);
		rimOutline = new Polygon
		{
			Points = Theme.Hex(width, num, 0.6),
			Stroke = RimStroke,
			StrokeThickness = 1.4,
			StrokeLineJoin = PenLineJoin.Round
		};
		obj.Children.Add(rimOutline);
		obj.Effect = new DropShadowEffect
		{
			Color = Colors.Black,
			BlurRadius = 8.0,
			ShadowDepth = 2.0,
			Direction = 270.0,
			Opacity = 0.7
		};
		return obj;
	}

	public OverlayMenu()
	{
		button = new Border
		{
			Background = Brushes.Transparent,
			Cursor = Cursors.Hand,
			Child = StoneGear(52.0, out gearRim),
			ToolTip = "Bob's Grotto",
			Visibility = Visibility.Collapsed
		};
		button.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			downMouse = e.GetPosition(Core.OverlayCanvas);
			downPos = new Point(Canvas.GetLeft(button), Canvas.GetTop(button));
			pressed = true;
			dragging = false;
			button.CaptureMouse();
			e.Handled = true;
		};
		button.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
		{
			if (Settings.Instance.editOverlays)
			{
				double now = MenuScale;
				double val = EditMode.SnapScale(button, now, now + (e.Delta > 0 ? 0.1 : -0.1));
				Settings.Instance.menuScale = Math.Round(Math.Max(0.6, Math.Min(2.0, val)), 3);
				Settings.Save();
				Update();
				e.Handled = true;
			}
		};
		button.MouseMove += delegate(object s, MouseEventArgs e)
		{
			if (pressed && Settings.Instance.editOverlays)
			{
				Point position = e.GetPosition(Core.OverlayCanvas);
				if (dragging || !(Math.Abs(position.X - downMouse.X) + Math.Abs(position.Y - downMouse.Y) < 4.0))
				{
					dragging = true;
					Close();
					double width = Core.OverlayWindow.ViewWidth;
					double height = Core.OverlayWindow.ViewHeight;
					double k = MenuScale;
					double num = Theme.HexHeight(52.0) * k;
					Point point = EditMode.Snap(button, downPos.X + position.X - downMouse.X, downPos.Y + position.Y - downMouse.Y, Canvas.GetLeft(button), Canvas.GetTop(button));
					double num2 = Math.Max(0.0, Math.Min(width - 52.0 * k, point.X));
					double num3 = Math.Max(0.0, Math.Min(height - num, point.Y));
					Settings.Instance.menuButtonX = (num2 + 26.0 * k) / width;
					Settings.Instance.menuButtonY = (num3 + num / 2.0) / height;
					Canvas.SetLeft(button, num2);
					Canvas.SetTop(button, num3);
				}
			}
		};
		button.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
		{
			button.ReleaseMouseCapture();
			if (pressed)
			{
				pressed = false;
				if (dragging)
				{
					dragging = false;
					Settings.Save();
					Log.Core.Info($"menu button moved to {Settings.Instance.menuButtonX:0.000}, {Settings.Instance.menuButtonY:0.000}");
				}
				else
				{
					Toggle();
				}
				e.Handled = true;
			}
		};
		button.MouseEnter += delegate
		{
			gearRim.Stroke = Gold;
			gearRim.Effect = new DropShadowEffect
			{
				Color = GoldColor,
				BlurRadius = 14.0,
				ShadowDepth = 0.0,
				Opacity = 1.0
			};
		};
		button.MouseLeave += delegate
		{
			gearRim.Stroke = RimStroke;
			gearRim.Effect = null;
		};
		items = new StackPanel
		{
			Margin = new Thickness(4.0, 4.0, 4.0, 6.0)
		};
		menu = new Border
		{
			Background = Brushes.Transparent,
			Child = Theme.Frame("Bob's Grotto", items, out var _, null, 260.0),
			Visibility = Visibility.Collapsed
		};
		Core.OverlayCanvas.Children.Add(button);
		Core.OverlayCanvas.Children.Add(menu);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)button, true);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)menu, true);
		Panel.SetZIndex(button, 1100);
		Panel.SetZIndex(menu, 1101);
		EditMode.Register(button, "Menu");
	}

	public void Clean()
	{
		Core.OverlayCanvas.Children.Remove(button);
		Core.OverlayCanvas.Children.Remove(menu);
		EditMode.Unregister(button);
		EditMode.Clean();
	}

	public void Update()
	{
		EditMode.Update();
		if (!Settings.Instance.showMenuButton || !InBattlegrounds())
		{
			button.Visibility = Visibility.Collapsed;
			Close();
		}
		else if (!dragging)
		{
			double width = Core.OverlayWindow.ViewWidth;
			double height = Core.OverlayWindow.ViewHeight;
			double k = MenuScale;
			if (!(button.LayoutTransform is ScaleTransform st) || Math.Abs(st.ScaleX - k) > 0.001)
			{
				button.LayoutTransform = new ScaleTransform(k, k);
				menu.LayoutTransform = new ScaleTransform(k, k);
			}
			double length = width * Settings.Instance.menuButtonX - 26.0 * k;
			double length2 = height * Settings.Instance.menuButtonY - Theme.HexHeight(52.0) * k / 2.0;
			Canvas.SetLeft(button, length);
			Canvas.SetTop(button, length2);
			button.Visibility = Visibility.Visible;
			if (open)
			{
				PlaceMenu();
			}
		}
	}

	private static double MenuScale => Math.Max(0.6, Math.Min(2.0, Settings.Instance.menuScale));

	private static bool InBattlegrounds()
	{
		return EditMode.InBattlegrounds();
	}

	private void Toggle()
	{
		if (open)
		{
			Close();
			return;
		}
		open = true;
		Build();
		menu.Visibility = Visibility.Visible;
		menu.UpdateLayout();
		PlaceMenu();
		Log.Core.Debug("overlay menu opened");
	}

	private void Close()
	{
		open = false;
		EditMode.Highlighted = null;
		menu.Visibility = Visibility.Collapsed;
	}

	private void PlaceMenu()
	{
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		double left = Canvas.GetLeft(button);
		double top = Canvas.GetTop(button);
		double actualWidth = button.ActualWidth;
		double actualHeight = button.ActualHeight;
		double actualWidth2 = menu.ActualWidth;
		double actualHeight2 = menu.ActualHeight;
		double length = Math.Max(0.0, Math.Min(left + actualWidth - actualWidth2, width - actualWidth2));
		double num = top - actualHeight2 - 8.0;
		if (num < 0.0)
		{
			num = Math.Min(height - actualHeight2, top + actualHeight + 8.0);
		}
		Canvas.SetLeft(menu, length);
		Canvas.SetTop(menu, Math.Max(0.0, num));
	}

	private void Build()
	{
		// Kept short: one big "move" button, the overlays as two columns of on/off tiles,
		// the Duos ones only in Duos, and three buttons at the bottom. The look options live in More settings.
		Settings instance = Settings.Instance;
		items.Children.Clear();
		items.Children.Add(MoveButton(instance.editOverlays));
		// The on/off tiles come from Hiding.Items (shared with the Hide chips in Move & resize and "Hide all").
		if (Hiding.AllHidden && Hiding.Hidden().Count == 0)
		{
			instance.hideAllRestore = "";
		}
		bool duos = Hiding.Duos;
		var inGame = new System.Collections.Generic.List<FrameworkElement>();
		var panels = new System.Collections.Generic.List<FrameworkElement>();
		foreach (var item in Hiding.Items)
		{
			if (item.DuosOnly && !duos)
			{
				continue;
			}
			var h = item;
			(item.InGameSection ? inGame : panels).Add(Tile(item.Label, item.Get(), on => h.Set(on), item.Overlay));
		}
		inGame.Add(Tile("Odds always open", instance.battleSimAlwaysOpen, on => Settings.Instance.battleSimAlwaysOpen = on, "Battle odds"));
		items.Children.Add(Section("IN GAME"));
		items.Children.Add(Tiles(inGame.ToArray()));
		items.Children.Add(Section("PANELS"));
		items.Children.Add(Tiles(panels.ToArray()));
		var actions = new UniformGrid { Columns = 4, Margin = new Thickness(0.0, 10.0, 0.0, 0.0) };
		actions.Children.Add(Hiding.AllHidden
			? SmallButton("\uE890", "Show all", "Bring back the overlays that Hide all hid", Hiding.ShowAll)
			: SmallButton("\uE711", "Hide all", "Hide every overlay at once (Show all brings back the same ones). Only this \u2699 button stays.", Hiding.HideAll));
		actions.Children.Add(SmallButton("\uE72C", "Reset", "Put every overlay back where it started", ResetPositions));
		actions.Children.Add(SmallButton("\uE9D2", "Stats", "Open the stats page", () => StatsPage.Open()));
		actions.Children.Add(SmallButton("\uE713", "Settings", "Look, sizes and everything else", () => ToolsWindow.ShowWindow()));
		items.Children.Add(actions);
		var version = Title($"version {BGCompanionPlugin.PluginVersion}");
		((TextBlock)version).HorizontalAlignment = HorizontalAlignment.Center;
		((TextBlock)version).Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		items.Children.Add(version);
	}

	private FrameworkElement MoveButton(bool editing)
	{
		var text = new TextBlock
		{
			Text = editing ? "Done moving" : "Move & resize overlays",
			FontFamily = new FontFamily("Segoe UI Semibold"),
			FontSize = 13.0,
			Foreground = editing ? Theme.OnAccent : TextBrush,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		var hint = new TextBlock
		{
			Text = editing ? "Positions are kept" : "Drag to move, scroll to resize",
			FontFamily = new FontFamily("Segoe UI"),
			FontSize = 10.0,
			Foreground = editing ? Frozen(Color.FromRgb(60, 40, 10)) : Muted,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		var stack = new StackPanel();
		stack.Children.Add(text);
		stack.Children.Add(hint);
		Brush idle = editing ? Gold : Theme.AccentMid;
		var b = new Border
		{
			Child = stack,
			Padding = new Thickness(8.0, 7.0, 8.0, 7.0),
			Margin = new Thickness(2.0, 2.0, 2.0, 4.0),
			CornerRadius = new CornerRadius(6.0),
			Background = idle,
			BorderBrush = Gold,
			BorderThickness = new Thickness(1.0),
			Cursor = Cursors.Hand
		};
		b.MouseEnter += delegate { b.Opacity = 0.85; };
		b.MouseLeave += delegate { b.Opacity = 1.0; };
		b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			if (!ClickOk())
			{
				e.Handled = true;
				return;
			}
			bool on = !Settings.Instance.editOverlays;
			Settings.Instance.editOverlays = on;
			Settings.Save();
			Log.Core.Info("overlay edit mode " + (on ? "on: drag to move, scroll to resize" : "off: positions locked"));
			Close();
			e.Handled = true;
		};
		return b;
	}

	private static FrameworkElement Tiles(params FrameworkElement[] tiles)
	{
		var grid = new UniformGrid { Columns = 2 };
		foreach (var t in tiles)
		{
			grid.Children.Add(t);
		}
		return grid;
	}

	/// <summary>An on/off tile: gold-edged and bright when on, dim when off.</summary>
	private FrameworkElement Tile(string label, bool value, Action<bool> set, string overlay = null)
	{
		var text = new TextBlock
		{
			Text = label,
			FontFamily = new FontFamily("Segoe UI"),
			FontSize = 12.5,
			VerticalAlignment = VerticalAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		var pip = new Border { Width = 14.0, Margin = new Thickness(0.0, 0.0, 7.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
		var row = new DockPanel();
		DockPanel.SetDock(pip, Dock.Left);
		row.Children.Add(pip);
		row.Children.Add(text);
		var tile = new Border
		{
			Child = row,
			Padding = new Thickness(7.0, 7.0, 6.0, 7.0),
			Margin = new Thickness(2.0),
			CornerRadius = new CornerRadius(5.0),
			BorderThickness = new Thickness(1.0),
			Cursor = Cursors.Hand
		};
		bool hover = false;
		Paint();
		tile.MouseEnter += delegate
		{
			hover = true;
			Paint();
			if (overlay != null)
			{
				EditMode.Highlighted = overlay;
			}
		};
		tile.MouseLeave += delegate
		{
			hover = false;
			Paint();
			if (overlay != null && EditMode.Highlighted == overlay)
			{
				EditMode.Highlighted = null;
			}
		};
		tile.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			if (!ClickOk())
			{
				e.Handled = true;
				return;
			}
			value = !value;
			Paint();
			try
			{
				set(value);
				Settings.Save();
			}
			catch (Exception ex)
			{
				Log.Core.Error("menu: '" + label + "' failed", ex);
			}
			Log.Core.Info("menu: " + label + " " + (value ? "on" : "off"));
			// Switching the last hidden overlay back on ends "Hide all" (the button turns back into Hide all).
			if (value && Hiding.AllHidden && Hiding.Hidden().Count == 0)
			{
				Settings.Instance.hideAllRestore = "";
				Settings.Save();
				Build();
			}
			e.Handled = true;
		};
		return tile;
		void Paint()
		{
			pip.Child = Theme.HexPip(value, 13.0);
			text.Foreground = value ? TextBrush : Muted;
			tile.Background = hover ? RowHover : (value ? TileOn : TileOff);
			tile.BorderBrush = value ? TileOnLine : Line;
		}
	}

	private static readonly Brush TileOn = Theme.AccentFaint;

	private static readonly Brush TileOff = Frozen(Color.FromArgb(70, 0, 0, 0));

	private static readonly Brush TileOnLine = Theme.AccentStrong;

	private FrameworkElement SmallButton(string glyph, string label, string tip, Action run)
	{
		var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
		stack.Children.Add(new TextBlock { Text = glyph, FontFamily = Theme.GlyphFont, FontSize = 16.0, Foreground = Gold, HorizontalAlignment = HorizontalAlignment.Center });
		stack.Children.Add(new TextBlock { Text = label, FontFamily = new FontFamily("Segoe UI"), FontSize = 11.0, Foreground = TextBrush, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0.0, 2.0, 0.0, 0.0) });
		var b = new Border
		{
			Child = stack,
			Padding = new Thickness(4.0, 6.0, 4.0, 5.0),
			Margin = new Thickness(2.0),
			CornerRadius = new CornerRadius(5.0),
			Background = TileOff,
			BorderBrush = Line,
			BorderThickness = new Thickness(1.0),
			Cursor = Cursors.Hand,
			ToolTip = tip
		};
		b.MouseEnter += delegate { b.Background = RowHover; };
		b.MouseLeave += delegate { b.Background = TileOff; };
		b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			if (!ClickOk())
			{
				e.Handled = true;
				return;
			}
			Close();
			try
			{
				run();
			}
			catch (Exception ex)
			{
				Log.Core.Error("menu: '" + label + "' failed", ex);
			}
			e.Handled = true;
		};
		return b;
	}

	internal static void ResetPositions()
	{
		Settings.Instance.scamLeft = Settings.Instance.scamTop = -1.0;
		Settings.Instance.timewarpLeft = Settings.Instance.timewarpTop = -1.0;
		Settings.Instance.timewarpScale = 1.0;
		Settings.Instance.countersLeft = Settings.Instance.countersTop = -1.0;
		Settings.Instance.scamScale = Settings.Instance.countersScale = Settings.Instance.anomalyScale = Settings.Instance.menuScale = 1.0;
		Settings instance = Settings.Instance;
		instance.tribesLeft = (instance.tribesTop = -1.0);
		instance.tribesScale = 1.0;
		instance.compsLeft = (instance.compsTop = -1.0);
		instance.compsScale = 1.0;
		instance.shopTagY = 0.285;
		instance.shopTagStep = 0.13;
		instance.shopTagScale = 1.0;
		instance.partnerGiftsLeft = (instance.partnerGiftsTop = -1.0);
		instance.partnerGiftsScale = 1.0;
		instance.sessionOverlayLeft = (instance.sessionOverlayTop = -1.0);
		instance.sessionScale = 1.0;
		instance.minionTiersX = -1.0;
		instance.minionTiersY = 0.004;
		instance.minionTiersScale = 1.0;
		instance.battleSimX = 0.5;
		instance.battleSimY = 0.0;
		instance.battleSimScale = 1.0;
		instance.opponentBoardX = (instance.opponentBoardY = -1.0);
		instance.opponentBoardScale = 1.0;
		instance.tileLabelOffsetX = 0.0;
		instance.tileLabelOffsetY = 0.8;
		instance.tileLabelScale = 1.0;
		instance.tierBadgeOffsetX = 0.92;
		instance.tierBadgeOffsetY = 0.12;
		instance.tierIconHeight = 0.42;
		instance.darkGiftBadgeX = 0.6;
		instance.darkGiftBadgeY = 0.33;
		instance.darkGiftLabelScale = 1.0;
		instance.ifLoad = false;
		Settings.Save();
		Log.Core.Info("overlay positions reset (panels move now; the Team MMR panel from the next game)");
	}

	private static FrameworkElement Title(string text)
	{
		return new TextBlock
		{
			Text = text,
			FontFamily = Theme.Ui,
			FontSize = 10.5,
			Foreground = Muted,
			Margin = new Thickness(6.0, 0.0, 6.0, 2.0)
		};
	}

	private static FrameworkElement Section(string text)
	{
		return Theme.SectionLabel(text);
	}

	private FrameworkElement Switch(string label, bool value, Action<bool> set, string hint = null, string overlay = null)
	{
		Border marker = new Border
		{
			Width = 16.0,
			VerticalAlignment = VerticalAlignment.Center
		};
		Paint();
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = label,
			FontFamily = new FontFamily("Segoe UI"),
			FontSize = 12.0,
			Foreground = TextBrush
		});
		if (hint != null)
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = hint,
				FontFamily = new FontFamily("Segoe UI"),
				FontSize = 10.0,
				Foreground = Muted
			});
		}
		Grid obj = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				},
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			},
			Children = { (UIElement)stackPanel }
		};
		Grid.SetColumn(marker, 1);
		obj.Children.Add(marker);
		Border border = Row(obj);
		if (overlay != null)
		{
			border.MouseEnter += delegate
			{
				EditMode.Highlighted = overlay;
			};
			border.MouseLeave += delegate
			{
				if (EditMode.Highlighted == overlay)
				{
					EditMode.Highlighted = null;
				}
			};
		}
		border.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			if (!ClickOk())
			{
				e.Handled = true;
				return;
			}
			value = !value;
			Paint();
			try
			{
				set(value);
				Settings.Save();
			}
			catch (Exception ex)
			{
				Log.Core.Error("menu: '" + label + "' failed", ex);
			}
			Log.Core.Info("menu: " + label + " " + (value ? "on" : "off"));
			e.Handled = true;
		};
		return border;
		void Paint()
		{
			marker.Child = Theme.HexPip(value, 15.0);
		}
	}

	private FrameworkElement ActionRow(string label, Action run)
	{
		Border border = Row(new TextBlock
		{
			Text = label,
			FontFamily = new FontFamily("Segoe UI"),
			FontSize = 12.0,
			Foreground = TextBrush
		});
		border.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			if (!ClickOk())
			{
				e.Handled = true;
				return;
			}
			Close();
			try
			{
				run();
			}
			catch (Exception ex)
			{
				Log.Core.Error("menu: '" + label + "' failed", ex);
			}
			e.Handled = true;
		};
		return border;
	}

	private static Border Row(UIElement child)
	{
		Border row = new Border
		{
			Child = child,
			Padding = new Thickness(6.0, 5.0, 6.0, 5.0),
			CornerRadius = new CornerRadius(2.0),
			Background = Brushes.Transparent,
			Cursor = Cursors.Hand
		};
		row.MouseEnter += delegate
		{
			row.Background = RowHover;
		};
		row.MouseLeave += delegate
		{
			row.Background = Brushes.Transparent;
		};
		return row;
	}

	private static DateTime lastClick = DateTime.MinValue;

	/// <summary>
	/// Menu clicks act on mouse-down (mouse-up was sometimes lost over the game), with a 400 ms repeat guard.
	/// (The ⚙ button itself still opens on mouse-up: pressing it starts a drag in Move &amp; resize.)
	/// </summary>
	private static bool ClickOk()
	{
		if ((DateTime.Now - lastClick).TotalMilliseconds < 400.0)
		{
			return false;
		}
		lastClick = DateTime.Now;
		return true;
	}

	private static Brush Frozen(Color c)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(c);
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
}
