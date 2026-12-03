using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using HearthDb.Enums;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>
/// "Counters": the running buffs and freebies the game keeps on the player - Blood Gem size, tavern spell
/// power, free refreshes, gold next turn, Elemental and Pirate buffs, spells cast. Only the ones that matter show.
/// </summary>
public class CountersModule : Module
{
	public const string OverlayName = "Counters";

	private Border root;

	/// <summary>The panel on the overlay (the comps panel pushes it aside).</summary>
	internal static FrameworkElement Root;

	private StackPanel list;

	private FrameworkElement header;

	private readonly ScaleTransform scale = new ScaleTransform(1.0, 1.0);

	private string shownKey;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	public override string Name => "Counters";

	public override ModuleLog Log => BGCompanion.Log.Tribes;

	public override bool EnabledInSettings => Settings.Instance.showCounters;

	private const string RefreshButton = "TB_BaconShop_8p_Reroll_Button";

	protected override void OnStart()
	{
		list = new StackPanel { Margin = new Thickness(6.0, 4.0, 6.0, 6.0) };
		FrameworkElement frame = Theme.Frame("Counters", list, out header, null, 190.0);
		header.ToolTip = "Blood Gems, tavern spells, free refreshes and other running buffs. Drag to move, scroll to resize in Move & resize mode.";
		root = new Border { Background = Brushes.Transparent, Child = frame, LayoutTransform = scale, Visibility = Visibility.Collapsed };
		header.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.MouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		Root = root;
		OverlayLayout.Register(root, OverlayScene.Game);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		Panel.SetZIndex(root, 1000);
		EditMode.Register(root, OverlayName);
	}

	protected override void OnStop()
	{
		if (root != null)
		{
			EditMode.Unregister(root);
			Core.OverlayCanvas.Children.Remove(root);
		}
		root = null;
		Root = null;
		shownKey = null;
	}

	protected override void OnHide()
	{
		if (root != null)
		{
			root.Visibility = Visibility.Collapsed;
		}
	}

	/// <summary>The counters worth showing right now: (label, value, tooltip).</summary>
	internal static List<(string Label, string Value, string Tip)> Read(bool preview)
	{
		var rows = new List<(string, string, string)>();
		var game = Core.Game;
		Entity me = game?.PlayerEntity;
		if (me == null)
		{
			if (preview)
			{
				rows.Add(("Blood Gem", "+1/+1", "Each Blood Gem gives this."));
				rows.Add(("Tavern spells", "+1/+1", "Extra stats from your tavern spells."));
				rows.Add(("Free refreshes", "2", "Free refreshes left."));
			}
			return rows;
		}
		bool quilboar = LobbyTribes.Seen.Any(t => string.Equals(t, "QUILBOAR", StringComparison.OrdinalIgnoreCase));
		int gemAtk = me.GetTag(GameTag.BACON_BLOODGEMBUFFATKVALUE);
		int gemHp = me.GetTag(GameTag.BACON_BLOODGEMBUFFHEALTHVALUE);
		if (quilboar || gemAtk > 0 || gemHp > 0)
		{
			rows.Add(("Blood Gem", $"+{1 + gemAtk}/+{1 + gemHp}", "Each Blood Gem you play gives this."));
		}
		int spellAtk = me.GetTag(GameTag.TAVERN_SPELL_ATTACK_INCREASE);
		int spellHp = me.GetTag(GameTag.TAVERN_SPELL_HEALTH_INCREASE);
		if (spellAtk > 0 || spellHp > 0)
		{
			rows.Add(("Tavern spells", $"+{spellAtk}/+{spellHp}", "Extra stats your tavern spells give (spell power)."));
		}
		int elemAtk = me.GetTag(GameTag.BACON_ELEMENTAL_BUFFATKVALUE);
		int elemHp = me.GetTag(GameTag.BACON_ELEMENTAL_BUFFHEALTHVALUE);
		if (elemAtk > 0 || elemHp > 0)
		{
			rows.Add(("Elementals", $"+{elemAtk}/+{elemHp}", "Extra stats on the Elementals in your tavern."));
		}
		int pirAtk = me.GetTag(GameTag.BACON_PIRATE_BUFFATKVALUE);
		int pirHp = me.GetTag(GameTag.BACON_PIRATE_BUFFHEALTHVALUE);
		if (pirAtk > 0 || pirHp > 0)
		{
			rows.Add(("Pirates", $"+{pirAtk}/+{pirHp}", "Extra stats on your Pirates."));
		}
		int free = FreeRefreshes(game, me);
		if (free > 0)
		{
			rows.Add(("Free refreshes", free.ToString(), "Free refreshes left."));
		}
		int gold = me.GetTag(GameTag.BACON_PLAYER_EXTRA_GOLD_NEXT_TURN) - me.GetTag(GameTag.BACON_PLAYER_OVERDRAWN_GOLD_NEXT_TURN);
		if (gold != 0)
		{
			rows.Add(("Gold next turn", (gold > 0 ? "+" : "") + gold, "Extra (or overdrawn) gold you get next turn."));
		}
		int spells = me.GetTag(GameTag.NUM_SPELLS_PLAYED_THIS_GAME);
		if (spells > 0 && (spellAtk > 0 || spellHp > 0 || spells >= 5))
		{
			rows.Add(("Spells cast", spells.ToString(), "Spells you cast this game."));
		}
		return rows;
	}

