using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>
/// "Discoveries": a big menu over the game, laid out like the game's own minion pool (groups on the left, cards in
/// the middle, tribes on the right), with tabs for Timewarps, Quests, Buddies, Trinkets and Darkmoon prizes.
/// Opened from the Discoveries pill beside Tracking (<see cref="Toggle"/>). Timewarps are this lobby's pool; the
/// other tabs show every card of that kind (the owner's call), noting when the game has the mechanic switched off.
/// </summary>
public class DiscoveriesModule : Module
{
	/// <summary>Open now (not saved: every game starts closed).</summary>
	internal static bool Open;

	private static DateTime lastToggle = DateTime.MinValue;

	internal static void Toggle()
	{
		if ((DateTime.Now - lastToggle).TotalMilliseconds < 400.0)
		{
			return;
		}
		lastToggle = DateTime.Now;
		Open = !Open;
	}

	private sealed class Tab
	{
		public string Label;

		/// <summary>Game entity tag that switches the mechanic on (null: always on, as Timewarps are this lobby's own pool).</summary>
		public string ActiveTag;

		/// <summary>Heroes whose hero power gives these cards even when the season does not (hero power id, hero name).</summary>
		public (string Power, string Hero)[] Givers = new (string, string)[0];

		public Func<List<Card>> Cards;

		/// <summary>The group a card is listed under (left column and section headings), in display order.</summary>
		public Func<Card, (int Order, string Name)> Group;

		/// <summary>A live line for this tab (the Darkmoon prize timer), or null.</summary>
		public Func<string> Status = () => null;
	}

	private static readonly Tab[] Tabs =
	{
		new Tab
		{
			Label = "Timewarps",
			Cards = () => TimewarpPool(),
			Group = c => c.TechLevel == 5 ? (1, "Major Timewarp") : (0, "Minor Timewarp")
		},
		new Tab
		{
			Label = "Quests",
			ActiveTag = "BACON_QUESTS_ACTIVE",
			Givers = new[] { ("BG24_HERO_100p", "Sire Denathrius") },
			Cards = () => Unique(CardDb.All.Where(c => c.Id.StartsWith("BG", StringComparison.Ordinal) && (c.IsQuest && c.Type == "SPELL" || c.Type == "BATTLEGROUND_QUEST_REWARD"))),
			Group = c => c.IsQuest ? (0, "Quests") : (1, "Rewards")
		},
		new Tab
		{
			Label = "Buddies",
			ActiveTag = "BACON_BUDDY_ENABLED",
			Givers = new[] { ("BG25_HERO_105p", "E.T.C., Band Manager") },
			Cards = () => Unique(CardDb.All.Where(c => c.IsBuddy && c.NormalDbfId == 0)),
			Group = c => (c.TechLevel, "Tier " + c.TechLevel)
		},
		new Tab
		{
			Label = "Trinkets",
			ActiveTag = "BACON_TRINKETS_ACTIVE",
			Givers = new[] { ("BG30_HERO_304p", "Marin the Manager"), ("BG32_HERO_002p", "Buttons") },
			Cards = () => Unique(CardDb.All.Where(c => c.Type == "BATTLEGROUND_TRINKET")),
			Group = c => c.SpellSchool == "GREATER_TRINKET" ? (1, "Greater") : (0, "Lesser")
		},
		new Tab
		{
			Label = "Darkmoon prizes",
			ActiveTag = "DARKMOON_FAIRE_PRIZES_ACTIVE",
			Givers = new[] { ("TB_BaconShop_HP_106", "Silas Darkmoon") },
			Cards = () => Unique(CardDb.All.Where(c => c.DarkmoonPrizeTurn > 0)),
			Group = c => (c.DarkmoonPrizeTurn, "Prize tier " + c.DarkmoonPrizeTurn),
			Status = DarkmoonStatus
		}
	};

	/// <summary>
	/// This lobby's Timewarped minions (Minor = tier 3, Major = tier 5). cards.json marks every Timewarp shop card
	/// with battlegroundsTimewarpCard; the golden copies (no golden id of their own) are left out.
	/// </summary>
	internal static List<Card> TimewarpPool()
	{
		var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
		bool duos = Core.Game?.IsBattlegroundsDuosMatch ?? false;
		return CardDb.All.Where(c => c.IsTimewarp && c.Type == "MINION" && c.GoldenDbfId > 0 && (c.TechLevel == 3 || c.TechLevel == 5)
			&& (duos || !c.IsDuosExclusive) && MinionTiersModule.InLobby(c, tribes, LobbyTribes.Complete)).ToList();
	}

