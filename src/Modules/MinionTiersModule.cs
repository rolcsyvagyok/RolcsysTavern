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

	private Border tierPlate;

	private Image preview;

	private Border previewBox;

	private ScrollViewer scroller;

	/// <summary>Card type filter: a tribe, "ALL", "NEUTRAL", "SPELL", or null for everything.</summary>
	private string typeFilter;

	/// <summary>Keyword filter (Battlecry, Deathrattle...), or null.</summary>
	private string keywordFilter;

	private static readonly Regex Bold = new Regex(@"<b>(.*?)</b>", RegexOptions.Compiled);

	private static readonly Dictionary<string, ImageSource> tiles = new Dictionary<string, ImageSource>();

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
		for (int tier = 1; tier <= 7; tier++)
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
		preview = new Image { Width = 210.0, Stretch = Stretch.Uniform };
		var previewStack = new StackPanel();
		previewStack.Children.Add(preview);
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
		listHost = new Border
		{
			Visibility = Visibility.Collapsed,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		};
		var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
		var barPlate = tierPlate = new Border
		{
			Child = bar,
			Background = Theme.Body,
			BorderBrush = Theme.Gold,
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(18.0),
			Padding = new Thickness(8.0, 2.0, 8.0, 2.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		turnText = new TextBlock { FontFamily = Theme.TitleFont, FontSize = 20.0, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
		turnBox = new Border
		{
			Child = turnText,
			Background = Theme.Header,
			BorderBrush = Theme.Outline,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(12.0, 4.0, 12.0, 4.0),
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		var barRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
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
		root.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.MouseWheel += (s, e) =>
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
		Panel.SetZIndex(root, 900);
		EditMode.Register(root, EditName);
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
			scroller.MaxHeight = Math.Max(200.0, Core.OverlayWindow.Height * 0.82 / scale);
		}
		int myTier = inGame ? (game.Player.Hero?.GetTag(HearthDb.Enums.GameTag.PLAYER_TECH_LEVEL) ?? 0) : 0;
		if (myTier != shownMyTier)
		{
			shownMyTier = myTier;
			PaintButtons();
		}
		if (selectedTier > 0)
		{
			string key = selectedTier + "|" + typeFilter + "|" + keywordFilter + "|" + filtersOpen + "|" + string.Join(",", LobbyTribes.Seen.OrderBy(t => t)) + "|" + game.IsBattlegroundsDuosMatch;
			if (key != shownKey)
			{
				shownKey = key;
				BuildList(selectedTier, game.IsBattlegroundsDuosMatch);
			}
		}
		if (!mouseDown)
		{
			Place();
		}
	}

	private void Place()
	{
		var window = Core.OverlayWindow;
		double width = window.Width;
		double height = window.Height;
		root.UpdateLayout();
		double scale = ((ScaleTransform)root.LayoutTransform).ScaleX;
		double barWidth = bar.ActualWidth * scale;
		// The tier buttons never move: whatever opens below (list, filters, card picture), the panel is placed
		// so that the buttons stay exactly where they were put. (Re-centring it made the buttons jump away
		// from under the mouse, so the next click hit the wrong tier.)
		double barLeft = Settings.Instance.minionTiersX < 0.0 ? (width - barWidth) / 2.0 : Settings.Instance.minionTiersX * width;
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
		var image = new Image
		{
			Source = RolcsysBGHelper.App.Art.Get($"tier-{tier}.png"),
			Width = 30.0,
			Height = 30.0
		};
		var button = new Border
		{
			Child = image,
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
			selectedTier = (selectedTier == tier) ? 0 : tier;
			shownKey = null;
			listHost.Visibility = (selectedTier > 0) ? Visibility.Visible : Visibility.Collapsed;
			PaintButtons();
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
			b.Background = (tier == selectedTier) ? new SolidColorBrush(Color.FromArgb(90, 242, 179, 61)) : Brushes.Transparent;
			// Your current tavern tier is underlined.
			b.BorderBrush = (tier == shownMyTier) ? Theme.Gold : Brushes.Transparent;
			b.Opacity = (shownMyTier > 0 && tier > shownMyTier + 1 && tier != selectedTier) ? 0.65 : 1.0;
		}
	}

	/// <summary>Whether a card can show up in a lobby with these tribes.</summary>
	private static bool InLobby(Card card, HashSet<string> tribes, bool complete)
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

	private void BuildList(int tier, bool duos)
	{
		var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
		bool complete = LobbyTribes.Complete;
		var pool = CardDb.All.Where(c => c.TechLevel == tier && (c.IsBaconPoolMinion || c.IsBaconPoolSpell) && (duos || !c.IsDuosExclusive) && InLobby(c, tribes, complete)).ToList();
		// Sections in HDT's order: each lobby tribe, then minions of every tribe, neutral minions, spells.
		var sections = new List<(string Key, string Title, List<Card> Cards)>();
		foreach (string tribe in tribes.OrderBy(TribeLabel))
		{
			sections.Add((tribe, Plural(TribeLabel(tribe)), pool.Where(c => c.IsBaconPoolMinion && (c.Races.Contains(tribe) || (c.Races.Length == 0 && c.AssociatedRaces.Contains(tribe)))).OrderBy(c => c.Name).ToList()));
		}
		sections.Add(("ALL", "All tribes", pool.Where(c => c.IsBaconPoolMinion && c.Races.Contains("ALL")).OrderBy(c => c.Name).ToList()));
		sections.Add(("NEUTRAL", "Neutral", pool.Where(c => c.IsBaconPoolMinion && c.Races.Length == 0 && c.AssociatedRaces.Length == 0).OrderBy(c => c.Name).ToList()));
		sections.Add(("SPELL", "Spells", pool.Where(c => c.IsBaconPoolSpell).OrderBy(c => c.Cost).ThenBy(c => c.Name).ToList()));
		sections.RemoveAll(x => x.Cards.Count == 0);
		if (typeFilter != null && !sections.Any(x => x.Key == typeFilter))
		{
			typeFilter = null;
		}
		var keywords = pool.SelectMany(Keywords).Distinct().OrderBy(k => k).ToList();
		if (keywordFilter != null && !keywords.Contains(keywordFilter))
		{
			keywordFilter = null;
		}

		var list = new StackPanel { Width = 250.0 };
		if (!complete)
		{
			list.Children.Add(new TextBlock
			{
				Text = tribes.Count == 0 ? "Lobby tribes not found yet: neutral minions and spells only." : $"Showing the {tribes.Count} tribe(s) found so far.",
				Foreground = Theme.Muted,
				FontSize = 11.0,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(6.0, 0.0, 6.0, 4.0)
			});
		}
		int shown = 0;
		foreach (var (key, title, cards) in sections)
		{
			if (typeFilter != null && key != typeFilter)
			{
				continue;
			}
			var rows = cards.Where(c => keywordFilter == null || Keywords(c).Contains(keywordFilter)).ToList();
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
			list.Children.Add(new TextBlock { Text = "Nothing matches the filters.", Foreground = Theme.Muted, Margin = new Thickness(8.0) });
		}
		scroller = new ScrollViewer
		{
			Content = list,
			VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			MaxHeight = Math.Max(200.0, Core.OverlayWindow.Height * 0.82)
		};
		SmoothScroll(scroller);
		var listStack = new StackPanel();
		listStack.Children.Add(ListHeader(tier, shown, sections.Count > 0));
		listStack.Children.Add(scroller);
		var listFrame = new Border
		{
			Child = listStack,
			Background = Theme.Body,
			BorderBrush = Theme.Outline,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(1.0),
			VerticalAlignment = VerticalAlignment.Top,
			Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 2, Direction = 270, Opacity = 0.75 }
		};
		var row = new StackPanel { Orientation = Orientation.Horizontal };
		if (filtersOpen)
		{
			row.Children.Add(Filters(sections.Select(x => x.Key).ToList(), keywords));
		}
		row.Children.Add(listFrame);
		// The card picture box is reused: take it out of the previous list first. (Not doing this made every
		// rebuild after the first fail, so clicking another tier kept showing the first tier's minions.)
		(previewBox.Parent as Panel)?.Children.Remove(previewBox);
		row.Children.Add(previewBox);
		previewBox.Visibility = Visibility.Hidden;
		listHost.Child = row;
		Log.Debug($"minion tiers: tier {tier}, {pool.Count} cards, tribes {string.Join(",", tribes)}, filter {typeFilter ?? "-"}/{keywordFilter ?? "-"}");
	}

	/// <summary>Filters (card types, keywords) stay closed until asked for.</summary>
	private bool filtersOpen;

	private FrameworkElement ListHeader(int tier, int count, bool any)
	{
		var grid = new Grid { Background = new SolidColorBrush(Color.FromRgb(22, 24, 27)), Height = 30.0 };
		var title = Theme.CenteredText($"Tier {tier}", Theme.TitleFont, 15.0, Brushes.White, outline: true);
		((FrameworkElement)title).HorizontalAlignment = HorizontalAlignment.Left;
		((FrameworkElement)title).Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		grid.Children.Add(title);
		int active = (typeFilter != null ? 1 : 0) + (keywordFilter != null ? 1 : 0);
		var tint = active > 0 || filtersOpen ? Theme.Gold : Theme.Muted;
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

	private static string Plural(string label) => label.EndsWith("s", StringComparison.Ordinal) ? label : label + "s";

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
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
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
		Brush fill = type == "ALL" ? Theme.Frozen(Color.FromRgb(120, 80, 150))
			: type == "NEUTRAL" ? Theme.Frozen(Color.FromRgb(110, 100, 90))
			: type == "SPELL" ? Theme.Frozen(Color.FromRgb(200, 150, 40))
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

	private FrameworkElement KeywordButton(string keyword)
	{
		bool on = keywordFilter == keyword;
		var b = new Border
		{
			Background = on ? new SolidColorBrush(Color.FromArgb(110, 242, 179, 61)) : new SolidColorBrush(Color.FromRgb(38, 42, 46)),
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

	private static readonly Brush RowBack = Theme.Frozen(Color.FromRgb(24, 26, 29));

	private static readonly Brush ArtMask = MakeArtMask();

	private static readonly Brush NameShade = MakeNameShade();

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

	private static ImageSource Tile(string cardId)
	{
		if (tiles.TryGetValue(cardId, out var img))
		{
			return img;
		}
		try
		{
			var bmp = new System.Windows.Media.Imaging.BitmapImage();
			bmp.BeginInit();
			// The card's own art (the deck "tiles" have a grey band baked into their left edge).
			bmp.UriSource = new Uri("https://art.hearthstonejson.com/v1/256x/" + cardId + ".jpg");
			bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
			bmp.EndInit();
			img = bmp;
		}
		catch
		{
			img = null;
		}
		tiles[cardId] = img;
		return img;
	}

	private FrameworkElement Row(Card card)
	{
		const double height = 38.0;
		var grid = new Grid { Height = height, ClipToBounds = true, Background = RowBack, Cursor = Cursors.Hand };
		var art = Tile(card.Id);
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
		};
		return frame;
	}

	/// <summary>The card itself next to the list (Battlegrounds render from HearthstoneJSON), with its text under it.</summary>
	private void ShowCard(Card card, FrameworkElement row)
	{
		string text = Markup.Replace(card.Text ?? "", "").Replace("\n", " ").Replace("  ", " ").Trim();
		details.Text = card.Name + (card.IsBaconPoolMinion ? $"  {card.Attack}/{card.Health}" : "") + (text.Length > 0 ? "\n" + text : "");
		try
		{
			var bmp = new System.Windows.Media.Imaging.BitmapImage();
			bmp.BeginInit();
			bmp.UriSource = new Uri("https://art.hearthstonejson.com/v1/bgs/latest/enUS/256x/" + card.Id + ".png");
			bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
			bmp.EndInit();
			preview.Source = bmp;
			preview.Visibility = Visibility.Visible;
			bmp.DownloadFailed += delegate { preview.Visibility = Visibility.Collapsed; };
		}
		catch
		{
			preview.Visibility = Visibility.Collapsed;
		}
		previewBox.Background = Theme.Body;
		// Line the card up with the hovered row.
		try
		{
			double y = row.TranslatePoint(new Point(0.0, 0.0), listHost).Y;
			previewBox.Margin = new Thickness(6.0, Math.Max(0.0, y - 60.0), 0.0, 0.0);
		}
		catch
		{
		}
		previewBox.Visibility = Visibility.Visible;
	}

	private static string TribeLabel(string tribe)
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
			double width = Core.OverlayWindow.Width;
			double height = Core.OverlayWindow.Height;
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
