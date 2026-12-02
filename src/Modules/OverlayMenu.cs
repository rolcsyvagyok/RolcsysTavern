using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

public class OverlayMenu
{
	private static readonly Color GoldColor = Color.FromRgb(242, 179, 61);

	private static readonly Brush Gold = Frozen(GoldColor);

	private static readonly Brush TextBrush = Frozen(Color.FromRgb(237, 239, 244));

	private static readonly Brush Muted = Frozen(Color.FromRgb(154, 163, 167));

	private static readonly Brush PanelBg = Frozen(Color.FromArgb(240, 22, 26, 33));

	private static readonly Brush RowHover = Theme.RowHover;

	private static readonly Brush Line = Frozen(Color.FromArgb(160, 74, 82, 86));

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
			ToolTip = "Rolcsy's Tavern",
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
		button.MouseMove += delegate(object s, MouseEventArgs e)
		{
			if (pressed && Settings.Instance.editOverlays)
			{
				Point position = e.GetPosition(Core.OverlayCanvas);
				if (dragging || !(Math.Abs(position.X - downMouse.X) + Math.Abs(position.Y - downMouse.Y) < 4.0))
				{
					dragging = true;
					Close();
					double width = ((FrameworkElement)(object)Core.OverlayWindow).Width;
					double height = ((FrameworkElement)(object)Core.OverlayWindow).Height;
					double num = Theme.HexHeight(52.0);
					Point point = EditMode.Snap(button, downPos.X + position.X - downMouse.X, downPos.Y + position.Y - downMouse.Y, Canvas.GetLeft(button), Canvas.GetTop(button));
					double num2 = Math.Max(0.0, Math.Min(width - 52.0, point.X));
					double num3 = Math.Max(0.0, Math.Min(height - num, point.Y));
					Settings.Instance.menuButtonX = (num2 + 26.0) / width;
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
			Child = Theme.Frame("Rolcsy's Tavern", items, out var _, null, 260.0),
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
			double width = ((FrameworkElement)(object)Core.OverlayWindow).Width;
			double height = ((FrameworkElement)(object)Core.OverlayWindow).Height;
			double length = width * Settings.Instance.menuButtonX - 26.0;
			double length2 = height * Settings.Instance.menuButtonY - Theme.HexHeight(52.0) / 2.0;
			Canvas.SetLeft(button, length);
			Canvas.SetTop(button, length2);
			button.Visibility = Visibility.Visible;
			if (open)
			{
				PlaceMenu();
			}
		}
	}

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
		double width = ((FrameworkElement)(object)Core.OverlayWindow).Width;
		double height = ((FrameworkElement)(object)Core.OverlayWindow).Height;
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
		Settings instance = Settings.Instance;
		items.Children.Clear();
		items.Children.Add(Title($"version {BGCompanionPlugin.PluginVersion}"));
		items.Children.Add(Switch("Move & resize overlays", instance.editOverlays, delegate(bool on)
		{
			Settings.Instance.editOverlays = on;
			Log.Core.Info("overlay edit mode " + (on ? "on: drag to move, scroll to resize" : "off: positions locked"));
			Close();
		}, "Drag to move, scroll to resize"));
		items.Children.Add(Section("SHOW"));
		items.Children.Add(Switch("Player MMRs", instance.showTileLabels, delegate(bool on)
		{
			Settings.Instance.showTileLabels = on;
		}));
		items.Children.Add(Switch("Player levels", instance.showTierBadges, delegate(bool on)
		{
			Settings.Instance.showTierBadges = on;
		}));
		items.Children.Add(Switch("Tribes", instance.showTribes, delegate(bool on)
		{
			Settings.Instance.showTribes = on;
		}, null, "Tribes"));
		items.Children.Add(Switch("Dark Gift counter", instance.showDarkGiftCounter, delegate(bool on)
		{
			Settings.Instance.showDarkGiftCounter = on;
		}, null, "Dark Gift counter"));
		items.Children.Add(Switch("Opponent boards on hover", instance.showOpponentBoards, delegate(bool on)
		{
			Settings.Instance.showOpponentBoards = on;
		}, null, "Opponent boards"));
		items.Children.Add(Switch("Battle odds", instance.showBattleSim, delegate(bool on)
		{
			Settings.Instance.showBattleSim = on;
		}, "Win / tie / loss, opens on hover", "Battle odds"));
		items.Children.Add(Switch("Minion tiers", instance.showMinionTiers, delegate(bool on)
		{
			Settings.Instance.showMinionTiers = on;
		}, null, "Minion tiers"));
		items.Children.Add(Switch("Turn counter", instance.showTurnCounter, delegate(bool on)
		{
			Settings.Instance.showTurnCounter = on;
		}, null, "Minion tiers"));
		items.Children.Add(Section("LOOK"));
		items.Children.Add(Switch("Only what's needed", instance.smartOverlays, delegate(bool on)
		{
			Settings.Instance.smartOverlays = on;
		}, "Menu, shop and combat each show their own panels", null));
		items.Children.Add(Switch("Panels in one column", instance.dockColumn, delegate(bool on)
		{
			Settings.Instance.dockColumn = on;
		}, "Left-hand panels one under the other", null));
		items.Children.Add(Switch("Glass panels", instance.panelStyle == "glass", delegate(bool on)
		{
			Settings.Instance.panelStyle = on ? "glass" : "solid";
		}, "Lighter, see-through panels", null));
		items.Children.Add(Section("STATISTICS"));
		items.Children.Add(Switch("Top compositions", instance.showCompsPanel, delegate(bool on)
		{
			Settings.Instance.showCompsPanel = on;
		}, null, "Top compositions"));
		items.Children.Add(Switch("Match history", instance.sessionWindowOpen, delegate(bool on)
		{
			Settings.Instance.sessionWindowOpen = on;
			if (on)
			{
				SessionModule.OpenRequested = true;
			}
			else
			{
				SessionModule.CloseRequested = true;
			}
		}, null, "Match history"));
		items.Children.Add(Section("DUOS ONLY"));
		items.Children.Add(Switch("Team MMR", instance.showTeamPanel, delegate(bool on)
		{
			Settings.Instance.showTeamPanel = on;
		}, null, "Team MMR"));
		items.Children.Add(Switch("Partner's Dark Discovery", instance.showPartnerGifts, delegate(bool on)
		{
			Settings.Instance.showPartnerGifts = on;
		}, "Their choices, while you watch them", "Partner's Dark Discovery"));
		items.Children.Add(Section("ACTIONS"));
		items.Children.Add(ActionRow("Reset overlay positions", ResetPositions));
		items.Children.Add(ActionRow("Open stats page", delegate
		{
			StatsPage.Open();
		}));
		items.Children.Add(ActionRow("More settings", delegate
		{
			ToolsWindow.ShowWindow();
		}));
	}

	internal static void ResetPositions()
	{
		Settings instance = Settings.Instance;
		instance.tribesLeft = (instance.tribesTop = -1.0);
		instance.tribesScale = 1.0;
		instance.compsLeft = (instance.compsTop = -1.0);
		instance.compsScale = 1.0;
		instance.partnerGiftsLeft = (instance.partnerGiftsTop = -1.0);
		instance.partnerGiftsScale = 1.0;
		instance.sessionOverlayLeft = (instance.sessionOverlayTop = -1.0);
		instance.sessionScale = 1.0;
		instance.minionTiersX = -1.0;
		instance.minionTiersY = 0.004;
		instance.minionTiersScale = 1.0;
		instance.battleSimX = 0.5;
		instance.battleSimY = 0.055;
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
		border.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
		{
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
		border.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
		{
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

	private static Brush Frozen(Color c)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(c);
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
}