	private static readonly Regex Remade = new Regex(@"_\d+t\d*$", RegexOptions.Compiled);

	/// <summary>One card per name: the original (not a "…t" remake), from the newest set.</summary>
	private static List<Card> Unique(IEnumerable<Card> cards)
	{
		return cards.Where(c => !string.IsNullOrEmpty(c.Name)).GroupBy(c => c.Name)
			.Select(g => g.OrderBy(c => Remade.IsMatch(c.Id) ? 1 : 0).ThenByDescending(c => c.Id, StringComparer.Ordinal).First()).ToList();
	}

	private Border root;

	private TextBlock seasonNote;

	private StackPanel tabRow;

	private StackPanel groupColumn;

	private WrapPanel tribeColumn;

	private ScrollViewer scroller;

	private TextBox searchBox;

	private string searchQuery = "";

	/// <summary>Left column filter (a group name) and right column filter (a tribe), or null.</summary>
	private string groupFilter;

	private string tribeFilter;

	private string shownKey;

	private DateTime shownGame;

	private bool heroTabPicked;

	public override string Name => "Discoveries";

	public override ModuleLog Log => BGCompanion.Log.Tribes;

	public override bool EnabledInSettings => Settings.Instance.showShopTags && Settings.Instance.showTrackButton;

	private static int CurrentTab => Math.Max(0, Math.Min(Tabs.Length - 1, Settings.Instance.discoveriesTab));

