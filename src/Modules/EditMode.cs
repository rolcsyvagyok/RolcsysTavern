using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

public static class EditMode
{
	private class Entry
	{
		public FrameworkElement Element;

		public string Name;

		public Border Box;

		public TextBlock Note;
	}

	private static readonly Brush BoxFill = Theme.Frozen(Color.FromArgb(72, 60, 120, 216));

	private static readonly Brush BoxLine = Theme.Frozen(Color.FromArgb(224, 110, 164, byte.MaxValue));

	private static readonly Brush TagFill = Theme.Frozen(Color.FromArgb(230, 42, 92, 184));

	private static readonly Brush GuideBrush = Theme.Frozen(Color.FromRgb(byte.MaxValue, 59, 154));

	private const double SnapDistance = 8.0;

	private static Canvas guides;

	private static FrameworkElement active;

	private static DateTime activeUntil = DateTime.MinValue;

	private static readonly List<Entry> entries = new List<Entry>();

	private static Canvas layer;

	private static Border bar;

	public static string Highlighted;

	public static bool On
	{
		get
		{
			if (Settings.Instance.editOverlays)
			{
				return InBattlegrounds();
			}
			return false;
		}
	}

	private static Rect? Bounds(FrameworkElement el)
	{
		try
		{
			if (el == null || !el.IsVisible || el.ActualWidth <= 0.0)
			{
				return null;
			}
			return el.TransformToVisual(Core.OverlayCanvas).TransformBounds(new Rect(0.0, 0.0, el.ActualWidth, el.ActualHeight));
		}
		catch (InvalidOperationException)
		{
			return null;
		}
	}

	private static List<Rect> Targets(FrameworkElement except)
	{
		List<Rect> list = (from e in entries
			where e.Element != except
			select Bounds(e.Element) into r
			where r.HasValue
			select r.Value).ToList();
		list.Add(new Rect(0.0, 0.0, ((FrameworkElement)(object)Core.OverlayWindow).Width, ((FrameworkElement)(object)Core.OverlayWindow).Height));
		return list;
	}

	public static Point Snap(FrameworkElement el, double left, double top, double curLeft, double curTop)
	{
		if (!On)
		{
			return new Point(left, top);
		}
		Rect? rect = Bounds(el);
		if (!rect.HasValue)
		{
			return new Point(left, top);
		}
		Rect value = rect.Value;
		value.Offset(left - curLeft, top - curTop);
		List<Rect> targets = Targets(el);
		double num = Best((Rect t) => new double[3]
		{
			t.Left,
			t.Left + t.Width / 2.0,
			t.Right
		}, new double[3]
		{
			value.Left,
			value.Left + value.Width / 2.0,
			value.Right
		});
		double num2 = Best((Rect t) => new double[3]
		{
			t.Top,
			t.Top + t.Height / 2.0,
			t.Bottom
		}, new double[3]
		{
			value.Top,
			value.Top + value.Height / 2.0,
			value.Bottom
		});
		value.Offset(num, num2);
		Touch(el);
		ShowGuides(el, value);
		return new Point(left + num, top + num2);
		double Best(Func<Rect, double[]> edges, double[] mine)
		{
			double num3 = double.MaxValue;
			foreach (Rect item in targets)
			{
				double[] array = edges(item);
				foreach (double num4 in array)
				{
					foreach (double num5 in mine)
					{
						double num6 = num4 - num5;
						if (Math.Abs(num6) <= 8.0 && Math.Abs(num6) < Math.Abs(num3))
						{
							num3 = num6;
						}
					}
				}
			}
			if (num3 != double.MaxValue)
			{
				return num3;
			}
			return 0.0;
		}
	}

	public static double SnapScale(FrameworkElement el, double current, double proposed)
	{
		Touch(el);
		if (!On || current <= 0.0)
		{
			return proposed;
		}
		Rect? rect = Bounds(el);
		if (!rect.HasValue || rect.Value.Width <= 0.0)
		{
			return proposed;
		}
		double num = rect.Value.Width / current;
		double result = proposed;
		double num2 = 0.05;
		foreach (Rect item in from e in entries
			where e.Element != el
			select Bounds(e.Element) into r
			where r.HasValue
			select r.Value)
		{
			double num3 = item.Width / num;
			if (Math.Abs(num3 - proposed) < num2)
			{
				num2 = Math.Abs(num3 - proposed);
				result = num3;
			}
		}
		return result;
	}

