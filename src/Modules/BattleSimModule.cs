using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>The battle odds panel (the boards are taken and simulated by <see cref="BattleCapture"/>).</summary>
public class BattleSimModule : Module
{
	private FrameworkElement root;

	private string shownKey;

	private bool mouseDown;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	private const string EditName = "Battle odds";

	public override string Name => "Battle simulator";

	public override ModuleLog Log => BGCompanion.Log.Tier7;

	public override bool EnabledInSettings => Settings.Instance.showBattleSim;

	public static SimResult Current => BattleCapture.Current;

	protected override void OnStart()
	{
		BattleCapture.Init();
		BattleCapture.Updated += Refresh;
		// Downloads and unpacking run off the UI thread.
		_ = System.Threading.Tasks.Task.Run(() => SimRuntime.EnsureAsync(checkForUpdate: true));
	}

	protected override void OnStop()
	{
		BattleCapture.Updated -= Refresh;
		RemovePanel();
		Simulator.Stop();
	}

	protected override void OnHide()
	{
		RemovePanel();
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		BattleCapture.Tick();
		if (!game.IsBattlegroundsMatch || game.IsInMenu)
		{
			RemovePanel();
			if (game.IsInMenu && !SimRuntime.Busy && !SimRuntime.Ready && DateTime.Now > nextSetupTry)
			{
				nextSetupTry = DateTime.Now.AddMinutes(10);
				_ = System.Threading.Tasks.Task.Run(() => SimRuntime.EnsureAsync(checkForUpdate: true));
			}
			return;
		}
		// Start Node early in the game so the first fight is not slowed by loading.
		Simulator.EnsureStarted();
		bool show = Current != null || EditMode.Preview(EditName);
		if (!show)
		{
			RemovePanel();
			return;
		}
		ShowPanel();
	}

	private static DateTime nextSetupTry = DateTime.MinValue;

	// ------------------------------------------------------------------ panel
	// Like HDT's Bob's Buddy: a thin status bar that stays out of the way; the odds open while the mouse is over it.

	private Grid table;

	private TextBlock status;

	private TextBlock notes;

	private Border notesBox;

	private Border bar;

	private Border dealtBox, takenBox;

	private TextBlock dealtValue, takenValue;

	private bool expanded;

	private void Refresh()
	{
		shownKey = null;
	}

	private void ShowPanel()
	{
		var r = Current;
		bool combat = Tier7Data.InCombat();
		if (root == null)
		{
			Build();
		}
		bool hover = Hovered();
		bool editing = Settings.Instance.editOverlays;
		bool always = Settings.Instance.battleSimAlwaysOpen;
		bool open = hover || always || EditMode.Preview(EditName);
		bool inShop = !combat && !editing;
		// In the shop the last fight's odds stay as the thin bar (minimised) and open when hovered, like in combat.
		var wanted = Visibility.Visible;
		if (inShop && (r == null || r.Error != null))
		{
			wanted = Visibility.Hidden;
		}
		if (root.Visibility != wanted)
		{
			root.Visibility = wanted;
		}
		string key = (r == null ? "edit" : $"{r.Done}|{r.Error}|{r.Win:F3}|{r.Tie:F3}|{r.Loss:F3}|{r.WinLethal:F3}|{r.LossLethal:F3}|{r.DamageWon:F1}|{r.DamageLost:F1}|{r.MinDamageWon}-{r.MaxDamageWon}|{r.MinDamageLost}-{r.MaxDamageLost}|{r.Capped}") + $"|{combat}|{BattleCapture.PartnerNote}|{BattleCapture.TheirPartnerNote}|{Settings.Instance.battleSimScale}";
		if (key != shownKey)
		{
			shownKey = key;
			Fill(r, combat);
			double scale = Math.Max(0.6, Math.Min(2.0, Settings.Instance.battleSimScale));
			root.LayoutTransform = new ScaleTransform(scale, scale);
		}
		if (open != expanded)
		{
			expanded = open;
			ShowOpen(open);
			// (Dims the content; the panel itself is faded in and out by OverlayLayout.)
			((Border)root).Child.Opacity = open ? 1.0 : 0.6;
		}
		// Only clickable while moving overlays, so it never blocks the game.
		root.IsHitTestVisible = Settings.Instance.editOverlays;
		OverlayExtensions.SetIsOverlayHitTestVisible(root, Settings.Instance.editOverlays);
		if (!mouseDown)
		{
			Place();
		}
	}

