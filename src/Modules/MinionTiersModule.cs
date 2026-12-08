using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>
/// Tavern tier buttons (1-7) at the top of the screen, like HDT's. Clicking one lists the minions (and tavern spells)
/// of that tier that can show up in this lobby, grouped by tribe, with card-type and keyword filters on the left.
/// Hovering a card shows it.
/// </summary>
public class MinionTiersModule : Module
{
	private const string EditName = "Minion tiers";

	private static readonly Regex Markup = new Regex(@"<[^>]+>|\[x\]|[$#](?=\d)|\{\d+\}", RegexOptions.Compiled);

	private Border root;

	private StackPanel bar;

	private Border listHost;

	private TextBlock details;

	private TextBlock turnText;

	private Border turnBox;

	private TextBlock timewarpText;

	private int timewarpsPassed;

	private int lastTimewarpCount = -1;

	private DateTime timewarpGame;

	private Border tierPlate;

	/// <summary>The tier buttons (the Timewarp pool sits under them by default).</summary>
	internal static FrameworkElement Bar;

	/// <summary>The whole panel (the Timewarp pool never fades it out).</summary>
	internal static FrameworkElement Root;

	private Image preview;

	private Border previewBox;

	private Image previewGolden;

	private System.Windows.Threading.DispatcherTimer goldenTimer;

	private string previewId;

	private ScrollViewer scroller;

	private Border listSlot;

	private StackPanel slots;

	private StackPanel stack;

	private StackPanel barRow;

	/// <summary>The list opens to the left of the buttons (they sit near the right edge of the screen).</summary>
	private bool openLeft;

	private Border filtersSlot;

	/// <summary>The search box with the list under it.</summary>
	private StackPanel listColumn;

	/// <summary>Lists already built this game, by tier + filters (switching tiers is then instant).</summary>
	private readonly Dictionary<string, (FrameworkElement Frame, ScrollViewer Scroller, List<string> Types, List<string> Keywords)> built = new Dictionary<string, (FrameworkElement, ScrollViewer, List<string>, List<string>)>();

	private string builtFor;

	private int prebuildNext = 1;

	private DateTime gameStart;

	/// <summary>Card type filter: a tribe, "ALL", "NEUTRAL", "SPELL", or null for everything.</summary>
	private string typeFilter;

	/// <summary>Keyword filter (Battlecry, Deathrattle...), or null.</summary>
	private string keywordFilter;

	/// <summary>The "All" button's tier: every tier in one list, grouped by tier.</summary>
	private const int AllTiers = 8;

	/// <summary>What is typed in the search box: names and card text, across every tier.</summary>
	private string searchQuery = "";

	private TextBox searchBox;

	/// <summary>Matches per tier while a filter or search is on (shown on the tier buttons), else null.</summary>
	private Dictionary<int, int> tierCounts;

	private readonly Dictionary<int, TextBlock> countBadges = new Dictionary<int, TextBlock>();

	private static readonly Regex Bold = new Regex(@"<b>(.*?)</b>", RegexOptions.Compiled);


	private readonly List<Border> tierButtons = new List<Border>();

	private int selectedTier;

	private string shownKey;

	private int shownMyTier = -1;

	private bool mouseDown;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	public override string Name => "Minion tiers";

	public override ModuleLog Log => BGCompanion.Log.Tribes;

	public override bool EnabledInSettings => Settings.Instance.showMinionTiers || Settings.Instance.showTurnCounter;