	public static void Touch(FrameworkElement el)
	{
		active = el;
		activeUntil = DateTime.Now.AddSeconds(1.5);
	}

	private static void ShowGuides(FrameworkElement el, Rect me)
	{
		if (guides == null)
		{
			return;
		}
		guides.Children.Clear();
		List<(Entry, Rect?)> list = (from e in entries
			where e.Element != el
			select (Entry: e, Rect: Bounds(e.Element)) into tuple
			where tuple.Rect.HasValue
			select tuple).ToList();
		Rect rect = new Rect(0.0, 0.0, ((FrameworkElement)(object)Core.OverlayWindow).Width, ((FrameworkElement)(object)Core.OverlayWindow).Height);
		foreach (Rect item3 in list.Select<(Entry, Rect?), Rect>(((Entry Entry, Rect? Rect) tuple) => tuple.Rect.Value).Concat(new Rect[1] { rect }).ToList())
		{
			bool flag = item3 == rect;
			double[] array = new double[3]
			{
				item3.Left,
				item3.Left + item3.Width / 2.0,
				item3.Right
			};
			foreach (double x in array)
			{
				if (new double[3]
				{
					me.Left,
					me.Left + me.Width / 2.0,
					me.Right
				}.Any((double m) => Math.Abs(m - x) <= 0.75))
				{
					double num2 = (flag ? 0.0 : Math.Min(item3.Top, me.Top));
					double num3 = (flag ? rect.Height : Math.Max(item3.Bottom, me.Bottom));
					AddLine(x, num2, 1.0, num3 - num2);
				}
			}
			array = new double[3]
			{
				item3.Top,
				item3.Top + item3.Height / 2.0,
				item3.Bottom
			};
			foreach (double y in array)
			{
				if (new double[3]
				{
					me.Top,
					me.Top + me.Height / 2.0,
					me.Bottom
				}.Any((double m) => Math.Abs(m - y) <= 0.75))
				{
					double num4 = (flag ? 0.0 : Math.Min(item3.Left, me.Left));
					double num5 = (flag ? rect.Width : Math.Max(item3.Right, me.Right));
					AddLine(num4, y, num5 - num4, 1.0);
				}
			}
		}
		Entry entry = entries.FirstOrDefault((Entry e) => e.Element == el);
		foreach (Entry entry2 in entries)
		{
			if (entry2.Note != null)
			{
				entry2.Note.Text = "";
				entry2.Note.Visibility = Visibility.Collapsed;
			}
		}
		foreach (var item4 in list)
		{
			Entry item = item4.Item1;
			Rect? item2 = item4.Item2;
			Rect value = item2.Value;
			bool flag2 = Math.Abs(value.Width - me.Width) < 1.5;
			bool flag3 = Math.Abs(value.Height - me.Height) < 1.5;
			if (flag2 || flag3)
			{
				string text = ((flag2 && flag3) ? "same size" : (flag2 ? "same width" : "same height"));
				SetNote(item, text);
				SetNote(entry, text);
			}
		}
	}

	private static void SetNote(Entry entry, string text)
	{
		if (entry?.Note != null)
		{
			entry.Note.Text = text;
			entry.Note.Visibility = Visibility.Visible;
		}
	}

	private static void AddLine(double x, double y, double w, double h)
	{
		Rectangle element = new Rectangle
		{
			Width = Math.Max(1.0, w),
			Height = Math.Max(1.0, h),
			Fill = GuideBrush,
			Opacity = 0.95
		};
		Canvas.SetLeft(element, Math.Round(x) - ((w <= 1.0) ? 0.5 : 0.0));
		Canvas.SetTop(element, Math.Round(y) - ((h <= 1.0) ? 0.5 : 0.0));
		guides.Children.Add(element);
	}

	public static bool Preview(string name)
	{
		if (!On)
		{
			if (Highlighted == name)
			{
				return InBattlegrounds();
			}
			return false;
		}
		return true;
	}

	public static bool InBattlegrounds()
	{
		try
		{
			GameV2 game = Core.Game;
			if (game.IsBattlegroundsMatch && !game.IsInMenu)
			{
				return true;
			}
			return ((object)game).GetType().GetProperty("CurrentMode")?.GetValue(game)?.ToString() == "BACON";
		}
		catch
		{
			return false;
		}
	}