	/// <summary>Whether the mouse is over the panel (polled, so the panel can stay click-through).</summary>
	private bool Hovered()
	{
		var window = Core.OverlayWindow;
		if (root == null || window == null || !Hearthstone.GetCursorPos(out var p))
		{
			return false;
		}
		try
		{
			Point pt = root.PointFromScreen(new Point(p.X, p.Y));
			if (root.Visibility != Visibility.Visible || !expanded)
			{
				// Closed or out of sight: the top strip where the bar is (a bit wider), so a flick to the top opens it.
				double strip = Math.Max(40.0, bar.ActualHeight * ((ScaleTransform)root.LayoutTransform).ScaleY + 16.0);
				Point top = Core.OverlayCanvas.PointFromScreen(new Point(p.X, p.Y));
				return pt.X >= -40 && pt.X <= root.ActualWidth + 40 && top.Y >= -2 && top.Y <= strip;
			}
			// A little margin so it does not flicker at the edge.
			return pt.X >= -6 && pt.Y >= -6 && pt.X <= root.ActualWidth + 6 && pt.Y <= root.ActualHeight + 6;
		}
		catch
		{
			return false;
		}
	}

	// HDT's Bob's Buddy layout: AVG DMG | LETHAL WIN TIE LOSS LETHAL | AVG DMG, the status bar under the odds.
	private static readonly Brush CellBg = Theme.Frozen(Color.FromRgb(30, 33, 36));

	private static readonly Brush CellBest = Theme.Frozen(Color.FromRgb(50, 54, 59));

	private static readonly Brush LethalBg = Theme.Frozen(Color.FromRgb(22, 24, 27));

	private void Build()
	{
		table = new Grid { Visibility = Visibility.Collapsed };
		foreach (double w in new[] { 84.0, 106, 106, 106, 84 })
		{
			table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
		}
		var tableBox = new Border { Child = table, BorderBrush = Brushes.Black, BorderThickness = new Thickness(1, 1, 1, 0), CornerRadius = new CornerRadius(3, 3, 0, 0), ClipToBounds = true };
		status = new TextBlock { Foreground = Brushes.White, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
		bar = new Border
		{
			Background = Theme.Frozen(Color.FromRgb(30, 33, 36)),
			BorderBrush = Brushes.Black,
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(0, 0, 3, 3),
			Padding = new Thickness(12, 6, 12, 6),
			Child = status
		};
		// Notes (old or unseen boards, damage cap) in a box under the bar, like HDT's info pop-up.
		notes = new TextBlock { Foreground = Theme.Text, FontSize = 13, TextWrapping = TextWrapping.Wrap };
		notesBox = new Border
		{
			Background = Theme.Frozen(Color.FromRgb(30, 33, 36)),
			BorderBrush = Brushes.Black,
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(3),
			Padding = new Thickness(12, 8, 12, 9),
			Margin = new Thickness(0, 6, 0, 0),
			Child = notes,
			Visibility = Visibility.Collapsed
		};
		dealtBox = SideBox("AVG DMG", Theme.Win, out dealtValue, new Thickness(0, 0, 8, 0));
		takenBox = SideBox("AVG DMG", Theme.Loss, out takenValue, new Thickness(8, 0, 0, 0));
		var grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		Place(grid, dealtBox, 0, 0);
		Place(grid, tableBox, 1, 0);
		Place(grid, takenBox, 2, 0);
		Place(grid, bar, 1, 1);
		Place(grid, notesBox, 1, 2);
		root = new Border { Child = grid, Background = Brushes.Transparent, IsHitTestVisible = false };
		root.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Game);
		Panel.SetZIndex(root, 4000);
		EditMode.Register(root, EditName);
		expanded = false;
	}

