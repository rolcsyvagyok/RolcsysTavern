using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

public class DarkGiftCounter
{
	private struct NativePoint
	{
		public int X;

		public int Y;
	}

	private const string ButtonCardId = "BG36_Button_DarkGift";

	private const int ZoneRemovedFromGame = 5;

	private const int TagLockVisual = 4414;

	private const int TagButtonSlot = 1438;

	private readonly PartnerButtonReader partnerReader = new PartnerButtonReader();

	private Dictionary<int, int> partnerTags;

	private DateTime lastPartnerRead = DateTime.MinValue;

	private int ownButtonSlot = 5;

	private string lastPartnerDump;

	private bool ownLocked;

	private int partnerButtonId;

	private int prevPartnerExhausted;

	private int partnerUsesSpent;

	private bool updatesWhileHiddenLogged;

	private bool partnerCountKnown;

	private readonly HoverTextReader hoverReader = new HoverTextReader();

	private bool wasHovering;

	private bool syncedThisHover;

	private DateTime lastHoverScan = DateTime.MinValue;

	private string captionOverride;

	private bool ownButtonSeen;

	private DateTime lastGoodPartnerRead = DateTime.MinValue;

	public static int? PendingPartnerUsesLeft;

	private const int TagExhausted = 43;

	private const int TagEntityId = 53;

	private const int MaxPips = 5;

	private readonly Border root;

	private readonly StackPanel badge;

	private bool mouseDown;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	private readonly StackPanel pips;

	private readonly TextBlock caption;

	private static readonly Brush CaptionLeft = Frozen(Color.FromRgb(226, 196, byte.MaxValue));

	private static readonly Brush CaptionNone = Frozen(Color.FromRgb(168, 174, 188));

	private readonly List<Polygon> pipDots = new List<Polygon>();

	private string lastTagDump;

	private string lastState;

	private static readonly Brush PipFill = Theme.Gold;

	private static readonly Brush PipRing = Frozen(Color.FromArgb(204, 168, 174, 188));

	private static readonly Brush PlateFill = Frozen(Color.FromArgb(180, 18, 20, 22));

	private static readonly Brush PlateLine = Theme.GoldLine;

	private static readonly Brush PipSpent = Frozen(Color.FromArgb(144, 42, 46, 49));

	private readonly Border plateInner;

	private string lastTeammateDump;