	/// <summary>Free refreshes: kept on our Refresh button (and its enchantment).</summary>
	private static int FreeRefreshes(Hearthstone_Deck_Tracker.Hearthstone.GameV2 game, Entity me)
	{
		int controller = me.GetTag(GameTag.CONTROLLER);
		if (controller == 0)
		{
			controller = game.Player?.Id ?? 0;
		}
		var button = game.Entities.Values.LastOrDefault(e => e.CardId == RefreshButton && e.IsControlledBy(controller));
		return button?.GetTag(GameTag.BACON_FREE_REFRESH_COUNT) ?? 0;
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		bool preview = EditMode.Preview(OverlayName);
		if (!preview && (!game.IsBattlegroundsMatch || game.IsInMenu))
		{
			OnHide();
			return;
		}
		double wanted = Math.Max(0.5, Math.Min(2.5, Settings.Instance.countersScale));
		if (Math.Abs(scale.ScaleX - wanted) > 0.001)
		{
			scale.ScaleX = scale.ScaleY = wanted;
		}
		var rows = Read(preview);
		if (rows.Count == 0 && !preview)
		{
			OnHide();
			return;
		}
		string key = string.Join("|", rows.Select(r => r.Label + "=" + r.Value)) + "|" + Theme.GoldColor;
		if (key != shownKey)
		{
			shownKey = key;
			list.Children.Clear();
			foreach (var r in rows)
			{
				list.Children.Add(Row(r.Label, r.Value, r.Tip));
			}
		}
		Position();
		root.Visibility = Visibility.Visible;
	}

	private static FrameworkElement Row(string label, string value, string tip)
	{
		var grid = new Grid { Margin = new Thickness(0, 1, 0, 1), ToolTip = tip };
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.Children.Add(new TextBlock { Text = label, FontSize = 12.5, Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center });
		var v = new TextBlock { Text = value, FontFamily = Theme.TitleFont, FontSize = 14.0, Foreground = Theme.Gold, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
		Grid.SetColumn(v, 1);
		grid.Children.Add(v);
		return new Border { Child = grid, Background = Theme.Row, CornerRadius = new CornerRadius(4.0), Padding = new Thickness(7.0, 3.0, 7.0, 3.0), Margin = new Thickness(0, 0, 0, 2) };
	}

	/// <summary>Its own spot: the left side, low, unless moved.</summary>
	private void Position()
	{
		var s = Settings.Instance;
		double height = Core.OverlayWindow.Height;
		double left = s.countersLeft >= 0.0 ? s.countersLeft : height * 0.03;
		double top = s.countersTop >= 0.0 ? s.countersTop : height * 0.66;
		Canvas.SetLeft(root, left);
		Canvas.SetTop(root, top);
	}

	private void OnDown(object sender, MouseButtonEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			dragging = true;
			downMouse = e.GetPosition(Core.OverlayCanvas);
			downPos = new Point(Canvas.GetLeft(root), Canvas.GetTop(root));
			root.CaptureMouse();
			e.Handled = true;
		}
	}

	private void OnMove(object sender, MouseEventArgs e)
	{
		if (!dragging)
		{
			return;
		}
		if (e.LeftButton != MouseButtonState.Pressed)
		{
			OnUp(sender, null);
			return;
		}
		Point p = e.GetPosition(Core.OverlayCanvas);
		Point snapped = EditMode.Snap(root, downPos.X + p.X - downMouse.X, downPos.Y + p.Y - downMouse.Y, Canvas.GetLeft(root), Canvas.GetTop(root));
		Settings.Instance.countersLeft = Math.Max(0.0, snapped.X);
		Settings.Instance.countersTop = Math.Max(0.0, snapped.Y);
		Position();
	}

	private void OnUp(object sender, MouseButtonEventArgs e)
	{
		if (dragging)
		{
			dragging = false;
			root.ReleaseMouseCapture();
			Settings.Save();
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
			double next = EditMode.SnapScale(root, scale.ScaleX, scale.ScaleX + (e.Delta > 0 ? 0.1 : -0.1));
			Settings.Instance.countersScale = Math.Max(0.5, Math.Min(2.5, next));
			Settings.Save();
			e.Handled = true;
		}
	}
}