	public static void Register(FrameworkElement element, string name)
	{
		if (element != null && !entries.Any((Entry e) => e.Element == element))
		{
			entries.Add(new Entry
			{
				Element = element,
				Name = name
			});
		}
	}

	public static void Unregister(FrameworkElement element)
	{
		Entry entry = entries.FirstOrDefault((Entry e) => e.Element == element);
		if (entry != null)
		{
			if (entry.Box != null)
			{
				layer?.Children.Remove(entry.Box);
			}
			entries.Remove(entry);
		}
	}

	public static void Update()
	{
		bool flag = On;
		if (!flag && (Highlighted == null || !InBattlegrounds()))
		{
			if (layer != null)
			{
				layer.Visibility = Visibility.Collapsed;
			}
			if (bar != null)
			{
				bar.Visibility = Visibility.Collapsed;
			}
			return;
		}
		Build();
		layer.Visibility = Visibility.Visible;
		layer.Width = ((FrameworkElement)(object)Core.OverlayWindow).Width;
		layer.Height = ((FrameworkElement)(object)Core.OverlayWindow).Height;
		foreach (Entry entry in entries)
		{
			if (entry.Box == null)
			{
				entry.Box = MakeBox(entry.Name, out entry.Note);
				layer.Children.Add(entry.Box);
			}
			FrameworkElement element = entry.Element;
			if ((!flag && entry.Name != Highlighted) || !element.IsVisible || element.ActualWidth <= 0.0)
			{
				entry.Box.Visibility = Visibility.Collapsed;
				continue;
			}
			Rect rect;
			try
			{
				rect = element.TransformToVisual(Core.OverlayCanvas).TransformBounds(new Rect(0.0, 0.0, element.ActualWidth, element.ActualHeight));
			}
			catch (InvalidOperationException)
			{
				entry.Box.Visibility = Visibility.Collapsed;
				continue;
			}
			entry.Box.Width = rect.Width + 6.0;
			entry.Box.Height = rect.Height + 6.0;
			Canvas.SetLeft(entry.Box, rect.X - 3.0);
			Canvas.SetTop(entry.Box, rect.Y - 3.0);
			entry.Box.Visibility = Visibility.Visible;
		}
		if (flag && active != null && DateTime.Now < activeUntil)
		{
			Rect? rect2 = Bounds(active);
			if (rect2.HasValue)
			{
				Rect valueOrDefault = rect2.GetValueOrDefault();
				ShowGuides(active, valueOrDefault);
				goto IL_02a4;
			}
		}
		if (guides.Children.Count > 0 || active != null)
		{
			guides.Children.Clear();
			foreach (Entry entry2 in entries)
			{
				if (entry2.Note != null)
				{
					entry2.Note.Visibility = Visibility.Collapsed;
				}
			}
			active = null;
		}
		goto IL_02a4;
		IL_02a4:
		if (!flag)
		{
			bar.Visibility = Visibility.Collapsed;
			return;
		}
		bar.Visibility = Visibility.Visible;
		bar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		Canvas.SetLeft(bar, (((FrameworkElement)(object)Core.OverlayWindow).Width - bar.DesiredSize.Width) / 2.0);
		Canvas.SetTop(bar, ((FrameworkElement)(object)Core.OverlayWindow).Height * 0.4 - bar.DesiredSize.Height / 2.0);
	}

	public static void Clean()
	{
		if (layer != null)
		{
			Core.OverlayCanvas.Children.Remove(layer);
		}
		if (bar != null)
		{
			Core.OverlayCanvas.Children.Remove(bar);
		}
		layer = null;
		bar = null;
		guides = null;
		foreach (Entry entry in entries)
		{
			entry.Box = null;
		}
	}