	public DarkGiftCounter()
	{
		pips = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			IsHitTestVisible = false
		};
		caption = new TextBlock
		{
			FontFamily = Theme.TitleFont,
			HorizontalAlignment = HorizontalAlignment.Center,
			TextAlignment = TextAlignment.Center,
			IsHitTestVisible = false,
			Effect = new DropShadowEffect
			{
				Color = Colors.Black,
				BlurRadius = 5.0,
				ShadowDepth = 0.0,
				Opacity = 1.0
			}
		};
		badge = new StackPanel
		{
			Orientation = Orientation.Vertical,
			IsHitTestVisible = false
		};
		badge.Children.Add(pips);
		badge.Children.Add(caption);
		for (int i = 0; i < 5; i++)
		{
			Polygon polygon = new Polygon
			{
				IsHitTestVisible = false,
				StrokeLineJoin = PenLineJoin.Round
			};
			pipDots.Add(polygon);
			pips.Children.Add(polygon);
		}
		plateInner = new Border
		{
			Child = badge,
			Background = PlateFill,
			BorderBrush = PlateLine,
			BorderThickness = new Thickness(1.0)
		};
		root = new Border
		{
			Background = Brushes.Transparent,
			Child = plateInner,
			Visibility = Visibility.Collapsed,
			ToolTip = "Dark Gift uses left"
		};
		root.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Shop);
		Panel.SetZIndex(root, 1000);
		EditMode.Register(root, "Dark Gift counter");
	}

	public void Clean()
	{
		EditMode.Unregister(root);
		Core.OverlayCanvas.Children.Remove(root);
		partnerReader.Reset();
		hoverReader.Reset();
	}

	public void Hide()
	{
		root.Visibility = Visibility.Collapsed;
	}

	public void Update()
	{
		if (!Track() && EditMode.Preview("Dark Gift counter") && Settings.Instance.showDarkGiftCounter)
		{
			captionOverride = null;
			Render(Settings.Instance.darkGiftMaxUses, locked: false);
		}
	}

	private bool Track()
	{
		if (!Settings.Instance.showDarkGiftCounter || !Core.Game.IsBattlegroundsMatch || Core.Game.IsInMenu)
		{
			Hide();
			if (partnerTags != null || lastPartnerRead != DateTime.MinValue)
			{
				partnerReader.Reset();
				partnerTags = null;
				partnerButtonId = 0;
				prevPartnerExhausted = 0;
				partnerUsesSpent = 0;
				updatesWhileHiddenLogged = false;
				partnerCountKnown = false;
				ownButtonSeen = false;
				lastGoodPartnerRead = DateTime.MinValue;
				wasHovering = false;
				syncedThisHover = false;
				hoverReader.Reset();
				lastPartnerRead = DateTime.MinValue;
			}
			return false;
		}
		if (Core.Game.IsBattlegroundsDuosMatch && (DateTime.Now - lastPartnerRead).TotalSeconds >= 1.0)
		{
			lastPartnerRead = DateTime.Now;
			Dictionary<int, int> dictionary = partnerReader.ReadButtonTags(ownButtonSlot);
			if (dictionary != null)
			{
				partnerTags = dictionary;
				lastGoodPartnerRead = DateTime.Now;
				LogPartnerTags(dictionary);
				TrackPartnerUses(dictionary);
			}
			else if ((DateTime.Now - lastGoodPartnerRead).TotalSeconds > 5.0)
			{
				partnerTags = null;
			}
		}
		int? pendingPartnerUsesLeft = PendingPartnerUsesLeft;
		if (pendingPartnerUsesLeft.HasValue)
		{
			PendingPartnerUsesLeft = null;
			partnerUsesSpent = Math.Max(0, Settings.Instance.darkGiftMaxUses - pendingPartnerUsesLeft.Value);
			partnerCountKnown = true;
			Log.DarkGift.Info($"partner: set to {pendingPartnerUsesLeft.Value} left from the Tools window");
		}
		captionOverride = null;
		int num;
		bool flag;
		if (Teammate.IsViewingTeammate())
		{
			string cardsSeen;
			object obj = Teammate.FindEntity("BG36_Button_DarkGift", out cardsSeen);
			if (obj != null)
			{
				LogTeammateTags(obj);
				num = Teammate.Tag(obj, Settings.Instance.darkGiftUsesTag);
				flag = Teammate.Tag(obj, 4414) == 1;
				LogState(string.Format("viewing teammate (HDT data): {0} left{1}", num, flag ? ", locked" : ""));
			}
			else
			{
				if (partnerTags == null)
				{
					LogState("viewing teammate: button not found (HDT partner cards: " + cardsSeen + ")");
					Hide();
					return false;
				}
				if (partnerTags.TryGetValue(Settings.Instance.darkGiftUsesTag, out var value))
				{
					num = value;
					flag = partnerTags.TryGetValue(4414, out var value2) && value2 == 1;
					LogState(string.Format("viewing teammate (memory, button): {0} left{1}", num, flag ? ", locked" : ""));
				}
				else
				{
					SyncFromHover();
					num = Math.Max(0, Settings.Instance.darkGiftMaxUses - partnerUsesSpent);
					flag = ownLocked;
					if (!partnerCountKnown && !flag)
					{
						captionOverride = "HOVER TO SYNC";
					}
					LogState(string.Format("viewing teammate (counted{0}): {1} left{2}", partnerCountKnown ? "" : ", not synced", num, flag ? ", locked" : ""));
				}
			}
		}
		else
		{
			Entity val;
			try
			{
				int me = Core.Game.Player.Id;
				val = (from e in Core.Game.Entities.Values
					where e.CardId == "BG36_Button_DarkGift" && Tags.Get(e, "CONTROLLER") == me && Tags.Get(e, "ZONE") != 5
					orderby e.Id descending
					select e).FirstOrDefault();
			}
			catch (InvalidOperationException)
			{
				return root.Visibility == Visibility.Visible;
			}
			if (val == null)
			{
				LogState("no Dark Discovery button");
				Hide();
				return false;
			}
			LogAllTags(val);
			num = Tags.Get(val, Settings.Instance.darkGiftUsesTag);
			flag = Tags.Get(val, 4414) == 1;
			int num2 = Tags.Get(val, 1438);
			if (num2 > 0)
			{
				ownButtonSlot = num2;
			}
			ownLocked = flag;
			ownButtonSeen = true;
			partnerTags = null;
			LogState(string.Format("button {0}: {1} left{2} (tag {3})", val.Id, num, flag ? ", locked" : "", Settings.Instance.darkGiftUsesTag));
		}
		Render(num, flag);
		return true;
	}

	private void Render(int usesLeft, bool locked)
	{
		bool flag = EditMode.On;
		// (Dims the content; the panel itself is faded in and out by OverlayLayout.)
		root.Child.Opacity = ((!flag && (locked || captionOverride != null)) ? 0.55 : 1.0);
		int num = Math.Min(5, Math.Max(Settings.Instance.darkGiftMaxUses, usesLeft));
		double width = ((FrameworkElement)(object)Core.OverlayWindow).Width;
		double height = ((FrameworkElement)(object)Core.OverlayWindow).Height;
		double num2 = Math.Max(8.0, height * 0.0125 * Settings.Instance.darkGiftLabelScale);
		for (int i = 0; i < 5; i++)
		{
			Polygon polygon = pipDots[i];
			if (i >= num)
			{
				polygon.Visibility = Visibility.Collapsed;
				continue;
			}
			bool num3 = i < usesLeft;
			polygon.Visibility = Visibility.Visible;
			polygon.Margin = new Thickness(num2 * 0.14, 0.0, num2 * 0.14, 0.0);
			if (num3)
			{
				polygon.Width = num2;
				polygon.Height = Theme.HexHeight(num2);
				polygon.Points = Theme.Hex(polygon.Width, polygon.Height);
				polygon.Fill = PipFill;
				polygon.Stroke = null;
				Polygon polygon2 = polygon;
				if (polygon2.Effect == null)
				{
					DropShadowEffect obj = new DropShadowEffect
					{
						Color = Theme.GoldColor,
						BlurRadius = num2 * 0.9,
						ShadowDepth = 0.0,
						Opacity = 0.9
					};
					Effect effect = obj;
					polygon2.Effect = obj;
				}
			}
			else
			{
				polygon.Width = num2;
				polygon.Height = Theme.HexHeight(num2);
				polygon.Points = Theme.Hex(polygon.Width, polygon.Height, 0.8);
				polygon.Fill = PipSpent;
				polygon.Stroke = PipRing;
				polygon.StrokeThickness = Math.Max(1.0, num2 * 0.09);
				polygon.Effect = null;
			}
		}
		string text = captionOverride ?? (locked ? "LOCKED" : null);
		caption.Text = text ?? "";
		caption.Visibility = ((text == null) ? Visibility.Collapsed : Visibility.Visible);
		caption.FontSize = Math.Max(8.0, num2 * 0.62);
		caption.Foreground = CaptionNone;
		caption.Margin = new Thickness(0.0, num2 * 0.15, 0.0, 0.0);
		badge.Margin = new Thickness(num2 * 0.45, num2 * 0.28, num2 * 0.45, num2 * 0.28);
		plateInner.CornerRadius = new CornerRadius(num2 * 0.9);
		root.ToolTip = ((usesLeft > 0) ? $"Dark Gift: {usesLeft} left" : "Dark Gift: none left");
		root.IsHitTestVisible = flag;
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, flag);
		root.Cursor = (flag ? Cursors.SizeAll : null);
		root.Visibility = Visibility.Visible;
		if (!dragging)
		{
			root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			double num4 = width / 2.0 + height * Settings.Instance.darkGiftBadgeX;
			Canvas.SetLeft(root, num4 - root.DesiredSize.Width / 2.0);
			Canvas.SetTop(root, height * Settings.Instance.darkGiftBadgeY);
		}
	}

	private void OnDown(object sender, MouseButtonEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			mouseDown = true;
			dragging = false;
			downMouse = e.GetPosition(Core.OverlayCanvas);
			downPos = new Point(Canvas.GetLeft(root), Canvas.GetTop(root));
			root.CaptureMouse();
			e.Handled = true;
		}
	}

	private void OnMove(object sender, MouseEventArgs e)
	{
		if (!mouseDown)
		{
			return;
		}
		if (e.LeftButton != MouseButtonState.Pressed)
		{
			OnUp(sender, null);
			return;
		}
		Point position = e.GetPosition(Core.OverlayCanvas);
		if (dragging || !(Math.Abs(position.X - downMouse.X) + Math.Abs(position.Y - downMouse.Y) < 4.0))
		{
			dragging = true;
			double width = ((FrameworkElement)(object)Core.OverlayWindow).Width;
			double height = ((FrameworkElement)(object)Core.OverlayWindow).Height;
			Point point = EditMode.Snap(root, downPos.X + position.X - downMouse.X, downPos.Y + position.Y - downMouse.Y, Canvas.GetLeft(root), Canvas.GetTop(root));
			double num = Math.Max(0.0, Math.Min(width - root.ActualWidth, point.X));
			double num2 = Math.Max(0.0, Math.Min(height - root.ActualHeight, point.Y));
			Canvas.SetLeft(root, num);
			Canvas.SetTop(root, num2);
			Settings.Instance.darkGiftBadgeX = (num + root.ActualWidth / 2.0 - width / 2.0) / height;
			Settings.Instance.darkGiftBadgeY = num2 / height;
		}
	}

	private void OnUp(object sender, MouseButtonEventArgs e)
	{
		if (mouseDown)
		{
			mouseDown = false;
			root.ReleaseMouseCapture();
			if (dragging)
			{
				dragging = false;
				Settings.Save();
				Log.DarkGift.Info($"counter moved to {Settings.Instance.darkGiftBadgeX:0.000}, {Settings.Instance.darkGiftBadgeY:0.000}");
			}
			if (e != null)
			{
				e.Handled = true;
			}
		}
	}

	private void OnWheel(object sender, MouseWheelEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			double darkGiftLabelScale = Settings.Instance.darkGiftLabelScale;
			double val = EditMode.SnapScale(root, darkGiftLabelScale, darkGiftLabelScale + ((e.Delta > 0) ? 0.1 : (-0.1)));
			Settings.Instance.darkGiftLabelScale = Math.Round(Math.Max(0.5, Math.Min(2.5, val)), 3);
			Settings.Save();
			e.Handled = true;
		}
	}

	private void LogTeammateTags(object mate)
	{
		try
		{
			if (!(mate.GetType().GetProperty("Tags")?.GetValue(mate) is IDictionary dictionary))
			{
				return;
			}
			List<string> list = new List<string>();
			foreach (DictionaryEntry item in dictionary)
			{
				list.Add($"{item.Key}={item.Value}");
			}
			string text = string.Join(", ", list.OrderBy((string p) => p));
			if (!(text == lastTeammateDump))
			{
				lastTeammateDump = text;
				Log.DarkGift.Info("Teammate Dark Discovery button tags: " + text);
			}
		}
		catch (Exception ex)
		{
			Log.DarkGift.Warn("Could not read teammate button tags: " + ex.Message);
		}
	}

	private void TrackPartnerUses(Dictionary<int, int> tags)
	{
		if (tags == null)
		{
			return;
		}
		int value;
		int num = (tags.TryGetValue(53, out value) ? value : 0);
		int value2;
		int num2 = (tags.TryGetValue(43, out value2) ? value2 : 0);
		int turnNumber = Core.Game.GetTurnNumber();
		bool flag = Teammate.IsViewingTeammate();
		if (num != partnerButtonId)
		{
			if (partnerButtonId != 0)
			{
				Log.DarkGift.Info($"partner: button entity changed {partnerButtonId} -> {num}");
			}
			else
			{
				if (!ownButtonSeen)
				{
					return;
				}
				int darkGiftUnlockTurn = Settings.Instance.darkGiftUnlockTurn;
				partnerCountKnown = ownLocked || (turnNumber > 0 && turnNumber <= darkGiftUnlockTurn);
				partnerUsesSpent = ((!ownLocked && num2 == 1) ? 1 : 0);
				Log.DarkGift.Info($"partner: tracking Dark Discovery uses from turn {turnNumber} (button entity {num}, exhausted={num2}, " + "your button " + (ownLocked ? "locked" : "unlocked") + ")");
				if (!partnerCountKnown)
				{
					Log.DarkGift.Warn("partner: tracking started mid-game; hover your partner's Dark Discovery button, or use Tools > partner uses left, to sync the count");
				}
			}
			partnerButtonId = num;
			prevPartnerExhausted = num2;
		}
		else if (num2 != prevPartnerExhausted)
		{
			if (!flag && !updatesWhileHiddenLogged)
			{
				updatesWhileHiddenLogged = true;
				Log.DarkGift.Info("partner: button copy updates while you're on your own board (good: no uses missed)");
			}
			if (prevPartnerExhausted == 0 && num2 == 1)
			{
				partnerUsesSpent++;
				Log.DarkGift.Info($"partner: used Dark Discovery on turn {turnNumber} (use #{partnerUsesSpent}), " + string.Format("{0} left{1}", Math.Max(0, Settings.Instance.darkGiftMaxUses - partnerUsesSpent), flag ? "" : ", seen while on your board"));
			}
			else
			{
				Log.DarkGift.Debug($"partner: button exhausted {prevPartnerExhausted} -> {num2} on turn {turnNumber}");
			}
			prevPartnerExhausted = num2;
		}
	}

	private void SyncFromHover()
	{
		if (!CursorOnButton())
		{
			if (wasHovering)
			{
				hoverReader.HoverEnded();
			}
			wasHovering = false;
			syncedThisHover = false;
			return;
		}
		if (!wasHovering)
		{
			Log.DarkGift.Debug("hover: cursor on your partner's Dark Discovery button");
		}
		wasHovering = true;
		if (syncedThisHover || (DateTime.Now - lastHoverScan).TotalSeconds < 0.5)
		{
			return;
		}
		lastHoverScan = DateTime.Now;
		int? num = hoverReader.ReadUsesLeft();
		if (num.HasValue)
		{
			syncedThisHover = true;
			int num2 = Math.Max(0, Settings.Instance.darkGiftMaxUses - num.Value);
			if (num2 != partnerUsesSpent || !partnerCountKnown)
			{
				Log.DarkGift.Info($"partner: synced from the tooltip: {num.Value} left (counted {Math.Max(0, Settings.Instance.darkGiftMaxUses - partnerUsesSpent)} before)");
			}
			partnerUsesSpent = num2;
			partnerCountKnown = true;
		}
	}

	[DllImport("user32.dll")]
	private static extern bool GetCursorPos(out NativePoint point);

	private static bool CursorOnButton()
	{
		if (!GetCursorPos(out var point))
		{
			return false;
		}
		Point point2;
		try
		{
			point2 = ((Visual)(object)Core.OverlayWindow).PointFromScreen(new Point(point.X, point.Y));
		}
		catch (InvalidOperationException)
		{
			return false;
		}
		double width = ((FrameworkElement)(object)Core.OverlayWindow).Width;
		double height = ((FrameworkElement)(object)Core.OverlayWindow).Height;
		double num = width / 2.0 + height * Settings.Instance.darkGiftHoverX;
		double num2 = height * Settings.Instance.darkGiftHoverY;
		double num3 = height * Settings.Instance.darkGiftHoverRadius;
		double num4 = point2.X - num;
		double num5 = point2.Y - num2;
		return num4 * num4 + num5 * num5 <= num3 * num3;
	}

	private void LogPartnerTags(Dictionary<int, int> tags)
	{
		string text = string.Join(", ", from t in tags
			orderby t.Key
			select $"{t.Key}={t.Value}");
		if (!(text == lastPartnerDump))
		{
			lastPartnerDump = text;
			Log.DarkGift.Debug("Partner Dark Discovery button tags (memory): " + text);
		}
	}

	private void LogState(string state)
	{
		if (!(state == lastState))
		{
			lastState = state;
			Log.DarkGift.Info("Dark Gift counter: " + state);
		}
	}

	private void LogAllTags(Entity button)
	{
		try
		{
			if (!(((object)button).GetType().GetProperty("Tags")?.GetValue(button) is IDictionary dictionary))
			{
				return;
			}
			List<string> list = new List<string>();
			foreach (DictionaryEntry item in dictionary)
			{
				list.Add($"{item.Key}({Convert.ToInt32(item.Key)})={item.Value}");
			}
			string text = string.Join(", ", list.OrderBy((string p) => p));
			if (!(text == lastTagDump))
			{
				lastTagDump = text;
				Log.DarkGift.Debug("Dark Discovery button tags: " + text);
			}
		}
		catch (Exception ex)
		{
			Log.DarkGift.Warn("Could not read Dark Discovery button tags: " + ex.Message);
		}
	}

	private static Brush Frozen(Color c)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(c);
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
}