	protected override void OnStart()
	{
		var title = Theme.CenteredText("Discoveries", Theme.TitleFont, 26.0, Theme.Gold, outline: true);
		((FrameworkElement)title).HorizontalAlignment = HorizontalAlignment.Center;
		var close = Theme.HexButton("", 24.0, delegate { });
		close.ToolTip = "Close (or click Discoveries again)";
		close.HorizontalAlignment = HorizontalAlignment.Right;
		close.VerticalAlignment = VerticalAlignment.Center;
		close.Margin = new Thickness(0, 0, 12.0, 0);
		// HexButton marks mouse-down handled: listen with handledEventsToo (as Hiding.HeaderButton does).
		close.AddHandler(UIElement.MouseLeftButtonDownEvent, new MouseButtonEventHandler((s, e) => { e.Handled = true; Open = false; }), handledEventsToo: true);
		var titleBar = new Grid { Height = 46.0, Background = Theme.Header };
		titleBar.Children.Add(title);
		titleBar.Children.Add(close);
		tabRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8.0, 0, 2.0) };
		seasonNote = new TextBlock { FontSize = 12.0, FontStyle = FontStyles.Italic, Foreground = Theme.Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2.0, 0, 4.0) };
		var top = new StackPanel();
		top.Children.Add(titleBar);
		top.Children.Add(tabRow);
		top.Children.Add(seasonNote);

		groupColumn = new StackPanel { Width = 170.0 };
		tribeColumn = new WrapPanel { Width = 170.0, Margin = new Thickness(8.0) };
		scroller = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
		var middle = new DockPanel();
		var search = SearchField();
		DockPanel.SetDock(search, Dock.Top);
		middle.Children.Add(search);
		middle.Children.Add(scroller);

		var grid = new Grid { Margin = new Thickness(10.0, 0, 10.0, 10.0) };
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.Children.Add(Column("Groups", groupColumn, 0));
		var middleBox = new Border { Child = middle, Background = Theme.Frozen(Color.FromArgb(150, 0, 0, 0)), BorderBrush = Theme.GoldLine, BorderThickness = new Thickness(1.0), CornerRadius = new CornerRadius(6.0), Margin = new Thickness(10.0, 0, 10.0, 0), Padding = new Thickness(8.0) };
		Grid.SetColumn(middleBox, 1);
		grid.Children.Add(middleBox);
		grid.Children.Add(Column("Types", tribeColumn, 2));

		var layout = new DockPanel();
		DockPanel.SetDock(top, Dock.Top);
		layout.Children.Add(top);
		layout.Children.Add(grid);
		root = new Border
		{
			Child = layout,
			Background = Theme.Body,
			BorderBrush = Theme.Gold,
			BorderThickness = new Thickness(2.0),
			CornerRadius = new CornerRadius(8.0),
			Visibility = Visibility.Collapsed
		};
		// Clicks inside never fall through to the game.
		root.MouseLeftButtonDown += (s, e) => e.Handled = true;
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Game);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		Panel.SetZIndex(root, 1300);
		// While open every other panel steps aside (not the Tracking row: Discoveries is on it).
		OverlayLayout.SetBlocker(root, () => Open && root.IsVisible ? OverlayLayout.BoundsOf(root) : Rect.Empty);
	}

	private static FrameworkElement Column(string heading, FrameworkElement content, int column)
	{
		var stack = new StackPanel();
		stack.Children.Add(MinionTiersModule.FilterHeader(heading));
		stack.Children.Add(content);
		var b = new Border { Child = stack, Background = Theme.Frozen(Color.FromArgb(150, 0, 0, 0)), BorderBrush = Theme.GoldLine, BorderThickness = new Thickness(1.0), CornerRadius = new CornerRadius(6.0), VerticalAlignment = VerticalAlignment.Stretch, ClipToBounds = true };
		Grid.SetColumn(b, column);
		return b;
	}

	private FrameworkElement SearchField()
	{
		searchBox = new TextBox { FontFamily = Theme.Ui, FontSize = 13.0, Padding = new Thickness(22.0, 3.0, 4.0, 4.0), BorderThickness = new Thickness(1.0), VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Name or card text. Esc clears, a second Esc closes" };
		// (Theme brushes are set in code, never in styles: see DEVELOPMENT.md.)
		searchBox.Background = Theme.Body;
		searchBox.Foreground = Theme.Text;
		searchBox.CaretBrush = Theme.Gold;
		searchBox.SelectionBrush = Theme.Gold;
		searchBox.BorderBrush = Theme.Outline;
		var hint = new TextBlock { Text = "Search this tab", FontFamily = Theme.Ui, FontSize = 12.5, FontStyle = FontStyles.Italic, Foreground = Theme.Muted, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24.0, 0, 0, 1.0) };
		var icon = new TextBlock { Text = "", FontFamily = Theme.GlyphFont, FontSize = 12.0, Foreground = Theme.Muted, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6.0, 1.0, 0, 0) };
		var field = new Grid { Width = 320.0, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8.0) };
		field.Children.Add(searchBox);
		field.Children.Add(icon);
		field.Children.Add(hint);
		searchBox.PreviewMouseLeftButtonDown += delegate { Core.OverlayWindow?.BeginTyping(searchBox); };
		searchBox.TextChanged += delegate
		{
			hint.Visibility = searchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
			searchQuery = searchBox.Text.Trim();
		};
		searchBox.PreviewKeyDown += (s, e) =>
		{
			if (e.Key == Key.Escape)
			{
				e.Handled = true;
				if (searchBox.Text.Length > 0)
				{
					searchBox.Text = "";
				}
				else
				{
					Open = false;
				}
			}
		};
		return field;
	}

	protected override void OnStop()
	{
		if (root != null)
		{
			Core.OverlayCanvas.Children.Remove(root);
		}
		root = null;
		shownKey = null;
		Open = false;
	}

	protected override void OnHide()
	{
		if (root != null && root.Visibility != Visibility.Collapsed)
		{
			root.Visibility = Visibility.Collapsed;
			CardPreview.Hide();
			if (Core.OverlayWindow?.Typing == true)
			{
				Core.OverlayWindow.EndTyping();
			}
		}
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		if (game.StartTime != shownGame)
		{
			// Every game starts with the menu closed.
			shownGame = game.StartTime;
			Open = false;
			heroTabPicked = false;
		}
		if (!Open || !game.IsBattlegroundsMatch || game.IsInMenu || !CardDb.Loaded)
		{
			Open &= game.IsBattlegroundsMatch && !game.IsInMenu;
			OnHide();
			return;
		}
		if (!heroTabPicked)
		{
			heroTabPicked = PickHeroTab();
		}
		// Over the middle of the game, like its own minion pool.
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		root.Height = height * 0.84;
		root.Width = Math.Min(width * 0.92, height * 1.45);
		Canvas.SetLeft(root, Math.Round((width - root.Width) / 2.0));
		Canvas.SetTop(root, Math.Round(height * 0.06));
		var tab = Tabs[CurrentTab];
		string status = tab.Status();
		string key = CurrentTab + "|" + groupFilter + "|" + tribeFilter + "|" + searchQuery + "|" + string.Join(",", LobbyTribes.Seen.OrderBy(t => t)) + "|" + game.IsBattlegroundsDuosMatch + "|" + CardDb.Count + "|" + status;
		if (key != shownKey)
		{
			shownKey = key;
			Fill(tab);
		}
		if (root.Visibility != Visibility.Visible)
		{
			root.Visibility = Visibility.Visible;
		}
	}

	private void Fill(Tab tab)
	{
		var started = DateTime.Now;
		var cards = tab.Cards();
		ArtCache.Prefetch(cards.Select(c => c.Id).ToList());
		PaintTabs();
		var ge = Core.Game.GameEntity;
		bool active = tab.ActiveTag == null || (ge != null && ge.GetTag((HearthDb.Enums.GameTag)GameTracker.TagId(tab.ActiveTag)) > 0);
		var mine = MyHeroPowers();
		string myGiver = tab.Givers.Where(g => mine.Contains(g.Power)).Select(g => g.Hero).FirstOrDefault();
		seasonNote.Text = tab.ActiveTag == null ? "What this lobby's Timewarp shops can offer"
			: myGiver != null ? $"Your hero ({myGiver}) gets these"
			: active ? "In this game"
			: "Not in this season's shop, but these heroes get them: " + string.Join(", ", tab.Givers.Select(g => g.Hero));
		string status = tab.Status();
		if (status != null)
		{
			seasonNote.Text = status;
		}
		seasonNote.Foreground = myGiver != null || status != null ? Theme.Gold : Theme.Muted;

		// Left: the tab's groups. Right: the tribes its cards have.
		var groups = cards.Select(tab.Group).Distinct().OrderBy(g => g.Order).ToList();
		if (groupFilter != null && !groups.Any(g => g.Name == groupFilter))
		{
			groupFilter = null;
		}
		groupColumn.Children.Clear();
		groupColumn.Children.Add(FilterButton("All", groupFilter == null, () => groupFilter = null));
		foreach (var g in groups)
		{
			string name = g.Name;
			groupColumn.Children.Add(FilterButton($"{name}  ({cards.Count(c => tab.Group(c).Name == name)})", groupFilter == name, () => groupFilter = groupFilter == name ? null : name));
		}
		var tribes = cards.SelectMany(Tribes).Distinct().OrderBy(MinionTiersModule.TribeLabel).ToList();
		if (tribeFilter != null && !tribes.Contains(tribeFilter))
		{
			tribeFilter = null;
		}
		tribeColumn.Children.Clear();
		// This lobby's tribes first ("All" counts as one), then the rest under their own heading.
		var lobby = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase) { "ALL" };
		var inLobby = tribes.Where(lobby.Contains).ToList();
		var others = tribes.Where(t => !lobby.Contains(t)).ToList();
		foreach (string t in inLobby)
		{
			tribeColumn.Children.Add(TribeButton(t));
		}
		if (others.Count > 0)
		{
			// As wide as the column, so the WrapPanel starts a new row under it.
			tribeColumn.Children.Add(new TextBlock { Text = inLobby.Count > 0 ? "Not in this lobby" : "None in this lobby", Width = 154.0, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Muted, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, inLobby.Count > 0 ? 8.0 : 0, 0, 6.0) });
			foreach (string t in others)
			{
				tribeColumn.Children.Add(TribeButton(t));
			}
		}
		if (tribes.Count == 0)
		{
			tribeColumn.Children.Add(new TextBlock { Text = "No tribes on these cards.", Foreground = Theme.Muted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap });
		}

		// Middle: a heading per group, the cards under it.
		var shown = cards.Where(c => (groupFilter == null || tab.Group(c).Name == groupFilter) && (tribeFilter == null || Tribes(c).Contains(tribeFilter)) && Found(c)).ToList();
		var list = new StackPanel();
		foreach (var g in shown.GroupBy(tab.Group).OrderBy(g => g.Key.Order))
		{
			list.Children.Add(MinionTiersModule.SectionHeader($"{g.Key.Name}  ({g.Count()})"));
			var wrap = new WrapPanel { Margin = new Thickness(0, 6.0, 0, 6.0) };
			foreach (var card in g.OrderBy(c => c.TechLevel).ThenBy(c => c.Name))
			{
				wrap.Children.Add(CardTile(card));
			}
			list.Children.Add(wrap);
		}
		if (shown.Count == 0)
		{
			list.Children.Add(new TextBlock { Text = searchQuery.Length > 0 ? $"Nothing matches \"{searchQuery}\"." : "No cards found yet.", Foreground = Theme.Muted, FontSize = 13.0, Margin = new Thickness(8.0) });
		}
		scroller.Content = list;
		scroller.ScrollToVerticalOffset(0.0);
		Log.Debug($"discoveries: {tab.Label}, {shown.Count}/{cards.Count} cards, {(DateTime.Now - started).TotalMilliseconds:0} ms");
	}

	/// <summary>
	/// With Silas Darkmoon ("Prize Wall"): "Turn 6 · next prize in 2 turns (turn 8) · prizes so far: 1, last from tier 1".
	/// The hero power counts the turns left in script data 1, as every "(N turns left!)" hero power does (seen on
	/// Marin's and others in the owner's logs). Prizes are the Darkmoon prize cards we were offered: the ones in hand,
	/// play or graveyard were taken. Null when our hero has no prize timer.
	/// </summary>
	private static string DarkmoonStatus()
	{
		var game = Core.Game;
		int me = game.Player.Id;
		var mine = game.Entities.Values.Where(e => e.Controller == me && e.CardId != null).ToList();
		var wall = mine.FirstOrDefault(e => e.IsInPlay && e.CardId == "TB_BaconShop_HP_106");
		if (wall == null)
		{
			return null;
		}
		int turn = Math.Max(1, game.GetTurnNumber());
		int left = wall.GetTag(HearthDb.Enums.GameTag.TAG_SCRIPT_DATA_NUM_1);
		string next = left <= 0 ? "prize this turn" : left == 1 ? "next prize next turn" : $"next prize in {left} turns (turn {turn + left})";
		var offered = mine.Select(e => (Entity: e, Card: CardDb.ById(e.CardId))).Where(x => x.Card != null && x.Card.DarkmoonPrizeTurn > 0).ToList();
		int taken = offered.Count(x => x.Entity.Zone == HearthDb.Enums.Zone.HAND || x.Entity.Zone == HearthDb.Enums.Zone.PLAY || x.Entity.Zone == HearthDb.Enums.Zone.GRAVEYARD);
		string sofar = offered.Count == 0 ? "no prizes yet" : $"prizes so far: {taken}, last offered from tier {offered.Max(x => x.Card.DarkmoonPrizeTurn)}";
		return $"Turn {turn}  ·  {next}  ·  {sofar}";
	}

	/// <summary>The card ids of our hero powers in play (Duos and some heroes have two).</summary>
	private static HashSet<string> MyHeroPowers()
	{
		var game = Core.Game;
		int me = game.Player.Id;
		return new HashSet<string>(game.Entities.Values.Where(e => e.IsInPlay && e.Controller == me && e.GetTag(HearthDb.Enums.GameTag.CARDTYPE) == (int)HearthDb.Enums.CardType.HERO_POWER && e.CardId != null).Select(e => e.CardId));
	}

	/// <summary>The first time the menu opens in a game: the tab of our hero's mechanic (buddies for E.T.C. ...), if it has one.</summary>
	private static bool PickHeroTab()
	{
		var mine = MyHeroPowers();
		if (mine.Count == 0)
		{
			return false; // no hero yet (still choosing): try again on the next open
		}
		int found = Array.FindIndex(Tabs, t => t.Givers.Any(g => mine.Contains(g.Power)));
		if (found >= 0 && found != CurrentTab)
		{
			Settings.Instance.discoveriesTab = found;
			Settings.Save();
		}
		return true;
	}

	/// <summary>A card's tribes, its own or (neutral ones) those it comes with.</summary>
	private static IEnumerable<string> Tribes(Card c) => c.Races.Where(r => !string.IsNullOrEmpty(r)).Concat(c.AssociatedRaces);

	private bool Found(Card card)
	{
		return searchQuery.Length == 0 || card.Name.IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0
			|| AnomalyModule.Clean(card.Text).IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0;
	}

	private void PaintTabs()
	{
		tabRow.Children.Clear();
		for (int i = 0; i < Tabs.Length; i++)
		{
			int index = i;
			bool on = index == CurrentTab;
			var label = new TextBlock { Text = Tabs[i].Label, FontFamily = Theme.TitleFont, FontSize = 16.0, Foreground = on ? Theme.OnAccent : Theme.Text, HorizontalAlignment = HorizontalAlignment.Center };
			var b = new Border { Child = label, Background = on ? Theme.Gold : Theme.Row, BorderBrush = Theme.GoldLine, BorderThickness = new Thickness(1.0), CornerRadius = new CornerRadius(14.0), Padding = new Thickness(16.0, 4.0, 16.0, 5.0), Margin = new Thickness(4.0, 0, 4.0, 0), Cursor = Cursors.Hand };
			b.MouseLeftButtonDown += (s, e) =>
			{
				e.Handled = true;
				if (index != CurrentTab)
				{
					Settings.Instance.discoveriesTab = index;
					Settings.Save();
					groupFilter = tribeFilter = null;
					searchBox.Text = "";
					shownKey = null;
				}
			};
			tabRow.Children.Add(b);
		}
	}

	private FrameworkElement FilterButton(string text, bool on, Action click)
	{
		var b = new Border
		{
			Background = on ? new SolidColorBrush(Theme.AccentAlpha(110)) : Theme.Frozen(Color.FromRgb(38, 42, 46)),
			BorderBrush = Brushes.Black,
			BorderThickness = new Thickness(0, 0, 0, 1.0),
			Padding = new Thickness(0, 7.0, 0, 7.0),
			Cursor = Cursors.Hand,
			Child = new TextBlock { Text = text, Foreground = on ? Theme.Gold : Brushes.White, FontSize = 13.0, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }
		};
		b.MouseLeftButtonDown += (s, e) =>
		{
			e.Handled = true;
			click();
			shownKey = null;
		};
		return b;
	}

	private FrameworkElement TribeButton(string tribe)
	{
		bool on = tribeFilter == tribe;
		var circle = new Ellipse { Width = 46.0, Height = 46.0, Fill = (Brush)TribesStrip.IconBrush(tribe) ?? Theme.Muted, Stroke = on ? Theme.Gold : Brushes.Black, StrokeThickness = on ? 3.0 : 1.5 };
		var stack = new StackPanel { Width = 74.0, Margin = new Thickness(3.0, 2.0, 3.0, 6.0) };
		stack.Children.Add(circle);
		stack.Children.Add(new TextBlock { Text = MinionTiersModule.TribeLabel(tribe), FontSize = 11.0, Foreground = on ? Theme.Gold : Theme.Text, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
		var host = new Border { Child = stack, Background = Brushes.Transparent, Cursor = Cursors.Hand, Opacity = tribeFilter == null || on ? 1.0 : 0.5, ToolTip = on ? "Show every tribe" : "Only " + MinionTiersModule.TribeLabel(tribe) };
		host.MouseLeftButtonDown += (s, e) =>
		{
			e.Handled = true;
			tribeFilter = on ? null : tribe;
			shownKey = null;
		};
		return host;
	}

	/// <summary>The whole card as the game draws it; its name shows until the picture is in (or if there is none).</summary>
	private static FrameworkElement CardTile(Card card)
	{
		var grid = new Grid { Width = 150.0, Height = 208.0, Margin = new Thickness(4.0) };
		var name = new Border
		{
			Background = Theme.Row,
			CornerRadius = new CornerRadius(8.0),
			Margin = new Thickness(14.0, 10.0, 14.0, 10.0),
			Child = new TextBlock { Text = card.Name, Foreground = Theme.Text, FontSize = 13.0, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6.0) }
		};
		grid.Children.Add(name);
		var picture = ArtCache.Card(card.Id);
		if (picture != null)
		{
			var image = new Image { Source = picture, Stretch = Stretch.Uniform };
			RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
			grid.Children.Add(image);
			// From disk it is there at once; from the web the name stays until it arrives (and if it never does).
			if (picture is System.Windows.Media.Imaging.BitmapImage web && web.IsDownloading)
			{
				web.DownloadCompleted += delegate { name.Visibility = Visibility.Collapsed; };
			}
			else
			{
				name.Visibility = Visibility.Collapsed;
			}
		}
		// Hovered: the card big beside it (and its golden copy after a moment), as in the game's own minion pool.
		grid.Background = Brushes.Transparent;
		CardPreview.Attach(grid, card.Id, Math.Round(Core.OverlayWindow.ViewHeight * 0.3));
		return grid;
	}
}
