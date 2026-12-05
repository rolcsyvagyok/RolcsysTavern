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

		/// <summary>The name tag above the outline's top-left corner.</summary>
		public Border Tag;

		/// <summary>The "Hide" chip on the outline's top-right corner (null until needed).</summary>
		public Border HideChip;

		/// <summary>The size control ("−", grip, "+") under the outline's bottom-right corner (null until needed).</summary>
		public Border SizeChip;
	}

	/// <summary>The bar's "Hidden:" row (chips that bring a hidden overlay back) and what it shows now.</summary>
	private static WrapPanel hiddenRow;

	private static string hiddenKey;

	private static DateTime lastClick = DateTime.MinValue;

	/// <summary>Overlay clicks act on mouse-down (mouse-up was sometimes lost over the game), with a repeat guard.</summary>
	private static bool ClickOk()
	{
		if ((DateTime.Now - lastClick).TotalMilliseconds < 400.0)
		{
			return false;
		}
		lastClick = DateTime.Now;
		return true;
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
		list.Add(new Rect(0.0, 0.0, Core.OverlayWindow.ViewWidth, Core.OverlayWindow.ViewHeight));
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
		Rect rect = new Rect(0.0, 0.0, Core.OverlayWindow.ViewWidth, Core.OverlayWindow.ViewHeight);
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
			if (entry.SizeChip != null)
			{
				Core.OverlayCanvas.Children.Remove(entry.SizeChip);
			}
			if (entry.HideChip != null)
			{
				Core.OverlayCanvas.Children.Remove(entry.HideChip);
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
			foreach (Entry e in entries)
			{
				if (e.HideChip != null)
				{
					e.HideChip.Visibility = Visibility.Collapsed;
				}
				if (e.SizeChip != null)
				{
					e.SizeChip.Visibility = Visibility.Collapsed;
				}
			}
			return;
		}
		Build();
		layer.Visibility = Visibility.Visible;
		layer.Width = Core.OverlayWindow.ViewWidth;
		layer.Height = Core.OverlayWindow.ViewHeight;
		foreach (Entry entry in entries)
		{
			if (entry.Box == null)
			{
				entry.Box = MakeBox(entry.Name, out entry.Note, out entry.Tag);
				layer.Children.Add(entry.Box);
			}
			FrameworkElement element = entry.Element;
			if (entry.HideChip != null)
			{
				entry.HideChip.Visibility = Visibility.Collapsed;
			}
			if (entry.SizeChip != null)
			{
				entry.SizeChip.Visibility = Visibility.Collapsed;
			}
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
			// "Hide" chip above the outline's top-right corner (not for the ⚙ button: it is the way back).
			if (flag && Hiding.ForOverlay(entry.Name).Count > 0)
			{
				if (entry.HideChip == null)
				{
					entry.HideChip = MakeHideChip(entry.Name);
				}
				entry.HideChip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
				double cw = entry.HideChip.DesiredSize.Width, ch = entry.HideChip.DesiredSize.Height;
				// Right-aligned with the box, but never over the name tag (small boxes: MMR badges, Dark Gifts).
				double tagRight = rect.X - 4.0 + (entry.Tag?.ActualWidth ?? 0.0);
				double x = Math.Max(rect.Right + 4.0 - cw, tagRight + 4.0);
				double y = rect.Y - 3.0 - ch;
				if (y < 0.0)
				{
					// Box at the top edge (battle odds, minion list): no room above, so inside its top-right corner.
					y = rect.Y + 2.0;
					x = rect.Right - 2.0 - cw;
				}
				Canvas.SetLeft(entry.HideChip, Math.Max(0.0, Math.Min(Core.OverlayWindow.ViewWidth - cw, x)));
				Canvas.SetTop(entry.HideChip, Math.Max(0.0, y));
				entry.HideChip.Visibility = Visibility.Visible;
			}
			// Resize handle on the outline's bottom-right corner.
			if (flag)
			{
				if (entry.SizeChip == null)
				{
					entry.SizeChip = MakeSizeChip(entry);
				}
				double hx = rect.Right + 3.0 - 7.0, hy = rect.Bottom + 3.0 - 7.0;
				Canvas.SetLeft(entry.SizeChip, Math.Max(0.0, Math.Min(Core.OverlayWindow.ViewWidth - 14.0, hx)));
				Canvas.SetTop(entry.SizeChip, Math.Max(0.0, Math.Min(Core.OverlayWindow.ViewHeight - 14.0, hy)));
				entry.SizeChip.Visibility = Visibility.Visible;
			}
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
		UpdateHiddenRow();
		bar.Visibility = Visibility.Visible;
		bar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		Canvas.SetLeft(bar, (Core.OverlayWindow.ViewWidth - bar.DesiredSize.Width) / 2.0);
		Canvas.SetTop(bar, Core.OverlayWindow.ViewHeight * 0.4 - bar.DesiredSize.Height / 2.0);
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
			if (entry.HideChip != null)
			{
				Core.OverlayCanvas.Children.Remove(entry.HideChip);
				entry.HideChip = null;
			}
			if (entry.SizeChip != null)
			{
				Core.OverlayCanvas.Children.Remove(entry.SizeChip);
				entry.SizeChip = null;
			}
		}
		hiddenRow = null;
		hiddenKey = null;
	}

	private static Border MakeHideChip(string name)
	{
		var text = new StackPanel { Orientation = Orientation.Horizontal };
		text.Children.Add(new TextBlock
		{
			// (Segoe MDL2's ✕, the comps panel's hide icon too; the "Hide" eye  is missing from Windows 10's font.)
			Text = "",
			FontFamily = Theme.GlyphFont,
			FontSize = 11.0,
			Foreground = Brushes.White,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 1.0, 5.0, 0.0)
		});
		text.Children.Add(new TextBlock
		{
			Text = "Hide",
			FontFamily = Theme.Ui,
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold,
			Foreground = Brushes.White,
			VerticalAlignment = VerticalAlignment.Center
		});
		var chip = new Border
		{
			Background = TagFill,
			BorderBrush = BoxLine,
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(6.0, 1.0, 7.0, 2.0),
			Cursor = Cursors.Hand,
			Child = text,
			ToolTip = "Hide " + string.Join(" and ", Hiding.ForOverlay(name).Select(i => i.Label)) + " (bring it back from \"Hidden\" in this bar, or the ⚙ menu)",
			Visibility = Visibility.Collapsed
		};
		chip.MouseEnter += delegate { chip.Background = HideHover; };
		chip.MouseLeave += delegate { chip.Background = TagFill; };
		chip.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			e.Handled = true;
			if (ClickOk())
			{
				Hiding.HideOverlay(name);
				chip.Visibility = Visibility.Collapsed;
			}
		};
		Core.OverlayCanvas.Children.Add(chip);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)chip, true);
		Panel.SetZIndex(chip, 1094);
		return chip;
	}

	/// <summary>
	/// The resize handle: a small square on the outline's bottom-right corner. Drag it out to make the panel bigger,
	/// in to make it smaller, like a window's corner. Only the mouse wheel resized before, and the corner did
	/// nothing. The drag is turned into wheel notches for the panel (about 0.1 scale each), so its own resize code
	/// (limits, snapping, saving) does the work.
	/// </summary>
	private static Border MakeSizeChip(Entry entry)
	{
		var handle = new Border
		{
			Width = 14.0,
			Height = 14.0,
			Background = Brushes.White,
			BorderBrush = BoxLine,
			BorderThickness = new Thickness(2.0),
			CornerRadius = new CornerRadius(2.0),
			Cursor = Cursors.SizeNWSE,
			ToolTip = "Drag to resize",
			Visibility = Visibility.Collapsed
		};
		Point start = default(Point);
		double startScale = 1.0, startSize = 1.0;
		int stepsDone = 0;
		handle.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			e.Handled = true;
			var el = entry.Element;
			Rect? r = Bounds(el);
			if (!r.HasValue || el.ActualWidth <= 0.0)
			{
				return;
			}
			start = e.GetPosition(Core.OverlayCanvas);
			startSize = Math.Max(20.0, r.Value.Width + r.Value.Height);
			startScale = Math.Max(0.1, r.Value.Width / el.ActualWidth);
			stepsDone = 0;
			handle.CaptureMouse();
		};
		handle.MouseMove += delegate(object s, MouseEventArgs e)
		{
			if (!handle.IsMouseCaptured)
			{
				return;
			}
			if (e.LeftButton != MouseButtonState.Pressed)
			{
				handle.ReleaseMouseCapture();
				return;
			}
			Point p = e.GetPosition(Core.OverlayCanvas);
			// The new size the corner asks for, as a scale, and how many 0.1 steps that is from where it started.
			double factor = Math.Max(0.2, 1.0 + (p.X - start.X + p.Y - start.Y) / startSize);
			int wanted = (int)Math.Round(startScale * (factor - 1.0) / 0.1);
			while (stepsDone != wanted)
			{
				int step = Math.Sign(wanted - stepsDone);
				Resize(entry.Element, step);
				stepsDone += step;
			}
		};
		handle.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
		{
			e.Handled = true;
			handle.ReleaseMouseCapture();
		};
		handle.MouseEnter += delegate { handle.Background = BoxLine; };
		handle.MouseLeave += delegate { handle.Background = Brushes.White; };
		Core.OverlayCanvas.Children.Add(handle);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)handle, true);
		Panel.SetZIndex(handle, 1095);
		return handle;
	}

	private static readonly Brush SizeHover = Theme.Frozen(Color.FromArgb(120, 255, 255, 255));

	/// <summary>
	/// One resize step for a panel: a wheel notch (up = bigger) sent to the panel, or, if nothing there takes it,
	/// to the parts inside it (Team MMR listens on its inner card).
	/// </summary>
	private static void Resize(FrameworkElement element, int sign)
	{
		if (element == null || sign == 0)
		{
			return;
		}
		bool Send(UIElement target)
		{
			var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, sign * 120) { RoutedEvent = UIElement.PreviewMouseWheelEvent, Source = target };
			target.RaiseEvent(args);
			return args.Handled;
		}
		if (Send(element))
		{
			Touch(element);
			return;
		}
		var queue = new Queue<DependencyObject>();
		queue.Enqueue(element);
		int seen = 0;
		while (queue.Count > 0 && seen < 400)
		{
			var node = queue.Dequeue();
			int n = VisualTreeHelper.GetChildrenCount(node);
			for (int i = 0; i < n; i++)
			{
				var child = VisualTreeHelper.GetChild(node, i);
				seen++;
				if (child is UIElement ui && Send(ui))
				{
					Touch(element);
					return;
				}
				queue.Enqueue(child);
			}
		}
	}

	private static readonly Brush HideHover =Theme.Frozen(Color.FromArgb(240, 196, 52, 72));

	/// <summary>The bar's "Hidden:" row: one chip per hidden overlay; a click brings it back.</summary>
	private static void UpdateHiddenRow()
	{
		if (hiddenRow == null)
		{
			return;
		}
		var hidden = Hiding.Hidden();
		string key = string.Join("|", hidden.Select(h => h.Label));
		if (key == hiddenKey)
		{
			return;
		}
		hiddenKey = key;
		hiddenRow.Children.Clear();
		hiddenRow.Visibility = hidden.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
		if (hidden.Count == 0)
		{
			return;
		}
		hiddenRow.Children.Add(new TextBlock
		{
			Text = "Hidden:",
			FontFamily = Theme.Ui,
			FontSize = 13.0,
			Foreground = Theme.Muted,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 3.0, 4.0, 3.0)
		});
		foreach (var item in hidden)
		{
			var h = item;
			var chip = new Border
			{
				Padding = new Thickness(8.0, 2.0, 9.0, 3.0),
				Margin = new Thickness(3.0),
				CornerRadius = new CornerRadius(10.0),
				Background = Theme.Frozen(Color.FromArgb(90, 0, 0, 0)),
				BorderBrush = Theme.Gold,
				BorderThickness = new Thickness(1.0),
				Cursor = Cursors.Hand,
				ToolTip = "Show " + h.Label + " again",
				Child = new TextBlock
				{
					Text = "+ " + h.Label,
					FontFamily = Theme.Ui,
					FontSize = 12.0,
					Foreground = Theme.Text
				}
			};
			chip.MouseEnter += delegate { chip.Opacity = 0.8; };
			chip.MouseLeave += delegate { chip.Opacity = 1.0; };
			chip.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
			{
				e.Handled = true;
				if (ClickOk())
				{
					Hiding.Set(h, true, "Move & resize Hidden row");
					if (Hiding.Hidden().Count == 0)
					{
						Settings.Instance.hideAllRestore = "";
						Settings.Save();
					}
				}
			};
			hiddenRow.Children.Add(chip);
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
			string[] array = new string[3] { "Drag a blue box to move it; drag its bottom-right corner (or scroll over it) to resize.", "Pink lines show when things line up.", "\"Hide\" on a box hides it; click it under Hidden to bring it back." };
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
			done.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
			{
				if (!ClickOk())
				{
					e.Handled = true;
					return;
				}
				Settings.Instance.editOverlays = false;
				Settings.Save();
				Log.Core.Info("overlay edit mode off (Done)");
				e.Handled = true;
			};
			hiddenRow = new WrapPanel
			{
				HorizontalAlignment = HorizontalAlignment.Center,
				MaxWidth = 560.0,
				Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
				Visibility = Visibility.Collapsed
			};
			hiddenKey = null;
			stackPanel.Children.Add(hiddenRow);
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

	private static Border MakeBox(string name, out TextBlock note, out Border tag)
	{
		note = new TextBlock
		{
			FontFamily = Theme.Ui,
			FontSize = 11.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			Background = GuideBrush,
			Padding = new Thickness(5.0, 1.0, 5.0, 2.0),
			// Below the box: the top-right corner holds the "Hide" chip.
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(0.0, 0.0, -1.0, -20.0),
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
		tag = element;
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
