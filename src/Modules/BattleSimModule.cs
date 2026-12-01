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
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>The battle odds panel (the boards are taken and simulated by <see cref="BattleCapture"/>).</summary>
public class BattleSimModule : Module
{
	private FrameworkElement root;

	private StackPanel body;

	private string shownKey;

	private bool mouseDown;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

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
		bool show = (Tier7Data.InCombat() && Current != null) || Settings.Instance.editOverlays;
		if (!show)
		{
			RemovePanel();
			return;
		}
		ShowPanel();
	}

	private static DateTime nextSetupTry = DateTime.MinValue;

	// ------------------------------------------------------------------ panel

	private void Refresh()
	{
		shownKey = null;
	}

	private void ShowPanel()
	{
		var r = Current;
		string key = r == null ? "edit" : $"{r.Done}|{r.Error}|{r.Win:F3}|{r.Tie:F3}|{r.Loss:F3}|{BattleCapture.PartnerNote}|{BattleCapture.TheirPartnerNote}|{Settings.Instance.battleSimScale}";
		if (root == null)
		{
			body = new StackPanel { Margin = new Thickness(10, 6, 10, 8) };
			root = Theme.Frame("Battle odds", body, out _);
			root.MouseLeftButtonDown += OnDown;
			root.MouseMove += OnMove;
			root.MouseLeftButtonUp += OnUp;
			Core.OverlayCanvas.Children.Add(root);
			Panel.SetZIndex(root, 4000);
		}
		if (key != shownKey)
		{
			shownKey = key;
			Fill(r);
			double scale = Math.Max(0.6, Math.Min(2.0, Settings.Instance.battleSimScale));
			root.LayoutTransform = new ScaleTransform(scale, scale);
		}
		root.IsHitTestVisible = Settings.Instance.editOverlays;
		if (!mouseDown)
		{
			Place();
		}
	}

	private void Fill(SimResult r)
	{
		body.Children.Clear();
		if (r == null)
		{
			body.Children.Add(Theme.Label("Win / tie / loss chances show here when a fight starts.", 12.0, Theme.Muted));
			body.Children.Add(Theme.Label("Drag to move it.", 11.0, Theme.Muted));
			return;
		}
		if (r.Error != null)
		{
			body.Children.Add(Theme.Label("Simulator: " + r.Error, 12.0, Theme.Loss));
			return;
		}
		var row = new StackPanel { Orientation = Orientation.Horizontal };
		row.Children.Add(Cell("Win", r.Win, Theme.Win, r.Done));
		row.Children.Add(Cell("Tie", r.Tie, Theme.Muted, r.Done));
		row.Children.Add(Cell("Loss", r.Loss, Theme.Loss, r.Done));
		body.Children.Add(row);
		if (r.Done)
		{
			body.Children.Add(Theme.Label($"Lethal: you {r.WinLethal:P0} · them {r.LossLethal:P0}   Avg dmg: +{r.DamageWon:0.#} / -{r.DamageLost:0.#}", 11.0, Theme.Muted));
		}
		else
		{
			body.Children.Add(Theme.Label("Simulating...", 11.0, Theme.Muted));
		}
		if (BattleCapture.PartnerNote != null)
		{
			body.Children.Add(Theme.Label(BattleCapture.PartnerNote, 10.5, Theme.Muted));
		}
		if (BattleCapture.TheirPartnerNote != null)
		{
			body.Children.Add(Theme.Label(BattleCapture.TheirPartnerNote, 10.5, Theme.Muted));
		}
	}

	private static FrameworkElement Cell(string label, double value, Brush brush, bool done)
	{
		var p = new StackPanel { Margin = new Thickness(6, 0, 6, 2), MinWidth = 58 };
		p.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = Theme.Muted, HorizontalAlignment = HorizontalAlignment.Center });
		p.Children.Add(new TextBlock
		{
			Text = (value * 100).ToString(done ? "0.0" : "0", CultureInfo.InvariantCulture) + "%",
			FontSize = 20,
			FontWeight = FontWeights.Bold,
			Foreground = brush,
			HorizontalAlignment = HorizontalAlignment.Center
		});
		return p;
	}

	private void Place()
	{
		double width = Core.OverlayWindow.Width;
		double height = Core.OverlayWindow.Height;
		root.UpdateLayout();
		double left = Settings.Instance.battleSimX * width - root.ActualWidth / 2.0;
		Canvas.SetLeft(root, Math.Max(0.0, Math.Min(width - root.ActualWidth, left)));
		Canvas.SetTop(root, Math.Max(0.0, Math.Min(height - root.ActualHeight, Settings.Instance.battleSimY * height)));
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
			double width = Core.OverlayWindow.Width;
			double height = Core.OverlayWindow.Height;
			double left = Math.Max(0.0, Math.Min(width - root.ActualWidth, downPos.X + p.X - downMouse.X));
			double top = Math.Max(0.0, Math.Min(height - root.ActualHeight, downPos.Y + p.Y - downMouse.Y));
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

	private void RemovePanel()
	{
		if (root != null)
		{
			Core.OverlayCanvas?.Children.Remove(root);
			root = null;
			body = null;
		}
		shownKey = null;
		mouseDown = false;
	}
}