	private static void Place(Grid grid, UIElement e, int col, int row)
	{
		Grid.SetColumn(e, col);
		Grid.SetRow(e, row);
		grid.Children.Add(e);
	}

	private static Border SideBox(string label, Brush labelBrush, out TextBlock value, Thickness margin)
	{
		var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		p.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = labelBrush, HorizontalAlignment = HorizontalAlignment.Center });
		value = new TextBlock { FontFamily = RolcsysBGHelper.App.Fonts.Belwe, FontSize = 22, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
		p.Children.Add(value);
		return new Border
		{
			Background = LethalBg,
			BorderBrush = Brushes.Black,
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(3),
			Padding = new Thickness(0, 7, 0, 8),
			Width = 92,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = margin,
			Child = p,
			Visibility = Visibility.Collapsed
		};
	}

	private void Fill(SimResult r, bool combat)
	{
		table.Children.Clear();
		bool done = r != null && r.Done && r.Error == null;
		// Duos: no odds until every board of the fight is known (a guess about an unseen board is no chance at all).
		// (After the fight, if a second board never came in, the bounded numbers are shown with their ≤ / ≥.)
		bool waiting = combat && (BattleCapture.PartnerUnknown || BattleCapture.TheirPartnerUnknown);
		if (waiting && r != null && r.Error == null)
		{
			r = new SimResult { Done = false };
			done = false;
		}
		// Boards simulated as empty because they were never seen turn the numbers into bounds (like HDT's "≥").
		bool upper = BattleCapture.TheirPartnerUnknown && !BattleCapture.PartnerUnknown;
		bool lower = BattleCapture.PartnerUnknown && !BattleCapture.TheirPartnerUnknown;
		bool both = BattleCapture.PartnerUnknown && BattleCapture.TheirPartnerUnknown;
		string good = both ? "~" : upper ? "\u2264" : lower ? "\u2265" : "";
		string bad = both ? "~" : upper ? "\u2265" : lower ? "\u2264" : "";
		string tie = both || upper || lower ? "~" : "";
		bool none = r == null || r.Error != null;
		string V(string prefix, double v) => none ? "-" : waiting ? "…" : prefix + Pct(v, done);
		// The likeliest of win / tie / loss is lit, like HDT.
		double best = done ? Math.Max(r.Win, Math.Max(r.Tie, r.Loss)) : -1;
		Brush Bg(double v) => done && v == best ? CellBest : CellBg;
		Column(0, "LETHAL", V(good, none ? 0 : r.WinLethal), Theme.Frozen(Color.FromRgb(96, 140, 96)), LethalBg, true, !none && r.WinLethal > 0);
		Column(1, "WIN", V(good, none ? 0 : r.Win), Theme.Win, Bg(none ? 0 : r.Win), false, true);
		Column(2, "TIE", V(tie, none ? 0 : r.Tie), Theme.Frozen(Color.FromRgb(200, 204, 208)), Bg(none ? 0 : r.Tie), false, true);
		Column(3, "LOSS", V(bad, none ? 0 : r.Loss), Theme.Loss, Bg(none ? 0 : r.Loss), false, true);
		Column(4, "LETHAL", V(bad, none ? 0 : r.LossLethal), Theme.Frozen(Color.FromRgb(150, 88, 88)), LethalBg, true, !none && r.LossLethal > 0);
		// AVG DMG: the middle 80% of the damage (10th-90th percentile), dealt over the fights won, taken over those lost.
		dealtValue.Text = none ? "-" : waiting || !done ? "…" : r.Win > 0 ? DmgRange(r.DamageWon, r.MinDamageWon, r.MaxDamageWon) : "0";
		takenValue.Text = none ? "-" : waiting || !done ? "…" : r.Loss > 0 ? DmgRange(r.DamageLost, r.MinDamageLost, r.MaxDamageLost) : "0";

		var lines = new List<string>();
		int unseen = 0, old = 0;
		foreach (string n in new[] { BattleCapture.PartnerNote, BattleCapture.TheirPartnerNote })
		{
			if (string.IsNullOrEmpty(n))
			{
				continue;
			}
			lines.Add(n);
			if (n.Contains("not seen") || n.Contains("not known"))
			{
				unseen++;
			}
			else if (!n.Contains("this turn"))
			{
				old++;
			}
		}
		string what = r == null ? "Battle odds: shown when a fight starts (drag to move)"
			: r.Error != null ? "Simulator: " + r.Error
			: waiting ? "Waiting for the second board..."
			: !r.Done ? "Simulating..."
			: combat ? "Current Combat" : "Last Combat";
		string warn = unseen > 0 ? $" ({unseen} board{(unseen > 1 ? "s" : "")} not seen)" : old > 0 ? $" ({old} board{(old > 1 ? "s" : "")} from earlier turns)" : "";
		status.Text = (unseen > 0 || old > 0 ? "⚠ " : "") + what + (r != null && r.Error == null ? warn : "");
		status.Foreground = r != null && r.Error != null ? Theme.Loss : Brushes.White;
		if (done && r.Capped)
		{
			lines.Add($"Damage is capped at {BattleCapture.CurrentCap} this turn.");
		}
		notes.Text = string.Join("\n", lines);
		ShowOpen(expanded);
	}

	/// <summary>Opens or closes the odds (closed: only the status bar).</summary>
	private void ShowOpen(bool open)
	{
		var v = open ? Visibility.Visible : Visibility.Collapsed;
		table.Visibility = dealtBox.Visibility = takenBox.Visibility = v;
		notesBox.Visibility = open && notes.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
		bar.CornerRadius = open ? new CornerRadius(0, 0, 3, 3) : new CornerRadius(3);
	}

	private static string Dmg(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

	// "11-15" like HDT; a single number when the range is one value; the average when no range came (older odds).
	private static string DmgRange(double avg, double min, double max) =>
		max <= 0 ? Dmg(avg) : Math.Round(min) == Math.Round(max) ? Dmg(Math.Round(max)) : Dmg(Math.Round(min)) + "-" + Dmg(Math.Round(max));

	private static string Pct(double v, bool done) => (v * 100).ToString(done ? "0.#" : "0", CultureInfo.InvariantCulture) + "%";

	/// <summary>Final odds count up to their value instead of jumping (only for finished numbers like "62.5%").</summary>
	private static void CountUp(TextBlock block, string finalText)
	{
		var m = System.Text.RegularExpressions.Regex.Match(finalText ?? "", @"^(\D*)(\d+(?:\.\d)?)%$");
		if (!m.Success || !finalText.Contains("."))
		{
			return;
		}
		string prefix = m.Groups[1].Value;
		double target = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
		var started = DateTime.Now;
		var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
		timer.Tick += delegate
		{
			double t = Math.Min(1.0, (DateTime.Now - started).TotalMilliseconds / 450.0);
			double eased = 1 - Math.Pow(1 - t, 3);
			block.Text = prefix + (target * eased).ToString("0.0", CultureInfo.InvariantCulture) + "%";
			if (t >= 1.0)
			{
				block.Text = finalText;
				timer.Stop();
			}
		};
		block.Text = prefix + "0.0%";
		timer.Start();
	}

	/// <summary>One odds cell: label on top, the number in the Hearthstone font (LETHAL cells smaller and greyer, like HDT).</summary>
	private void Column(int col, string label, string value, Brush labelBrush, Brush background, bool lethal, bool lit)
	{
		var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		p.Children.Add(new TextBlock { Text = label, FontSize = lethal ? 12 : 15, FontWeight = FontWeights.Bold, Foreground = labelBrush, HorizontalAlignment = HorizontalAlignment.Center });
		var number = new TextBlock { Text = value, FontFamily = RolcsysBGHelper.App.Fonts.Belwe, FontSize = lethal ? 18 : 26, Foreground = !lethal ? Brushes.White : lit ? Theme.Text : Theme.Muted, Opacity = lethal && !lit ? 0.6 : 1.0, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
		p.Children.Add(number);
		CountUp(number, value);
		var cell = new Border { Background = background, Padding = new Thickness(0, 7, 0, 8), Child = p, BorderBrush = Brushes.Black, BorderThickness = new Thickness(col == 0 ? 0 : 1, 0, 0, 0) };
		Grid.SetColumn(cell, col);
		table.Children.Add(cell);
	}

	private void Place()
	{
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		root.UpdateLayout();
		double left = Math.Max(0.0, Math.Min(width - root.ActualWidth, Settings.Instance.battleSimX * width - root.ActualWidth / 2.0));
		double top = Math.Max(0.0, Math.Min(height - root.ActualHeight, Settings.Instance.battleSimY * height));
		// The enemy board band (hovering a portrait) sits at the top too: while it shows, the odds go just below it.
		Rect band = OpponentBoardsModule.Bounds;
		if (!Settings.Instance.editOverlays && !band.IsEmpty && band.Width > 0)
		{
			var mine = new Rect(left, top, root.ActualWidth, root.ActualHeight);
			if (mine.IntersectsWith(band))
			{
				top = Math.Min(height - root.ActualHeight, band.Bottom + 4.0);
			}
		}
		Canvas.SetLeft(root, left);
		Canvas.SetTop(root, top);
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
		Point p = e.GetPosition(Core.OverlayCanvas);
		if (dragging || Math.Abs(p.X - downMouse.X) + Math.Abs(p.Y - downMouse.Y) >= 4.0)
		{
			dragging = true;
			double width = Core.OverlayWindow.ViewWidth;
			double height = Core.OverlayWindow.ViewHeight;
			Point snapped = EditMode.Snap(root, downPos.X + p.X - downMouse.X, downPos.Y + p.Y - downMouse.Y, Canvas.GetLeft(root), Canvas.GetTop(root));
			double left = Math.Max(0.0, Math.Min(width - root.ActualWidth, snapped.X));
			double top = Math.Max(0.0, Math.Min(height - root.ActualHeight, snapped.Y));
			Canvas.SetLeft(root, left);
			Canvas.SetTop(root, top);
			Settings.Instance.battleSimX = (left + root.ActualWidth / 2.0) / width;
			Settings.Instance.battleSimY = top / height;
		}
	}

	private void OnUp(object sender, MouseButtonEventArgs e)
	{
		if (!mouseDown)
		{
			return;
		}
		mouseDown = false;
		root.ReleaseMouseCapture();
		if (dragging)
		{
			Settings.Save();
		}
	}

	private void OnWheel(object sender, MouseWheelEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			double now = Settings.Instance.battleSimScale;
			double val = EditMode.SnapScale(root, now, now + (e.Delta > 0 ? 0.1 : -0.1));
			Settings.Instance.battleSimScale = Math.Round(Math.Max(0.6, Math.Min(2.0, val)), 3);
			Settings.Save();
			e.Handled = true;
		}
	}

	private void RemovePanel()
	{
		if (root != null)
		{
			EditMode.Unregister(root);
			Core.OverlayCanvas?.Children.Remove(root);
			root = null;
			table = null;
			expanded = false;
		}
		shownKey = null;
		mouseDown = false;
	}
}
