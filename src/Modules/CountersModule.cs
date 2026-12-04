using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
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

	private WrapPanel list;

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
		list = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5.0, 4.0, 5.0, 4.0), MaxWidth = 330.0 };
		FrameworkElement frame = Theme.Shell(list);
		header = frame;
		root = new Border { Background = Brushes.Transparent, Child = frame, LayoutTransform = scale, Visibility = Visibility.Collapsed };
		root.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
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
	internal static List<(string Icon, string Label, string Value, string Tip)> Read(bool preview)
	{
		var rows = new List<(string, string, string, string)>();
		var game = Core.Game;
		Entity me = game?.PlayerEntity;
		if (me == null)
		{
			if (preview)
			{
				rows.Add(("gem", "Blood Gem", "+2/+2", "Each Blood Gem gives this."));
				rows.Add(("spell", "Tavern spells", "+1/+1", "Extra stats from your tavern spells."));
				rows.Add(("refresh", "Free refreshes", "2", "Free refreshes left."));
			}
			return rows;
		}
		int gemAtk = me.GetTag(GameTag.BACON_BLOODGEMBUFFATKVALUE);
		int gemHp = me.GetTag(GameTag.BACON_BLOODGEMBUFFHEALTHVALUE);
		// Plain +1/+1 gems are not worth a place: only once they have grown.
		if (gemAtk > 0 || gemHp > 0)
		{
			rows.Add(("gem", "Blood Gem", $"+{1 + gemAtk}/+{1 + gemHp}", "Each Blood Gem you play gives this."));
		}
		int spellAtk = me.GetTag(GameTag.TAVERN_SPELL_ATTACK_INCREASE);
		int spellHp = me.GetTag(GameTag.TAVERN_SPELL_HEALTH_INCREASE);
		if (spellAtk > 0 || spellHp > 0)
		{
			rows.Add(("spell", "Tavern spells", $"+{spellAtk}/+{spellHp}", "Extra stats your tavern spells give (spell power)."));
		}
		int elemAtk = me.GetTag(GameTag.BACON_ELEMENTAL_BUFFATKVALUE);
		int elemHp = me.GetTag(GameTag.BACON_ELEMENTAL_BUFFHEALTHVALUE);
		if (elemAtk > 0 || elemHp > 0)
		{
			rows.Add(("ELEMENTAL", "Elementals", $"+{elemAtk}/+{elemHp}", "Extra stats on the Elementals in your tavern."));
		}
		var beast = SpiritOfTheBeast(me);
		if (beast.Atk > 0 || beast.Hp > 0)
		{
			rows.Add(("BEAST", "Spirit of the Beast", $"+{beast.Atk}/+{beast.Hp}", "Extra stats your Beasts get from Spirit of the Beast (Goldrinn, Elder Moonbeast)."));
		}
		int pirAtk = me.GetTag(GameTag.BACON_PIRATE_BUFFATKVALUE);
		int pirHp = me.GetTag(GameTag.BACON_PIRATE_BUFFHEALTHVALUE);
		if (pirAtk > 0 || pirHp > 0)
		{
			rows.Add(("PIRATE", "Pirates", $"+{pirAtk}/+{pirHp}", "Extra stats on your Pirates."));
		}
		var ooze = GrowingOoze(game, me);
		if (ooze.Discarded > 0 || ooze.InHand)
		{
			int n = ooze.Discarded;
			rows.Add(("ooze", "Growing Ooze", $"+{2 * (n + 1)}/+{n + 1}",
				$"Growing Ooze: the next one you discard gives your minions and Deity +{2 * (n + 1)}/+{n + 1}. "
				+ $"Discarded this game: {n}" + (n > 0 ? $" (together +{n * (n + 1)}/+{n * (n + 1) / 2} so far)." : ".")));
		}
		int free = FreeRefreshes(game, me);
		if (free > 0)
		{
			rows.Add(("refresh", "Free refreshes", free.ToString(), "Free refreshes left."));
		}
		int gold = me.GetTag(GameTag.BACON_PLAYER_EXTRA_GOLD_NEXT_TURN) - me.GetTag(GameTag.BACON_PLAYER_OVERDRAWN_GOLD_NEXT_TURN);
		if (gold != 0)
		{
			rows.Add(("gold", "Gold next turn", (gold > 0 ? "+" : "") + gold, "Extra (or overdrawn) gold you get next turn."));
		}
		int spells = me.GetTag(GameTag.NUM_SPELLS_PLAYED_THIS_GAME);
		if (spells > 0 && (spellAtk > 0 || spellHp > 0 || spells >= 5))
		{
			rows.Add(("spells", "Spells cast", spells.ToString(), "Spells you cast this game."));
		}
		return rows;
	}

	private const string BeastBlessing = "BG34_Giant_362pe";

	/// <summary>
	/// "Spirit of the Beast": the game keeps its size on a player enchantment ("Goldrinn's Blessing Player
	/// Enchant") as script data 1/2 (attack/health).
	/// </summary>
	internal static (int Atk, int Hp) SpiritOfTheBeast(Entity player)
	{
		try
		{
			if (player == null || Core.Game?.Entities == null)
			{
				return (0, 0);
			}
			var mine = Core.Game.Entities.Values.Where(e => e.CardId == BeastBlessing && e.GetTag(GameTag.ATTACHED) == player.Id).ToList();
			if (mine.Count == 0)
			{
				return (0, 0);
			}
			var live = mine.Where(e => e.IsInPlay).ToList();
			var from = live.Count > 0 ? live : mine;
			return (from.Max(e => e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1)), from.Max(e => e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_2)));
		}
		catch
		{
			return (0, 0);
		}
	}

	private const string GrowingOozeId = "BG36_305";

	private const string GrowingOozeTracker = "BG36_305pe";

	/// <summary>
	/// Growing Ooze: "If you discard this, give your minions and Deity +2/+1. Improve future Growing Oozes."
	/// The game counts the discards on a player enchantment ("Growing Ooze Player Enchant") as script data 1;
	/// each one adds +2/+1, so after n discards the next gives +2(n+1)/+(n+1) (the card in hand shows the same).
	/// Also whether one is in our hand (then the counter shows before the first discard).
	/// </summary>
	internal static (int Discarded, bool InHand) GrowingOoze(Hearthstone_Deck_Tracker.Hearthstone.GameV2 game, Entity me)
	{
		try
		{
			var all = game.Entities.Values.ToList();
			int discarded = all.Where(e => e.CardId == GrowingOozeTracker && e.GetTag(GameTag.ATTACHED) == me.Id)
				.Select(e => e.GetTag(GameTag.TAG_SCRIPT_DATA_NUM_1)).DefaultIfEmpty(0).Max();
			int controller = me.GetTag(GameTag.CONTROLLER);
			bool inHand = all.Any(e => e.CardId == GrowingOozeId && e.GetTag(GameTag.CONTROLLER) == controller
				&& e.GetTag(GameTag.ZONE) == (int)HearthDb.Enums.Zone.HAND);
			return (discarded, inHand);
		}
		catch (InvalidOperationException)
		{
			// (The entity list changed while it was read.)
			return (0, false);
		}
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
		// (Card art arrives a moment after the first ask: rebuild once it is there.)
		string key = string.Join("|", rows.Select(r => r.Icon + "=" + r.Value + (r.Icon == "gem" && GemArt() != null || r.Icon == "ooze" && OozeArt() != null ? "*" : ""))) + "|" + Theme.GoldColor;
		if (key != shownKey)
		{
			shownKey = key;
			list.Children.Clear();
			foreach (var r in rows)
			{
				list.Children.Add(Chip(r.Icon, r.Label, r.Value, r.Tip));
			}
		}
		Position();
		root.Visibility = Visibility.Visible;
	}

	private static ImageSource GemArt() => ArtCache.Art(CardDb.ByName("Blood Gem")?.Id ?? "BG20_GEM");

	private static ImageSource OozeArt() => ArtCache.Art(GrowingOozeId);

	/// <summary>One counter: a round icon and its number; the name is in the tooltip.</summary>
	private static FrameworkElement Chip(string icon, string label, string value, string tip)
	{
		var panel = new StackPanel { Orientation = Orientation.Horizontal };
		panel.Children.Add(Icon(icon));
		panel.Children.Add(new TextBlock { Text = value, FontFamily = Theme.TitleFont, FontSize = 15.0, Foreground = Theme.Text, Margin = new Thickness(5, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center });
		var chip = new Border
		{
			Child = panel,
			Background = Theme.Row,
			CornerRadius = new CornerRadius(14.0),
			Padding = new Thickness(2.0, 2.0, 8.0, 2.0),
			Margin = new Thickness(2.0),
			ToolTip = label + ": " + value + "\n" + tip
		};
		ToolTipService.SetInitialShowDelay(chip, 150);
		return chip;
	}

	private const double IconSize = 26.0;

	private static FrameworkElement Icon(string kind)
	{
		var ring = new Ellipse { Width = IconSize, Height = IconSize, Stroke = Theme.GoldLine, StrokeThickness = 1.5 };
		var grid = new Grid { Width = IconSize, Height = IconSize, VerticalAlignment = VerticalAlignment.Center };
		Brush fill = null;
		if (kind == "gem")
		{
			fill = GemArt() is ImageSource art ? new ImageBrush(art) { Stretch = Stretch.UniformToFill } : null;
		}
		else if (kind == "ooze")
		{
			fill = OozeArt() is ImageSource art ? new ImageBrush(art) { Stretch = Stretch.UniformToFill } : Theme.AccentMid;
		}
		else if (kind == kind.ToUpperInvariant())
		{
			fill = TribesStrip.IconBrush(kind);
		}
		if (fill != null)
		{
			grid.Children.Add(new Ellipse { Width = IconSize, Height = IconSize, Fill = fill });
			grid.Children.Add(ring);
			return grid;
		}
		grid.Children.Add(new Ellipse { Width = IconSize, Height = IconSize, Fill = Theme.AccentMid });
		grid.Children.Add(ring);
		var glyph = new Path { Fill = Theme.Gold, Stretch = Stretch.Uniform, Width = IconSize * 0.56, Height = IconSize * 0.56, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
		switch (kind)
		{
			case "gem":
				// Blood Gem without its art yet: a red gem.
				glyph.Data = Geometry.Parse("M 5,0 L 15,0 L 20,6 L 10,20 L 0,6 Z");
				glyph.Fill = new SolidColorBrush(Color.FromRgb(214, 64, 72));
				break;
			case "spell":
			case "spells":
				// A four-pointed sparkle.
				glyph.Data = Geometry.Parse("M 10,0 Q 11.5,8.5 20,10 Q 11.5,11.5 10,20 Q 8.5,11.5 0,10 Q 8.5,8.5 10,0 Z");
				if (kind == "spells")
				{
					glyph.Fill = Theme.Muted;
				}
				break;
			case "refresh":
				// A circular arrow, like the game's refresh button.
				glyph.Data = Geometry.Parse("M 10,2 A 8,8 0 1 0 18,10 L 15,10 A 5,5 0 1 1 10,5 L 10,8.5 L 15,3.5 L 10,-1.5 Z");
				break;
			case "gold":
				glyph.Data = new EllipseGeometry(new Point(10, 10), 10, 10);
				glyph.Fill = new SolidColorBrush(Color.FromRgb(240, 196, 64));
				glyph.Stroke = new SolidColorBrush(Color.FromRgb(150, 104, 20));
				glyph.StrokeThickness = 2.0;
				break;
		}
		grid.Children.Add(glyph);
		return grid;
	}

	/// <summary>
	/// Its own spot: unless moved, the empty stone panel right of your hero power (above the gold), wrapping
	/// to fit inside it.
	/// </summary>
	private void Position()
	{
		var s = Settings.Instance;
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		double k = Math.Max(0.1, scale.ScaleX);
		double fitWidth = s.countersLeft >= 0.0 ? 330.0 : Math.Max(120.0, height * 0.24 / k);
		if (Math.Abs(list.MaxWidth - fitWidth) > 0.5)
		{
			list.MaxWidth = fitWidth;
		}
		double tall = root.ActualHeight > 0 ? root.ActualHeight * k : 40.0;
		double left = s.countersLeft >= 0.0 ? s.countersLeft : width / 2.0 + height * 0.255;
		double top = s.countersTop >= 0.0 ? s.countersTop : height * 0.775 - tall / 2.0;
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