	protected override void OnStart()
	{
		bar = new StackPanel { Orientation = Orientation.Horizontal };
		for (int tier = 1; tier <= AllTiers; tier++)
		{
			bar.Children.Add(TierButton(tier));
		}
		details = new TextBlock
		{
			Foreground = Brushes.White,
			FontSize = 12.0,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(8.0, 6.0, 8.0, 8.0)
		};
		preview = new Image { Width = 210.0, Height = 290.0, Stretch = Stretch.Uniform };
		// The golden version shows beside it when the mouse stays on a minion.
		previewGolden = new Image { Width = 210.0, Height = 290.0, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed };
		var pictures = new StackPanel { Orientation = Orientation.Horizontal };
		pictures.Children.Add(preview);
		pictures.Children.Add(previewGolden);
		goldenTimer = new System.Windows.Threading.DispatcherTimer { Interval = CardPreview.GoldenDelay };
		goldenTimer.Tick += delegate
		{
			goldenTimer.Stop();
			string g = CardPreview.GoldenId(previewId);
			var pic = g != null ? ArtCache.GoldenCard(g) : null;
			if (pic != null && previewBox.Visibility == Visibility.Visible)
			{
				previewGolden.Source = pic;
				previewGolden.Visibility = Visibility.Visible;
				previewBox.Width = 428.0;
			}
		};
		var previewStack = new StackPanel();
		previewStack.Children.Add(pictures);
		previewStack.Children.Add(details);
		previewBox = new Border
		{
			Child = previewStack,
			Width = 214.0,
			Visibility = Visibility.Hidden,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
			IsHitTestVisible = false
		};
		// Below the buttons, left to right: the list, the filters (when open), the card picture. Everything is
		// left-aligned under the buttons so nothing shifts around when the content changes.
		listSlot = new Border { VerticalAlignment = VerticalAlignment.Top };
		filtersSlot = new Border { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6.0, 0.0, 0.0, 0.0) };
		// The search box sits on the list itself, so it moves with it when the list opens to the left.
		listColumn = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
		listColumn.Children.Add(SearchField());
		listColumn.Children.Add(listSlot);
		slots = new StackPanel { Orientation = Orientation.Horizontal };
		slots.Children.Add(listColumn);
		slots.Children.Add(filtersSlot);
		slots.Children.Add(previewBox);
		listHost = new Border
		{
			Child = slots,
			Visibility = Visibility.Collapsed,
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		};
		stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left };
		var barPlate = Bar = tierPlate = new Border
		{
			Child = bar,
			Background = Theme.Body,
			BorderBrush = Theme.Gold,
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(18.0),
			Padding = new Thickness(8.0, 2.0, 8.0, 2.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		turnText = new TextBlock { FontFamily = Theme.TitleFont, FontSize = 20.0, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center };
		// The next Timewarp, small under the turn number.
		timewarpText = new TextBlock { FontSize = 11.0, Foreground = Theme.Muted, HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed };
		// Wide enough for the longest Timewarp line, so the tier buttons never shift when it appears.
		var turnStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 150.0 };
		turnStack.Children.Add(turnText);
		turnStack.Children.Add(timewarpText);
		turnBox = new Border
		{
			Child = turnStack,
			Background = Theme.Header,
			BorderBrush = Theme.Outline,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(12.0, 4.0, 12.0, 4.0),
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		barRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
		barRow.Children.Add(turnBox);
		barRow.Children.Add(barPlate);
		stack.Children.Add(barRow);
		stack.Children.Add(listHost);
		root = new Border
		{
			Child = stack,
			Background = Brushes.Transparent,
			Visibility = Visibility.Collapsed,
			LayoutTransform = new ScaleTransform(1.0, 1.0)
		};
		// Whenever the panel changes size (list opens, the turn box grows), keep the buttons where they are at once.
		root.SizeChanged += (s, e) =>
		{
			if (!placing && !dragging)
			{
				Place();
			}
		};
		root.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += (s, e) =>
		{
			if (Settings.Instance.editOverlays)
			{
				double now = Settings.Instance.minionTiersScale;
				double val = EditMode.SnapScale(root, now, now + (e.Delta > 0 ? 0.1 : -0.1));
				Settings.Instance.minionTiersScale = Math.Round(Math.Max(0.5, Math.Min(2.0, val)), 3);
				Settings.Save();
				e.Handled = true;
			}
		};
		OverlayExtensions.SetIsOverlayHitTestVisible(root, true);
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Game);
		// Above the other panels; panels it covers while open step aside (OverlayLayout).
		Panel.SetZIndex(root, 1150);
		OverlayLayout.SetBlocker(root, () =>
		{
			if (listHost == null || listHost.Visibility != Visibility.Visible || !listHost.IsVisible || listHost.ActualWidth <= 0)
			{
				return Rect.Empty;
			}
			return listHost.TransformToAncestor(Core.OverlayCanvas).TransformBounds(new Rect(0, 0, listHost.ActualWidth, listHost.ActualHeight));
		});
		EditMode.Register(root, EditName);
		Root = root;
	}

	protected override void OnStop()
	{
		if (root != null)
		{
			EditMode.Unregister(root);
			Core.OverlayCanvas.Children.Remove(root);
			root = null;
		}
		tierButtons.Clear();
		shownKey = null;
	}

	protected override void OnHide()
	{
		if (root != null)
		{
			root.Visibility = Visibility.Collapsed;
		}
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		bool inGame = game.IsBattlegroundsMatch && !game.IsInMenu;
		if (root == null || !CardDb.Loaded || !(inGame || EditMode.Preview(EditName)))
		{
			OnHide();
			return;
		}
		root.Visibility = Visibility.Visible;
		double scale = Math.Max(0.5, Math.Min(2.0, Settings.Instance.minionTiersScale));
		var transform = (ScaleTransform)root.LayoutTransform;
		if (Math.Abs(transform.ScaleX - scale) > 0.001)
		{
			transform.ScaleX = transform.ScaleY = scale;
		}
		string turn = "Turn " + Math.Max(1, inGame ? game.GetTurnNumber() : 1);
		if (turnText.Text != turn)
		{
			turnText.Text = turn;
		}
		UpdateTimewarp(inGame);
		// The turn counter and the tier buttons can be switched on and off separately.
		var turnVis = Settings.Instance.showTurnCounter ? Visibility.Visible : Visibility.Collapsed;
		if (turnBox.Visibility != turnVis)
		{
			turnBox.Visibility = turnVis;
		}
		var tierVis = Settings.Instance.showMinionTiers ? Visibility.Visible : Visibility.Collapsed;
		if (tierPlate.Visibility != tierVis)
		{
			tierPlate.Visibility = tierVis;
			if (tierVis != Visibility.Visible)
			{
				selectedTier = 0;
				listHost.Visibility = Visibility.Collapsed;
				PaintButtons();
			}
		}
		if (scroller != null)
		{
			scroller.MaxHeight = Math.Max(200.0, Core.OverlayWindow.ViewHeight * 0.82 / scale);
		}
		int myTier = inGame ? (game.Player.Hero?.GetTag(HearthDb.Enums.GameTag.PLAYER_TECH_LEVEL) ?? 0) : 0;
		if (myTier != shownMyTier)
		{
			shownMyTier = myTier;
			PaintButtons();
		}
		// A new game or new tribes: forget the built lists, fetch the art for this lobby, and build every tier ahead
		// of time (one per tick, so the game never stutters) so opening one is instant.
		string lobby = string.Join(",", LobbyTribes.Seen.OrderBy(t => t)) + "|" + game.IsBattlegroundsDuosMatch;
		if (lobby != builtFor || game.StartTime != gameStart)
		{
			builtFor = lobby;
			gameStart = game.StartTime;
			built.Clear();
			prebuildNext = 1;
			shownKey = null;
			if (inGame)
			{
				var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
				bool duos = game.IsBattlegroundsDuosMatch;
				ArtCache.Prefetch(CardDb.All.Where(c => c.TechLevel > 0 && (c.IsBaconPoolMinion || c.IsBaconPoolSpell) && (duos || !c.IsDuosExclusive) && InLobby(c, tribes, true)).Select(c => c.Id).ToList());
			}
		}
		else if (inGame && prebuildNext <= 7 && Settings.Instance.showMinionTiers && LobbyTribes.Seen.Count > 0)
		{
			GetList(prebuildNext, game.IsBattlegroundsDuosMatch, null, null, "");
			prebuildNext++;
		}
		if (selectedTier > 0)
		{
			string key = selectedTier + "|" + typeFilter + "|" + keywordFilter + "|" + filtersOpen + "|" + searchQuery + "|" + lobby;
			if (key != shownKey)
			{
				shownKey = key;
				ShowList(selectedTier, game.IsBattlegroundsDuosMatch);
			}
		}
		if (!mouseDown)
		{
			Place();
		}
	}

	/// <summary>
	/// "Timewarp in 2 turns": the game counts down (in half-turns) to its next Timewarp shop on the game entity
	/// (BACON_TURNS_UNTIL_ALT_TAVERN). The first one of a game is a Minor Timewarp, the next a Major one.
	/// </summary>
	private void UpdateTimewarp(bool inGame)
	{
		var game = Core.Game;
		var ge = game.GameEntity;
		if (!inGame || ge == null || ge.GetTag((HearthDb.Enums.GameTag)RolcsysBGHelper.Game.GameTracker.TagId("BACON_ALT_TAVERN_SYSTEM_ACTIVE")) == 0)
		{
			timewarpText.Visibility = Visibility.Collapsed;
			return;
		}
		if (game.StartTime != timewarpGame)
		{
			timewarpGame = game.StartTime;
			timewarpsPassed = 0;
			lastTimewarpCount = -1;
		}
		int halfTurns = ge.GetTag((HearthDb.Enums.GameTag)RolcsysBGHelper.Game.GameTracker.TagId("BACON_TURNS_UNTIL_ALT_TAVERN"));
		int total = ge.GetTag((HearthDb.Enums.GameTag)RolcsysBGHelper.Game.GameTracker.TagId("BACON_TOTAL_TIMEWARPS_FOR_GAME"));
		// The countdown jumps back up after a Timewarp: count them. A 0 (tag not set yet at the start, or the
		// Timewarp turn itself) is skipped, else the first countdown looked like a jump and the Minor one read "Major".
		if (lastTimewarpCount > 0 && halfTurns > lastTimewarpCount + 1)
		{
			timewarpsPassed++;
		}
		if (halfTurns > 0)
		{
			lastTimewarpCount = halfTurns;
		}
		string text;
		Brush brush = Theme.Muted;
		string kind = timewarpsPassed == 0 ? "Minor Timewarp" : "Major Timewarp";
		if (total > 0 && timewarpsPassed >= total)
		{
			text = null;
		}
		else if (halfTurns <= 0)
		{
			// No countdown on the game entity (yet): go by the usual schedule, turns 6 and 9.
			int gameTurn = (ge.GetTag(HearthDb.Enums.GameTag.TURN) + 1) / 2;
			int next = gameTurn <= 6 ? 6 : gameTurn <= 9 ? 9 : 0;
			kind = next == 9 ? "Major Timewarp" : "Minor Timewarp";
			if (next == 0)
			{
				text = null;
			}
			else if (next == gameTurn)
			{
				text = kind + " now";
				brush = Theme.Gold;
			}
			else
			{
				text = next - gameTurn == 1 ? kind + " next turn" : $"{kind} in {next - gameTurn} turns";
				if (next - gameTurn == 1)
				{
					brush = Theme.Gold;
				}
			}
		}
		else
		{
			int turns = (halfTurns + 1) / 2;
			text = turns <= 1 ? kind + " next turn" : $"{kind} in {turns} turns";
			if (turns <= 1)
			{
				brush = Theme.Gold;
			}
		}
		if (text == null)
		{
			timewarpText.Visibility = Visibility.Collapsed;
			return;
		}
		timewarpText.Text = text;
		timewarpText.Foreground = brush;
		timewarpText.Visibility = Visibility.Visible;
	}

	private bool placing;

	private void Place()
	{
		if (placing || root == null)
		{
			return;
		}
		placing = true;
		try
		{
			PlaceNow();
		}
		finally
		{
			placing = false;
		}
	}

	private void PlaceNow()
	{
		var window = Core.OverlayWindow;
		double width = window.ViewWidth;
		double height = window.ViewHeight;
		root.UpdateLayout();
		double scale = ((ScaleTransform)root.LayoutTransform).ScaleX;
		double barWidth = bar.ActualWidth * scale;
		// The tier buttons never move: whatever opens below (list, filters, card picture), the panel is placed
		// so that the buttons stay exactly where they were put. (Re-centring it made the buttons jump away
		// from under the mouse, so the next click hit the wrong tier.)
		double barLeft = Settings.Instance.minionTiersX < 0.0 ? (width - barWidth) / 2.0 : Settings.Instance.minionTiersX * width;
		// Near the right edge there is no room for the list, filters and card picture to the right of the
		// buttons: open them to the left instead (mirrored), so nothing is cut off by the screen edge.
		// Decided by which half of the screen the buttons are on, not by the list's width, so it does not
		// flip between tiers (which made the panel jump when clicking quickly).
		bool left = barLeft + barWidth / 2.0 > width / 2.0;
		if (left != openLeft)
		{
			openLeft = left;
			var align = openLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left;
			stack.HorizontalAlignment = align;
			barRow.HorizontalAlignment = align;
			listHost.HorizontalAlignment = align;
			slots.Children.Clear();
			var order = openLeft ? new UIElement[] { previewBox, filtersSlot, listColumn } : new UIElement[] { listColumn, filtersSlot, previewBox };
			foreach (var element in order)
			{
				slots.Children.Add(element);
			}
			previewBox.Margin = openLeft ? new Thickness(0.0, 0.0, 6.0, 0.0) : new Thickness(6.0, 0.0, 0.0, 0.0);
			filtersSlot.Margin = previewBox.Margin;
			root.UpdateLayout();
		}
		double offset = BarOffset() * scale;
		Canvas.SetLeft(root, Math.Round(barLeft - offset));
		Canvas.SetTop(root, Math.Max(0.0, Settings.Instance.minionTiersY * height));
	}

	/// <summary>How far the tier buttons are from the panel's left edge (unscaled).</summary>
	private double BarOffset()
	{
		try
		{
			return bar.TranslatePoint(new Point(0.0, 0.0), root).X;
		}
		catch (InvalidOperationException)
		{
			return 0.0;
		}
	}

	private Border TierButton(int tier)
	{
		var face = new Grid { Width = 30.0, Height = 30.0 };
		if (tier == AllTiers)
		{
			face.Width = 34.0;
			face.Children.Add(Theme.CenteredText("All", Theme.TitleFont, 15.0, Brushes.White, outline: true));
		}
		else
		{
			face.Children.Add(new Image { Source = RolcsysBGHelper.App.Art.Get($"tier-{tier}.png") });
		}
		// How many minions of this tier match the filter or search (hidden when none is on).
		var count = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, Margin = new Thickness(4.0, 0.0, 4.0, 0.0) };
		countBadges[tier] = count;
		face.Children.Add(new Border
		{
			Child = count,
			Background = Theme.Gold,
			CornerRadius = new CornerRadius(7.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, -4.0, -6.0, 0.0),
			IsHitTestVisible = false,
			Visibility = Visibility.Collapsed
		});
		var button = new Border
		{
			Child = face,
			Padding = new Thickness(3.0),
			Margin = new Thickness(1.0, 0.0, 1.0, 0.0),
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(0.0, 0.0, 0.0, 2.0),
			Cursor = Cursors.Hand,
			Background = Brushes.Transparent,
			Tag = tier
		};
		button.MouseLeftButtonDown += (s, e) =>
		{
			if (Settings.Instance.editOverlays)
			{
				return;
			}
			// A quick second click on the same tier (a double click) keeps it open instead of flicking it shut.
			selectedTier = (selectedTier == tier && e.ClickCount < 2) ? 0 : tier;
			shownKey = null;
			if (selectedTier == 0 && Core.OverlayWindow?.Typing == true)
			{
				Core.OverlayWindow.EndTyping();
			}
			listHost.Visibility = (selectedTier > 0) ? Visibility.Visible : Visibility.Collapsed;
			PaintButtons();
			// Re-place straight away, so the buttons never spend a frame somewhere else.
			Place();
			e.Handled = true;
		};
		tierButtons.Add(button);
		return button;
	}

	private void PaintButtons()
	{
		foreach (var b in tierButtons)
		{
			int tier = (int)b.Tag;
			b.Background = (tier == selectedTier) ? new SolidColorBrush(Theme.AccentAlpha(90)) : Brushes.Transparent;
			// Your current tavern tier is underlined.
			b.BorderBrush = (tier == shownMyTier) ? Theme.Gold : Brushes.Transparent;
			b.Opacity = (shownMyTier > 0 && tier > shownMyTier + 1 && tier != AllTiers && tier != selectedTier) ? 0.65 : 1.0;
			if (!countBadges.TryGetValue(tier, out var count))
			{
				continue;
			}
			if (tierCounts == null)
			{
				((Border)count.Parent).Visibility = Visibility.Collapsed;
				continue;
			}
			int n = tier == AllTiers ? tierCounts.Values.Sum() : tierCounts.TryGetValue(tier, out int c) ? c : 0;
			count.Text = n.ToString();
			((Border)count.Parent).Visibility = Visibility.Visible;
			// Tiers with nothing that matches fade out.
			if (n == 0 && tier != selectedTier)
			{
				b.Opacity = 0.35;
			}
		}
	}

	/// <summary>Whether a card can show up in a lobby with these tribes.</summary>
	internal static bool InLobby(Card card, HashSet<string> tribes, bool complete)
	{
		var races = card.Races.Where(r => !string.IsNullOrEmpty(r)).ToArray();
		if (races.Contains("ALL"))
		{
			return true;
		}
		if (races.Length > 0)
		{
			return races.Any(tribes.Contains);
		}
		// Neutral: some only come with certain tribes.
		return card.AssociatedRaces.Length == 0 || card.AssociatedRaces.Any(tribes.Contains);
	}

	private void ShowList(int tier, bool duos)
	{
		var list = GetList(tier, duos, typeFilter, keywordFilter, searchQuery);
		if (listSlot.Child != list.Frame)
		{
			if (list.Frame.Parent is Border previous && previous != listSlot)
			{
				previous.Child = null;
			}
			listSlot.Child = list.Frame;
		}
		scroller = list.Scroller;
		scroller.ScrollToVerticalOffset(0.0);
		// Filters stay on when you switch tiers: a tier without the active one still lists it, so it can be turned off.
		var types = list.Types.ToList();
		if (typeFilter != null && !types.Contains(typeFilter))
		{
			types.Add(typeFilter);
		}
		var keywords = list.Keywords.ToList();
		if (keywordFilter != null && !keywords.Contains(keywordFilter))
		{
			keywords.Add(keywordFilter);
		}
		filtersSlot.Child = filtersOpen ? Filters(types, keywords) : null;
		previewBox.Visibility = Visibility.Hidden;
		UpdateCounts(duos);
	}

	/// <summary>Matches per tier for the tier buttons, while a filter or search is on.</summary>
	private void UpdateCounts(bool duos)
	{
		tierCounts = null;
		if (typeFilter != null || keywordFilter != null || searchQuery.Length > 0)
		{
			var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
			var pool = Pool(AllTiers, duos, tribes, LobbyTribes.Complete);
			tierCounts = Matching(Sections(pool, tribes), typeFilter, keywordFilter, searchQuery)
				.GroupBy(c => c.TechLevel).ToDictionary(g => g.Key, g => g.Count());
		}
		PaintButtons();
	}

	/// <summary>The cards of a tier (or every tier) that can show up in this lobby.</summary>
	private static List<Card> Pool(int tier, bool duos, HashSet<string> tribes, bool complete)
	{
		return CardDb.All.Where(c => c.TechLevel > 0 && (tier == AllTiers || c.TechLevel == tier) && (c.IsBaconPoolMinion || c.IsBaconPoolSpell) && (duos || !c.IsDuosExclusive) && InLobby(c, tribes, complete)).ToList();
	}

	/// <summary>Sections in HDT's order: each lobby tribe, then minions of every tribe, neutral minions, spells.</summary>
	private static List<(string Key, string Title, List<Card> Cards)> Sections(List<Card> pool, HashSet<string> tribes)
	{
		var sections = new List<(string Key, string Title, List<Card> Cards)>();
		foreach (string tribe in tribes.OrderBy(TribeLabel))
		{
			sections.Add((tribe, Plural(TribeLabel(tribe)), pool.Where(c => c.IsBaconPoolMinion && (c.Races.Contains(tribe) || (c.Races.Length == 0 && c.AssociatedRaces.Contains(tribe)))).OrderBy(c => c.Name).ToList()));
		}
		sections.Add(("ALL", "All tribes", pool.Where(c => c.IsBaconPoolMinion && c.Races.Contains("ALL")).OrderBy(c => c.Name).ToList()));
		sections.Add(("NEUTRAL", "Neutral", pool.Where(c => c.IsBaconPoolMinion && c.Races.Length == 0 && c.AssociatedRaces.Length == 0).OrderBy(c => c.Name).ToList()));
		sections.Add(("SPELL", "Spells", pool.Where(c => c.IsBaconPoolSpell).OrderBy(c => c.Cost).ThenBy(c => c.Name).ToList()));
		sections.RemoveAll(x => x.Cards.Count == 0);
		return sections;
	}

	/// <summary>The cards that pass the type, keyword and search filters (each card once).</summary>
	private static List<Card> Matching(List<(string Key, string Title, List<Card> Cards)> sections, string type, string keyword, string query)
	{
		return sections.Where(s => type == null || s.Key == type).SelectMany(s => s.Cards)
			.Where(c => (keyword == null || Keywords(c).Contains(keyword)) && Found(c, query)).Distinct().ToList();
	}

	/// <summary>The search: part of the name or of the card text ("taunt", "gain divine"), case ignored.</summary>
	private static bool Found(Card card, string query)
	{
		return query.Length == 0 || (card.Name ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
			|| Markup.Replace(card.Text ?? "", "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
	}

	/// <summary>
	/// The search box above the list. Clicking it lets the overlay take the keyboard (as the comps search does);
	/// Esc clears the text, a second Esc gives the keyboard back to the game.
	/// </summary>
	private FrameworkElement SearchField()
	{
		searchBox = new TextBox
		{
			FontFamily = Theme.Ui,
			FontSize = 12.5,
			Padding = new Thickness(20.0, 3.0, 4.0, 4.0),
			BorderThickness = new Thickness(1.0),
			VerticalContentAlignment = VerticalAlignment.Center,
			ToolTip = "Name or card text, all tiers (\"taunt\", \"gain divine\"). Esc clears"
		};
		// (Theme brushes are set in code, never in styles: see DEVELOPMENT.md.)
		searchBox.Background = Theme.Body;
		searchBox.Foreground = Theme.Text;
		searchBox.CaretBrush = Theme.Gold;
		searchBox.SelectionBrush = Theme.Gold;
		searchBox.BorderBrush = Theme.Outline;
		var hint = new TextBlock
		{
			Text = "Search all tiers",
			FontFamily = Theme.Ui,
			FontSize = 12.0,
			FontStyle = FontStyles.Italic,
			Foreground = Theme.Muted,
			IsHitTestVisible = false,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(22.0, 0.0, 0.0, 1.0)
		};
		var icon = new TextBlock
		{
			Text = "",
			FontFamily = Theme.GlyphFont,
			FontSize = 12.0,
			Foreground = Theme.Muted,
			IsHitTestVisible = false,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(6.0, 1.0, 0.0, 0.0)
		};
		var field = new Grid { Width = 252.0, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0.0, 0.0, 0.0, 4.0) };
		field.Children.Add(searchBox);
		field.Children.Add(icon);
		field.Children.Add(hint);
		searchBox.PreviewMouseLeftButtonDown += delegate
		{
			Core.OverlayWindow?.BeginTyping(searchBox);
		};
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
					Core.OverlayWindow?.EndTyping();
				}
			}
		};
		return field;
	}

	/// <summary>The list for a tier and filters, built once and then reused.</summary>
	private (FrameworkElement Frame, ScrollViewer Scroller, List<string> Types, List<string> Keywords) GetList(int tier, bool duos, string type, string keyword, string query)
	{
		// A search goes through every tier, whichever tier button is open.
		bool searching = query.Length > 0;
		if (searching)
		{
			tier = AllTiers;
		}
		string cacheKey = tier + "|" + type + "|" + keyword;
		// Search lists are not kept: one per typed letter would pile up.
		if (!searching && built.TryGetValue(cacheKey, out var done))
		{
			return done;
		}
		var started = DateTime.Now;
		var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
		bool complete = LobbyTribes.Complete;
		var pool = Pool(tier, duos, tribes, complete);
		var sections = Sections(pool, tribes);
		var keywords = pool.SelectMany(Keywords).Distinct().OrderBy(k => k).ToList();
		// All tiers (and a search) are grouped by tier, names that match the search first; one tier by tribe.
		var groups = tier != AllTiers
			? sections.Where(s => type == null || s.Key == type).Select(s => (s.Title, Cards: s.Cards.Where(c => keyword == null || Keywords(c).Contains(keyword)).ToList())).ToList()
			: Matching(sections, type, keyword, query).GroupBy(c => c.TechLevel).OrderBy(g => g.Key)
				.Select(g => ($"Tier {g.Key}", Cards: g.OrderBy(c => c.IsBaconPoolSpell ? 1 : 0)
					.ThenBy(c => searching && (c.Name ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 ? 1 : 0)
					.ThenBy(c => c.Name).ToList())).ToList();

		var list = new StackPanel { Width = 250.0 };
		if (!complete)
		{
			list.Children.Add(new TextBlock
			{
				Text = tribes.Count == 0 ? "Lobby tribes not found yet: neutral minions and spells only." : $"Showing the {tribes.Count} tribe(s) found so far.",
				Foreground = Theme.Muted,
				FontSize = 11.0,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(6.0, 4.0, 6.0, 4.0)
			});
		}
		int shown = 0;
		foreach (var (title, rows) in groups)
		{
			if (rows.Count == 0)
			{
				continue;
			}
			list.Children.Add(SectionHeader(title));
			foreach (var card in rows)
			{
				list.Children.Add(Row(card));
				shown++;
			}
		}
		if (shown == 0)
		{
			list.Children.Add(new TextBlock { Text = searching ? $"Nothing in this lobby matches \"{query}\"." : "Nothing matches the filters.", Foreground = Theme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8.0) });
		}
		var sc = new ScrollViewer
		{
			Content = list,
			VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			MaxHeight = Math.Max(200.0, Core.OverlayWindow.ViewHeight * 0.82)
		};
		// Keep the rows as one ready-made bitmap that scrolling only moves, instead of redrawing every row.
		// Not for the all-tier list: a bitmap that tall (200 rows) can be past the graphics card's size limit.
		if (shown <= 80)
		{
			list.CacheMode = new BitmapCache { EnableClearType = false, RenderAtScale = 1.0, SnapsToDevicePixels = true };
		}
		SmoothScroll(sc);
		var listStack = new StackPanel();
		listStack.Children.Add(ListHeader(searching ? "Search" : tier == AllTiers ? "All tiers" : $"Tier {tier}", type, keyword));
		listStack.Children.Add(sc);
		// No drop shadow here: an effect on a scrolling panel makes every scroll step expensive.
		var listFrame = new Border
		{
			Child = listStack,
			Background = Theme.Body,
			BorderBrush = Theme.Outline,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(1.0),
			VerticalAlignment = VerticalAlignment.Top
		};
		var result = (listFrame, sc, sections.Select(x => x.Key).ToList(), keywords);
		if (!searching)
		{
			built[cacheKey] = result;
		}
		Log.Debug($"minion tiers: built tier {tier} ({type ?? "-"}/{keyword ?? "-"}), {pool.Count} cards, {(DateTime.Now - started).TotalMilliseconds:0} ms");
		return result;
	}

	/// <summary>Filters (card types, keywords) stay closed until asked for.</summary>
	private bool filtersOpen;

	private FrameworkElement ListHeader(string heading, string type, string keyword)
	{
		var grid = new Grid { Background = new SolidColorBrush(Color.FromRgb(22, 24, 27)), Height = 30.0 };
		var title = Theme.CenteredText(heading, Theme.TitleFont, 15.0, Brushes.White, outline: true);
		((FrameworkElement)title).HorizontalAlignment = HorizontalAlignment.Left;
		((FrameworkElement)title).Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		grid.Children.Add(title);
		int active = (type != null ? 1 : 0) + (keyword != null ? 1 : 0);
		var tint = active > 0 ? Theme.Gold : Theme.Muted;
		var label = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		label.Children.Add(new TextBlock { Text = "\uE71C", FontFamily = Theme.GlyphFont, FontSize = 12.0, Foreground = tint, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 1.0, 5.0, 0.0) });
		label.Children.Add(new TextBlock { Text = "Filters" + (active > 0 ? $" ({active})" : ""), FontFamily = Theme.Ui, FontSize = 12.0, Foreground = tint, VerticalAlignment = VerticalAlignment.Center });
		var button = new Border
		{
			Child = label,
			Background = Brushes.Transparent,
			Cursor = Cursors.Hand,
			Padding = new Thickness(8.0, 4.0, 8.0, 4.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Center
		};
		button.MouseLeftButtonDown += (s, e) =>
		{
			filtersOpen = !filtersOpen;
			shownKey = null;
			e.Handled = true;
		};
		grid.Children.Add(button);
		if (active > 0)
		{
			var clear = new Border
			{
				Child = new TextBlock { Text = "Clear", Foreground = Theme.Muted, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center },
				Background = Brushes.Transparent,
				Cursor = Cursors.Hand,
				Padding = new Thickness(6.0, 4.0, 6.0, 4.0),
				HorizontalAlignment = HorizontalAlignment.Right,
				Margin = new Thickness(0.0, 0.0, 92.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			clear.MouseLeftButtonDown += (s, e) =>
			{
				typeFilter = keywordFilter = null;
				shownKey = null;
				e.Handled = true;
			};
			grid.Children.Add(clear);
		}
		return grid;
	}

	/// <summary>Mouse-wheel scrolling that glides instead of jumping a step at a time.</summary>
	private static void SmoothScroll(ScrollViewer viewer)
	{
		double target = 0.0;
		bool running = false;
		EventHandler step = null;
		step = (s, e) =>
		{
			double now = viewer.VerticalOffset;
			double next = now + (target - now) * 0.22;
			if (Math.Abs(target - next) < 0.5)
			{
				next = target;
			}
			viewer.ScrollToVerticalOffset(next);
			if (next == target)
			{
				CompositionTarget.Rendering -= step;
				running = false;
			}
		};
		viewer.PreviewMouseWheel += (s, e) =>
		{
			if (!running)
			{
				target = viewer.VerticalOffset;
			}
			target = Math.Max(0.0, Math.Min(viewer.ScrollableHeight, target - e.Delta * 0.9));
			if (!running)
			{
				running = true;
				CompositionTarget.Rendering += step;
			}
			e.Handled = true;
		};
		viewer.Unloaded += delegate
		{
			if (running)
			{
				CompositionTarget.Rendering -= step;
				running = false;
			}
		};
	}

	internal static string Plural(string label) => label.EndsWith("s", StringComparison.Ordinal) ? label : label + "s";

	/// <summary>Keywords of a card, from the bold words in its text (so new ones like Rally show up by themselves).</summary>
	private static IEnumerable<string> Keywords(Card card)
	{
		var found = new HashSet<string>();
		string text = card.Text ?? "";
		foreach (Match m in Bold.Matches(text))
		{
			string k = Regex.Replace(m.Groups[1].Value, @"\(\d+\)|[:.\d]", "").Trim(' ', '-', '\u2013', ',');
			if (k.Length >= 3 && k.Length <= 20 && !k.Contains("<"))
			{
				found.Add(System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(k.ToLowerInvariant()));
			}
		}
		if (text.IndexOf("end of your turn", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			found.Add("End Of Turn");
		}
		return found;
	}

	private FrameworkElement Filters(List<string> types, List<string> keywords)
	{
		var panel = new StackPanel { Width = 230.0 };
		panel.Children.Add(FilterHeader("Card Types"));
		var icons = new WrapPanel { Margin = new Thickness(6.0, 6.0, 6.0, 8.0) };
		foreach (string type in types)
		{
			icons.Children.Add(TypeButton(type));
		}
		panel.Children.Add(icons);
		if (keywords.Count > 0)
		{
			panel.Children.Add(FilterHeader("Mechanics"));
			foreach (string k in keywords)
			{
				panel.Children.Add(KeywordButton(k));
			}
		}
		return new Border
		{
			Child = panel,
			Background = Theme.Body,
			BorderBrush = Theme.Outline,
			BorderThickness = new Thickness(1.0),
			VerticalAlignment = VerticalAlignment.Top
		};
	}

	private static FrameworkElement FilterHeader(string text)
	{
		var b = new Border
		{
			Background = new SolidColorBrush(Color.FromRgb(22, 24, 27)),
			Padding = new Thickness(0.0, 7.0, 0.0, 7.0)
		};
		b.Child = Theme.CenteredText(text, Theme.TitleFont, 15.0, Brushes.White, outline: true);
		return b;
	}

	private FrameworkElement TypeButton(string type)
	{
		Brush fill = type == "ALL" ? TypeArt(type) ?? Theme.Frozen(Color.FromRgb(120, 80, 150))
			: type == "NEUTRAL" ? TypeArt(type) ?? Theme.Frozen(Color.FromRgb(110, 100, 90))
			: type == "SPELL" ? TypeArt(type) ?? Theme.Frozen(Color.FromRgb(200, 150, 40))
			: (Brush)TribesStrip.IconBrush(type) ?? Theme.Muted;
		string caption = type == "ALL" ? "ALL" : type == "NEUTRAL" ? "NEUTRAL" : type == "SPELL" ? "SPELL" : TribeLabel(type).ToUpperInvariant();
		bool on = typeFilter == type;
		var circle = new Ellipse
		{
			Width = 34.0,
			Height = 34.0,
			Fill = fill,
			Stroke = on ? Theme.Gold : Brushes.Black,
			StrokeThickness = on ? 2.5 : 1.5
		};
		var stackp = new StackPanel { Margin = new Thickness(2.0, 0.0, 2.0, 4.0), Width = 40.0 };
		stackp.Children.Add(circle);
		stackp.Children.Add(new Border
		{
			Background = Brushes.Black,
			CornerRadius = new CornerRadius(2.0),
			Margin = new Thickness(0.0, -6.0, 0.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			Child = new TextBlock { Text = caption, FontSize = 7.5, Foreground = Brushes.White, Margin = new Thickness(2.0, 0.0, 2.0, 0.0) }
		});
		var host = new Border { Child = stackp, Background = Brushes.Transparent, Cursor = Cursors.Hand, Opacity = typeFilter == null || on ? 1.0 : 0.55 };
		host.MouseLeftButtonDown += (s, e) =>
		{
			typeFilter = on ? null : type;
			shownKey = null;
			e.Handled = true;
		};
		return host;
	}

	private static readonly Dictionary<string, Brush> typeArt = new Dictionary<string, Brush>();

	/// <summary>
	/// A picture for the ALL / NEUTRAL / SPELL buttons, which have no tribe icon: the art of the lowest-tier card of
	/// that kind, as tribes without a bundled icon get. Null (plain colour) until the card data is in.
	/// </summary>
	private static Brush TypeArt(string type)
	{
		if (typeArt.TryGetValue(type, out var brush))
		{
			return brush;
		}
		var card = CardDb.All.Where(c => c.TechLevel > 0 && (type == "SPELL" ? c.IsBaconPoolSpell
				: c.IsBaconPoolMinion && (type == "ALL" ? c.Races.Contains("ALL") : c.Races.Length == 0 && c.AssociatedRaces.Length == 0)))
			.OrderBy(c => c.TechLevel).ThenBy(c => c.DbfId).FirstOrDefault();
		brush = card == null ? null : DeityIcon.ArtBrush(card.Id);
		if (brush != null)
		{
			typeArt[type] = brush;
		}
		return brush;
	}

	private FrameworkElement KeywordButton(string keyword)
	{
		bool on = keywordFilter == keyword;
		var b = new Border
		{
			Background = on ? new SolidColorBrush(Theme.AccentAlpha(110)) : new SolidColorBrush(Color.FromRgb(38, 42, 46)),
			BorderBrush = Brushes.Black,
			BorderThickness = new Thickness(0.0, 0.0, 0.0, 1.0),
			Padding = new Thickness(0.0, 6.0, 0.0, 6.0),
			Cursor = Cursors.Hand,
			Child = new TextBlock { Text = keyword, Foreground = Brushes.White, FontSize = 12.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }
		};
		b.MouseEnter += delegate
		{
			if (!on)
			{
				b.Background = new SolidColorBrush(Color.FromRgb(52, 57, 62));
			}
		};
		b.MouseLeave += delegate
		{
			if (!on)
			{
				b.Background = new SolidColorBrush(Color.FromRgb(38, 42, 46));
			}
		};
		b.MouseLeftButtonDown += (s, e) =>
		{
			keywordFilter = on ? null : keyword;
			shownKey = null;
			e.Handled = true;
		};
		return b;
	}

	private static FrameworkElement SectionHeader(string title)
	{
		var b = new Border
		{
			Background = new LinearGradientBrush(Color.FromRgb(36, 62, 98), Color.FromRgb(24, 40, 66), 90.0),
			BorderBrush = Brushes.Black,
			BorderThickness = new Thickness(0.0, 1.0, 0.0, 1.0),
			Height = 28.0,
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
		};
		var text = Theme.CenteredText(title, Theme.TitleFont, 15.0, Brushes.White, outline: true);
		((FrameworkElement)text).HorizontalAlignment = HorizontalAlignment.Left;
		((FrameworkElement)text).Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		b.Child = text;
		return b;
	}

	internal static readonly Brush RowBack = Theme.Frozen(Color.FromRgb(24, 26, 29));

	internal static readonly Brush ArtMask = MakeArtMask();

	internal static readonly Brush NameShade = MakeNameShade();

	private static Brush MakeArtMask()
	{
		var b = new LinearGradientBrush { StartPoint = new Point(0.0, 0.5), EndPoint = new Point(1.0, 0.5) };
		b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.0));
		b.GradientStops.Add(new GradientStop(Color.FromArgb(150, 0, 0, 0), 0.35));
		b.GradientStops.Add(new GradientStop(Color.FromArgb(255, 0, 0, 0), 0.7));
		b.Freeze();
		return b;
	}

	private static Brush MakeNameShade()
	{
		var b = new LinearGradientBrush { StartPoint = new Point(0.0, 0.5), EndPoint = new Point(1.0, 0.5) };
		b.GradientStops.Add(new GradientStop(Color.FromArgb(170, 0, 0, 0), 0.0));
		b.GradientStops.Add(new GradientStop(Color.FromArgb(90, 0, 0, 0), 0.55));
		b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.85));
		b.Freeze();
		return b;
	}

	private FrameworkElement Row(Card card)
	{
		const double height = 38.0;
		var grid = new Grid { Height = height, ClipToBounds = true, Background = RowBack, Cursor = Cursors.Hand };
		var art = ArtCache.Art(card.Id);
		if (art != null)
		{
			// A strip across the middle of the art, fading out smoothly towards the name.
			// Only the inner part of the picture: some card art has a white edge.
			var brush = new ImageBrush(art)
			{
				Stretch = Stretch.UniformToFill,
				ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
				Viewbox = new Rect(0.1, 0.25, 0.8, 0.3),
				AlignmentY = AlignmentY.Center
			};
			RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
			grid.Children.Add(new Rectangle
			{
				Fill = brush,
				Width = 170.0,
				HorizontalAlignment = HorizontalAlignment.Right,
				OpacityMask = ArtMask,
				IsHitTestVisible = false
			});
		}
		// A soft dark band behind the name keeps it readable over bright art.
		grid.Children.Add(new Rectangle { Fill = NameShade, IsHitTestVisible = false });
		var name = Theme.CenteredText(card.Name, Theme.TitleFont, 14.0, Brushes.White, outline: true, null, 2.6);
		((FrameworkElement)name).HorizontalAlignment = HorizontalAlignment.Left;
		((FrameworkElement)name).Margin = new Thickness(8.0, 0.0, card.IsBaconPoolSpell ? 34.0 : 6.0, 0.0);
		grid.Children.Add(name);
		if (card.IsBaconPoolSpell)
		{
			var coin = new Grid { Width = 24.0, Height = 24.0, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0.0, 0.0, 6.0, 0.0) };
			coin.Children.Add(new Ellipse
			{
				Fill = new RadialGradientBrush(Color.FromRgb(255, 214, 102), Color.FromRgb(196, 134, 22)),
				Stroke = Brushes.Black,
				StrokeThickness = 1.5
			});
			coin.Children.Add(Theme.CenteredText(card.Cost.ToString(), Theme.TitleFont, 13.0, Brushes.Black, outline: false));
			grid.Children.Add(coin);
		}
		// Hover outline drawn on top, so the row never changes size (that made the list twitch).
		var outline = new Rectangle { Stroke = Theme.Gold, StrokeThickness = 1.5, IsHitTestVisible = false, Visibility = Visibility.Hidden };
		grid.Children.Add(outline);
		var frame = new Border
		{
			Child = grid,
			BorderBrush = Brushes.Black,
			BorderThickness = new Thickness(0.0, 0.0, 0.0, 1.0)
		};
		frame.MouseEnter += delegate
		{
			outline.Visibility = Visibility.Visible;
			ShowCard(card, frame);
		};
		frame.MouseLeave += delegate
		{
			outline.Visibility = Visibility.Hidden;
			previewBox.Visibility = Visibility.Hidden;
			goldenTimer.Stop();
		};
		return frame;
	}

	/// <summary>The card itself next to the list (Battlegrounds render from HearthstoneJSON), with its text under it.</summary>
	private void ShowCard(Card card, FrameworkElement row)
	{
		string text = Markup.Replace(card.Text ?? "", "").Replace("\n", " ").Replace("  ", " ").Trim();
		details.Text = card.Name + (card.IsBaconPoolMinion ? $"  {card.Attack}/{card.Health}" : "") + (text.Length > 0 ? "\n" + text : "");
		var picture = ArtCache.Card(card.Id);
		previewId = card.Id;
		previewGolden.Visibility = Visibility.Collapsed;
		previewBox.Width = 214.0;
		goldenTimer.Stop();
		goldenTimer.Start();
		preview.Source = picture;
		preview.Visibility = picture != null ? Visibility.Visible : Visibility.Collapsed;
		previewBox.Background = Theme.Body;
		previewBox.Visibility = Visibility.Visible;
	}

	internal static string TribeLabel(string tribe)
	{
		if (TribesStrip.Tribes.TryGetValue(tribe, out var info))
		{
			return info.Label;
		}
		string lower = tribe.ToLowerInvariant();
		return char.ToUpperInvariant(lower[0]) + lower.Substring(1);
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
			Settings.Instance.minionTiersX = (left + BarOffset() * ((ScaleTransform)root.LayoutTransform).ScaleX) / width;
			Settings.Instance.minionTiersY = top / height;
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
		dragging = false;
		if (e != null)
		{
			e.Handled = true;
		}
	}
}
