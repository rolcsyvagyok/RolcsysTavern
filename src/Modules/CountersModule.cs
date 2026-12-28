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
/// power, free refreshes, gold next turn, Elemental and Pirate buffs, spells cast (only with a card that grows with
/// it). Only the ones that matter show.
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
		string user = spells > 0 ? SpellCountUser(game) : null;
		if (user != null)
		{
			rows.Add(("spells", "Spells cast", spells.ToString(), $"Spells you cast this game ({user} grows with it)."));
		}
		return rows;
	}

	/// <summary>
	/// Cards that grow with the spells cast this game (the battle simulator's list): only with one of these on the
	/// board, in hand or as a trinket (or the Spell Siphon effect on a minion) is "Spells cast" worth a place.
	/// </summary>
	private static readonly string[] SpellCountCards =
	{
		"BG35_921", "BG36_318", "BG32_822", "BG34_780", "BG34_110", "BG37_330", "BG31_924t", "BG31_924_Gt", "BG28_555",
		"BG32_MagicItem_932", "BG36_MidGameEffect_000t30"
	};

	/// <summary>The name of one of my cards that uses the spell count, or null if none does.</summary>
	private static string SpellCountUser(Hearthstone_Deck_Tracker.Hearthstone.GameV2 game)
	{
		try
		{
			int me = game.Player.Id;
			foreach (var e in game.Entities.Values)
			{
				if (e.Controller != me || !(e.IsInPlay || e.IsInHand) || string.IsNullOrEmpty(e.CardId))
				{
					continue;
				}
				string id = e.CardId;
				if (SpellCountCards.Any(c => id == c || id == c + "_G" || id.StartsWith(c + "e", StringComparison.Ordinal)))
				{
					// An enchantment (Spell Siphon) counts only while it sits on a minion of mine.
					if (e.GetTag(GameTag.CARDTYPE) == (int)CardType.ENCHANTMENT
						&& !(game.Entities.TryGetValue(e.GetTag(GameTag.ATTACHED), out var on) && on.IsMinion && on.Controller == me))
					{
						continue;
					}
					return e.GetTag(GameTag.CARDTYPE) == (int)CardType.ENCHANTMENT ? "Spell Siphon" : Hearthstone_Deck_Tracker.Hearthstone.Database.GetCardFromId(id)?.Name ?? "a card of yours";
				}
			}
		}
		catch (InvalidOperationException)
		{
		}
		return null;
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

	/// <summary>
	/// One counter: a game-style medallion and its number (white with a dark outline, like the game's stat numbers)
	/// on a dark stone pill with a thin gold edge; the name is in the tooltip.
	/// </summary>
	private static FrameworkElement Chip(string icon, string label, string value, string tip)
	{
		var panel = new StackPanel { Orientation = Orientation.Horizontal };
		panel.Children.Add(Icon(icon));
		panel.Children.Add(new TextBlock
		{
			Text = value,
			FontFamily = Theme.TitleFont,
			FontSize = 15.5,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			Margin = new Thickness(5, 0, 3, 0),
			VerticalAlignment = VerticalAlignment.Center,
			Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 3.0, ShadowDepth = 0.0, Opacity = 1.0 }
		});
		var chip = new Border
		{
			Child = panel,
			Background = new LinearGradientBrush(Color.FromArgb(235, 44, 36, 30), Color.FromArgb(235, 20, 16, 13), 90.0),
			BorderBrush = Frozen(Color.FromArgb(200, 150, 112, 52)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(16.0),
			Padding = new Thickness(1.0, 1.0, 8.0, 1.0),
			Margin = new Thickness(2.0)
		};
		chip.ToolTip = label + ": " + value + "\n" + tip;
		ToolTipService.SetInitialShowDelay(chip, 150);
		return chip;
	}

	private const double IconSize = 28.0;

	private static SolidColorBrush Frozen(Color c)
	{
		var b = new SolidColorBrush(c);
		b.Freeze();
		return b;
	}

	private static RadialGradientBrush Jewel(Color light, Color dark)
	{
		var b = new RadialGradientBrush { GradientOrigin = new Point(0.38, 0.3), Center = new Point(0.45, 0.4), RadiusX = 0.75, RadiusY = 0.75 };
		b.GradientStops.Add(new GradientStop(light, 0.0));
		b.GradientStops.Add(new GradientStop(dark, 1.0));
		b.Freeze();
		return b;
	}

	// The bevelled gold rim of the game's frames: bright at the top, deep bronze at the bottom.
	private static readonly Brush RimGold = MakeRim();

	private static Brush MakeRim()
	{
		var b = new LinearGradientBrush { StartPoint = new Point(0.3, 0.0), EndPoint = new Point(0.7, 1.0) };
		b.GradientStops.Add(new GradientStop(Color.FromRgb(255, 236, 170), 0.0));
		b.GradientStops.Add(new GradientStop(Color.FromRgb(226, 172, 72), 0.45));
		b.GradientStops.Add(new GradientStop(Color.FromRgb(150, 96, 30), 0.8));
		b.GradientStops.Add(new GradientStop(Color.FromRgb(92, 56, 16), 1.0));
		b.Freeze();
		return b;
	}

	private static readonly Brush Edge = Frozen(Color.FromRgb(30, 18, 6));

	/// <summary>
	/// A round medallion like the game's: a dark outer edge, a bevelled gold rim, a jewel-like centre (card art,
	/// tribe art or a coloured glass), a vignette and a gloss, then the glyph with a soft shadow.
	/// </summary>
	private static FrameworkElement Icon(string kind)
	{
		var grid = new Grid { Width = IconSize, Height = IconSize, VerticalAlignment = VerticalAlignment.Center };
		grid.Children.Add(new Ellipse { Fill = Edge });
		grid.Children.Add(new Ellipse { Fill = RimGold, Margin = new Thickness(1.0) });
		var inset = new Thickness(3.6);
		Brush centre = null;
		Geometry glyph = null;
		Brush glyphFill = Frozen(Color.FromRgb(255, 244, 214));
		switch (kind)
		{
			case "gem":
				centre = GemArt() is ImageSource gem ? new ImageBrush(gem) { Stretch = Stretch.UniformToFill } : null;
				if (centre == null)
				{
					centre = Jewel(Color.FromRgb(255, 110, 120), Color.FromRgb(96, 10, 24));
					glyph = Geometry.Parse("M 5,1 L 15,1 L 20,7 L 10,20 L 0,7 Z M 5,1 L 10,7 L 15,1 M 0,7 L 20,7 M 10,7 L 10,20");
					glyphFill = Frozen(Color.FromRgb(255, 190, 196));
				}
				break;
			case "ooze":
				centre = OozeArt() is ImageSource ooze ? new ImageBrush(ooze) { Stretch = Stretch.UniformToFill } : Jewel(Color.FromRgb(160, 230, 90), Color.FromRgb(30, 80, 20));
				break;
			case "spell":
				// Tavern spell power: violet arcane glass with a bright four-pointed spark.
				centre = Jewel(Color.FromRgb(196, 128, 255), Color.FromRgb(46, 12, 92));
				glyph = Geometry.Parse("M 10,0 Q 11.4,8.6 20,10 Q 11.4,11.4 10,20 Q 8.6,11.4 0,10 Q 8.6,8.6 10,0 Z");
				break;
			case "spells":
				// Spells cast: blue glass with a spellbook.
				centre = Jewel(Color.FromRgb(110, 190, 255), Color.FromRgb(12, 40, 100));
				glyph = Geometry.Parse("M 10,4 C 7,2 3,2 0,3 L 0,17 C 3,16 7,16 10,18 C 13,16 17,16 20,17 L 20,3 C 17,2 13,2 10,4 Z M 10,5.5 L 10,16.5 M 13.5,6 L 15.5,8 L 13.5,10 L 11.5,8 Z");
				break;
			case "refresh":
				// Free refreshes: the tavern's teal with two chasing arrows.
				centre = Jewel(Color.FromRgb(110, 226, 196), Color.FromRgb(8, 70, 66));
				glyph = Geometry.Parse("M 10,2 A 8,8 0 0 1 17.6,7.5 L 20,6.5 L 18.6,12.5 L 13.4,9.2 L 15.6,8.3 A 6,6 0 0 0 10,4.4 Z M 10,18 A 8,8 0 0 1 2.4,12.5 L 0,13.5 L 1.4,7.5 L 6.6,10.8 L 4.4,11.7 A 6,6 0 0 0 10,15.6 Z");
				break;
			case "gold":
				// Gold next turn: a bright gold coin with its raised ring, on dark amber.
				centre = Jewel(Color.FromRgb(150, 92, 20), Color.FromRgb(46, 24, 4));
				glyph = Geometry.Parse("M 10,0 A 10,10 0 1 1 9.99,0 Z M 10,3.2 A 6.8,6.8 0 1 0 10.01,3.2 Z M 10,5.2 A 4.8,4.8 0 1 1 9.99,5.2 Z");
				var coin = new LinearGradientBrush { StartPoint = new Point(0.2, 0.0), EndPoint = new Point(0.8, 1.0) };
				coin.GradientStops.Add(new GradientStop(Color.FromRgb(255, 240, 160), 0.0));
				coin.GradientStops.Add(new GradientStop(Color.FromRgb(240, 180, 50), 0.55));
				coin.GradientStops.Add(new GradientStop(Color.FromRgb(170, 104, 18), 1.0));
				coin.Freeze();
				glyphFill = coin;
				break;
			default:
				if (kind == kind.ToUpperInvariant())
				{
					centre = TribesStrip.IconBrush(kind);
				}
				break;
		}
		grid.Children.Add(new Ellipse { Fill = centre ?? Jewel(Color.FromRgb(120, 110, 100), Color.FromRgb(30, 26, 22)), Margin = inset, Stroke = Edge, StrokeThickness = 0.8 });
		// Vignette: the centre sinks into the rim.
		var vignette = new RadialGradientBrush();
		vignette.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.62));
		vignette.GradientStops.Add(new GradientStop(Color.FromArgb(150, 0, 0, 0), 1.0));
		vignette.Freeze();
		grid.Children.Add(new Ellipse { Fill = vignette, Margin = inset, IsHitTestVisible = false });
		if (glyph != null)
		{
			grid.Children.Add(new Path
			{
				Data = glyph,
				Fill = glyphFill,
				Stroke = kind == "spells" || kind == "gem" ? Frozen(Color.FromArgb(200, 10, 20, 50)) : kind == "gold" ? Frozen(Color.FromRgb(96, 56, 8)) : null,
				StrokeThickness = 1.0,
				StrokeLineJoin = PenLineJoin.Round,
				Stretch = Stretch.Uniform,
				Width = IconSize * (kind == "refresh" || kind == "gold" ? 0.6 : 0.5),
				Height = IconSize * (kind == "refresh" || kind == "gold" ? 0.6 : 0.5),
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 3.0, ShadowDepth = 0.8, Opacity = 0.85 }
			});
		}
		// Gloss across the top of the glass.
		var gloss = new LinearGradientBrush(Color.FromArgb(95, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90.0);
		gloss.Freeze();
		grid.Children.Add(new Ellipse
		{
			Fill = gloss,
			Width = IconSize * 0.62,
			Height = IconSize * 0.34,
			Margin = new Thickness(0, IconSize * 0.16, 0, 0),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Top,
			IsHitTestVisible = false
		});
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
		Canvas.SetLeft(root, OverlayLayout.KeepIn(root, left));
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