	private static void Build()
	{
		if (layer == null)
		{
			layer = new Canvas
			{
				IsHitTestVisible = false
			};
			guides = new Canvas
			{
				IsHitTestVisible = false
			};
			Panel.SetZIndex(guides, 10);
			layer.Children.Add(guides);
			Core.OverlayCanvas.Children.Add(layer);
			Panel.SetZIndex(layer, 1090);
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(26.0, 16.0, 26.0, 18.0),
				HorizontalAlignment = HorizontalAlignment.Center
			};
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
			};
			FrameworkElement frameworkElement = Theme.Emblem(22.0);
			frameworkElement.VerticalAlignment = VerticalAlignment.Center;
			frameworkElement.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
			stackPanel2.Children.Add(frameworkElement);
			stackPanel2.Children.Add(new TextBlock
			{
				Text = "MOVE & RESIZE",
				FontFamily = Theme.TitleFont,
				FontSize = 24.0,
				Foreground = Theme.Gold,
				VerticalAlignment = VerticalAlignment.Center,
				Effect = new DropShadowEffect
				{
					Color = Theme.GoldColor,
					BlurRadius = 10.0,
					ShadowDepth = 0.0,
					Opacity = 0.6
				}
			});
			stackPanel.Children.Add(stackPanel2);
			string[] array = new string[2] { "Drag a blue box to move it, scroll over it to resize.", "Pink lines show when things line up." };
			foreach (string text in array)
			{
				stackPanel.Children.Add(new TextBlock
				{
					Text = text,
					FontFamily = Theme.Ui,
					FontSize = 14.0,
					Foreground = Theme.Text,
					HorizontalAlignment = HorizontalAlignment.Center,
					Margin = new Thickness(0.0, 1.0, 0.0, 1.0)
				});
			}
			Border done = new Border
			{
				Background = Theme.Gold,
				Padding = new Thickness(40.0, 7.0, 40.0, 8.0),
				Cursor = Cursors.Hand,
				CornerRadius = new CornerRadius(3.0),
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
				Effect = new DropShadowEffect
				{
					Color = Theme.GoldColor,
					BlurRadius = 16.0,
					ShadowDepth = 0.0,
					Opacity = 0.8
				},
				Child = new TextBlock
				{
					Text = "Done",
					FontFamily = Theme.Ui,
					FontSize = 17.0,
					FontWeight = FontWeights.Bold,
					Foreground = Theme.Frozen(Color.FromRgb(28, 32, 34))
				}
			};
			done.MouseEnter += delegate
			{
				done.Opacity = 0.85;
			};
			done.MouseLeave += delegate
			{
				done.Opacity = 1.0;
			};
			done.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
			{
				Settings.Instance.editOverlays = false;
				Settings.Save();
				Log.Core.Info("overlay edit mode off (Done)");
				e.Handled = true;
			};
			stackPanel.Children.Add(done);
			Border content = new Border
			{
				Child = stackPanel,
				BorderBrush = Theme.Gold,
				BorderThickness = new Thickness(0.0, 2.0, 0.0, 0.0)
			};
			bar = new Border
			{
				Background = Brushes.Transparent,
				Child = Theme.Shell(content, double.NaN, Theme.Header)
			};
			Core.OverlayCanvas.Children.Add(bar);
			OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)bar, true);
			Panel.SetZIndex(bar, 1095);
		}
	}

	private static Border MakeBox(string name, out TextBlock note)
	{
		note = new TextBlock
		{
			FontFamily = Theme.Ui,
			FontSize = 11.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			Background = GuideBrush,
			Padding = new Thickness(5.0, 1.0, 5.0, 2.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, -20.0, -1.0, 0.0),
			Visibility = Visibility.Collapsed
		};
		Border element = new Border
		{
			Background = TagFill,
			Padding = new Thickness(6.0, 1.0, 6.0, 2.0),
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(-1.0, -20.0, 0.0, 0.0),
			Child = new TextBlock
			{
				Text = name,
				FontFamily = Theme.Ui,
				FontSize = 11.0,
				FontWeight = FontWeights.SemiBold,
				Foreground = Brushes.White
			}
		};
		Path element2 = new Path
		{
			Data = Geometry.Parse("M 12,0 L 12,12 L 0,12 Z"),
			Fill = BoxLine,
			Width = 12.0,
			Height = 12.0,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(0.0, 0.0, 1.0, 1.0)
		};
		Grid grid = new Grid();
		grid.Children.Add(element);
		grid.Children.Add(element2);
		grid.Children.Add(note);
		return new Border
		{
			Background = BoxFill,
			BorderBrush = BoxLine,
			BorderThickness = new Thickness(1.5),
			Child = grid,
			IsHitTestVisible = false,
			Effect = new DropShadowEffect
			{
				Color = Color.FromRgb(60, 120, 216),
				BlurRadius = 10.0,
				ShadowDepth = 0.0,
				Opacity = 0.7
			}
		};
	}
}
