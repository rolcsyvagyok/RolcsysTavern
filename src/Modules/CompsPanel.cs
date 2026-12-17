using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

public class CompsPanel
{
	private static readonly Brush Gold = Theme.Gold;

	private static readonly Brush TextBrush = Frozen(Color.FromRgb(237, 239, 244));

	private static readonly Brush Muted = Frozen(Color.FromRgb(154, 163, 167));

	private static readonly Brush RowBg = Frozen(Color.FromArgb(102, 0, 0, 0));

	private static readonly Brush MatchBg = Theme.GoldSoft;

	private static readonly Brush PipOff = Frozen(Color.FromArgb(112, byte.MaxValue, byte.MaxValue, byte.MaxValue));

	private readonly Border root;

	private readonly StackPanel list;

	private readonly TextBlock subtitle;

	private readonly TextBlock fold;

	private readonly FrameworkElement header;

	private readonly ScaleTransform scale = new ScaleTransform(1.0, 1.0);

	private string shownKey;

	private bool mouseDown;

	private bool dragging;

	private bool downOnHeader;

	private string downComp;

	private string expanded;

	private ScrollViewer listScroll;

	/// <summary>Whether the A comps of this lobby are listed under the S ones (the "A comps" line at the bottom).</summary>
	private bool showA;

	private int moreA;

	private const string MoreTag = "__A__";

	private Action redraw;

	private Point downMouse;

	private Point downPos;

	private bool shownKeyIsEdit;

	private HashSet<int> lobbyRaces;

	private static readonly Brush LossText = Frozen(Color.FromRgb(236, 105, 105));

	private static readonly Dictionary<string, Brush> artCache = new Dictionary<string, Brush>();

	/// <summary>What the clickable bits of the last drawing do (their Tag is "act:" + key).</summary>
	private readonly Dictionary<string, Action> actions = new Dictionary<string, Action>();

	/// <summary>The comp whose "add minions" picker is open and the tier shown in it.</summary>
	private string pickerFor;

	private int pickTier = 1;

	/// <summary>What is typed in the picker's search box ("": browse by tier instead).</summary>
	private string pickQuery = "";

	/// <summary>The picker's search box: kept across redraws so it keeps its text, caret and the keyboard.</summary>
	private TextBox searchBox;

	private Grid searchField;


	// The last data drawn, to redraw at once after a click (the module only updates once a second).
	private bool lastInGame;

	private List<CompGuideInfo> lastGuides;

	private string lastScope;

	private List<LobbyComp> lastStats;

	private List<BoardMinion> lastBoard = new List<BoardMinion>();

	/// <summary>
	/// Minions we have (board and hand), by dbf id: a comp's minion gets its tick when it is here. A bought minion
	/// lands in the hand first; before, only the board counted, and the panel only redrew when the number of
	/// core minions on the board changed, so a gained add-on or "my minion" stayed unticked.
	/// </summary>
	private HashSet<int> owned = new HashSet<int>();

	public CompsPanel()
	{
		subtitle = new TextBlock
		{
			FontFamily = Theme.Ui,
			FontSize = 10.5,
			Foreground = Muted,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		fold = new TextBlock
		{
			FontSize = 11.0,
			Foreground = Gold,
			VerticalAlignment = VerticalAlignment.Center
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel.Children.Add(subtitle);
		stackPanel.Children.Add(fold);
		Grid grid = Hiding.HeaderButton("Top compositions", Hide);
		grid.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		stackPanel.Children.Add(grid);
		list = new StackPanel
		{
			Margin = new Thickness(6.0, 6.0, 6.0, 6.0)
		};
		// A long list (A comps opened) scrolls instead of running off the screen.
		listScroll = new ScrollViewer
		{
			// Not focusable: a ScrollViewer that takes focus marks the mouse-down handled, and the panel's clicks
			// (OnDown) then never ran. That started once the overlay could be the active window (search box, 2.6.27).
			Focusable = false,
			Content = list,
			VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			PanningMode = PanningMode.VerticalOnly
		};
		FrameworkElement child = Theme.Frame("Comps", listScroll, out header, stackPanel, 260.0);
		header.ToolTip = "Click to fold. Drag to move, scroll to resize.";
		root = new Border
		{
			Background = Brushes.Transparent,
			Child = child,
			LayoutTransform = scale,
			Visibility = Visibility.Collapsed
		};
		root.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Game, 2);
		Root = root;
		// The small side panels (Scam, Counters) step aside while the comps are over them.
		OverlayLayout.SetBlocker(root, () => OverlayLayout.BoundsOf(root), el => el == ScamModule.Root || el == CountersModule.Root);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		SetScale(Settings.Instance.compsScale);
		EditMode.Register(root, "Top compositions");
	}

	/// <summary>The comps panel on the overlay (other panels keep clear of it).</summary>
	internal static FrameworkElement Root;

	public void Clean()
	{
		EditMode.Unregister(root);
		Core.OverlayCanvas.Children.Remove(root);
	}

	public void Hide()
	{
		root.Visibility = Visibility.Collapsed;
		// Typing in the search box while the panel goes away: give the keyboard back to the game.
		if (Core.OverlayWindow?.Typing == true)
		{
			Core.OverlayWindow.EndTyping();
		}
	}

	public void Update(bool inGame, List<CompGuideInfo> guides, string scope, List<LobbyComp> lobbyStats, List<BoardMinion> board)
	{
		lastInGame = inGame;
		lastGuides = guides;
		lastScope = scope;
		lastStats = lobbyStats;
		lastBoard = board ?? new List<BoardMinion>();
		board = lastBoard;
		owned = new HashSet<int>(board.Select(m => m.Dbf).Concat(inGame ? Tier7Data.ReadHandMinionDbfs() : Enumerable.Empty<int>()));
		// Size changed in the app window: apply it now.
		if (Math.Abs(scale.ScaleX - Settings.Instance.compsScale) > 0.001)
		{
			SetScale(Settings.Instance.compsScale);
		}
		if (Settings.Instance.showCompsPanel && EditMode.Preview("Top compositions") && (!inGame || guides == null || guides.Count == 0))
		{
			if (shownKey != "edit")
			{
				shownKey = "edit";
				shownKeyIsEdit = true;
				subtitle.Text = "preview";
				fold.Text = (Settings.Instance.compsCollapsed ? "▸" : "▾");
				this.list.Children.Clear();
				this.list.Visibility = (Settings.Instance.compsCollapsed ? Visibility.Collapsed : Visibility.Visible);
				this.list.Children.Add(new TextBlock
				{
					Text = "The lobby's comps show here during a game.",
					FontFamily = Theme.Ui,
					FontSize = 11.5,
					Foreground = Muted,
					TextWrapping = TextWrapping.Wrap,
					Margin = new Thickness(6.0, 10.0, 6.0, 10.0)
				});
			}
			Position();
			root.Visibility = Visibility.Visible;
			return;
		}
		if (!Settings.Instance.showCompsPanel || !inGame || guides == null || guides.Count == 0)
		{
			Hide();
			shownKey = null;
			return;
		}
		HashSet<int> lobby = Tier7Data.LobbyRaces();
		List<CompGuideInfo> list = guides.Where((CompGuideInfo g) => lobby == null || g.PrimaryTribe <= 0 || lobby.Contains(g.PrimaryTribe)).ToList();
		if (list.Count == 0)
		{
			list = guides;
		}
		Dictionary<string, LobbyComp> stats = (from c in lobbyStats ?? new List<LobbyComp>()
			group c by c.Name).ToDictionary((IGrouping<string, LobbyComp> g) => g.Key, (IGrouping<string, LobbyComp> g) => g.First());
		// S and A comps by default (best fit to the board first, then S before A); B and lower open below.
		// If the board fits none of them but fits a lower comp, those come in too.
		var fit = guides.Distinct().ToDictionary(c => c, c => ManualComps.Fit(c, board));
		var main = list.Where(c => c.Tier == 1 || c.Tier == 2).ToList();
		List<CompGuideInfo> pick;
		if (main.Count == 0)
		{
			pick = list.ToList();
		}
		else if (board.Count > 0 && !main.Any(c => fit[c] > 0))
		{
			pick = main.Concat(list.Where(c => !main.Contains(c) && fit[c] > 0)).ToList();
		}
		else
		{
			pick = main;
		}
		List<CompGuideInfo> ordered = pick.OrderByDescending(c => fit[c]).ThenBy(c => c.Tier < 1 ? 9 : c.Tier).ThenByDescending(c => Stat(c)?.FirstPlace ?? 0.0).ThenBy(c => c.Name).ToList();
		// The other comps of this lobby (B and lower) can be opened below.
		var others = list.Where(c => !ordered.Contains(c)).OrderBy(c => c.Tier < 1 ? 9 : c.Tier).ThenByDescending(c => fit[c]).ThenBy(c => c.Name).ToList();
		// The pinned comp (the one we go for) always comes first, whatever its tier or tribe.
		CompGuideInfo pinned = guides.FirstOrDefault(ManualComps.IsPinned);
		if (pinned != null)
		{
			ordered.Remove(pinned);
			others.Remove(pinned);
			ordered.Insert(0, pinned);
		}
		// At least 8 comps without opening anything: lower tiers fill up the list when S and A are fewer.
		const int MinRows = 8;
		if (!showA && ordered.Count < MinRows)
		{
			var fill = others.Take(MinRows - ordered.Count).ToList();
			ordered.AddRange(fill);
			others = others.Skip(fill.Count).ToList();
		}
		moreA = others.Count;
		if (showA)
		{
			ordered.AddRange(others);
		}
		CompGuideInfo best = ordered.FirstOrDefault(c => fit[c] > 0);
		int count = showA ? ordered.Count : Math.Max(MinRows, Settings.Instance.compsMaxRows);
		List<CompGuideInfo> shown = ordered.Take(count).ToList();
		if (best != null && !shown.Contains(best))
		{
			shown.Add(best);
		}
		string text = string.Join("|", shown.Select((CompGuideInfo c) => c.Name + ":" + Tier7Data.CoreOnBoard(c, board) + ":" + (Stat(c)?.FirstPlace ?? (-1.0)))) + "|" + best?.Name + "|" + Settings.Instance.compsCollapsed + "|" + ordered.Count + "|" + expanded + "|" + showA + "|" + moreA + "|" + pinned?.Name + "|" + ManualComps.Version + "|" + pickerFor + "|" + pickTier + "|" + pickQuery + "|" + RolcsysBGHelper.Game.LobbyTribes.Seen.Count + "|" + ScamModule.TrackKey + "|" + string.Join(",", owned.OrderBy(d => d));
		if (text != shownKey)
		{
			shownKey = text;
			shownKeyIsEdit = false;
			List<BoardMinion> boardCopy = board.ToList();
			redraw = delegate
			{
				Draw(shown, ordered.Count, best, boardCopy, Stat, scope);
			};
			redraw();
		}
		Position();
		root.Visibility = Visibility.Visible;
		LobbyComp Stat(CompGuideInfo c)
		{
			if (!stats.TryGetValue(c.Name, out var value))
			{
				return null;
			}
			return value;
		}
	}

	private void Draw(List<CompGuideInfo> shown, int total, CompGuideInfo best, List<BoardMinion> board, Func<CompGuideInfo, LobbyComp> stat, string scope)
	{
		lobbyRaces = Tier7Data.LobbyRaces();
		bool compsCollapsed = Settings.Instance.compsCollapsed;
		string tiers = string.Join(" ", shown.Select(c => c.Tier).Where(t => t >= 1 && t <= 4).Distinct().OrderBy(t => t).Select(t => "SABC"[t - 1].ToString()));
		subtitle.Text = (tiers.Length > 0 ? tiers + " · " : "") + "comps · " + total;
		fold.Text = (compsCollapsed ? "▸" : "▾");
		list.Children.Clear();
		actions.Clear();
		list.Visibility = Visibility.Visible;
		if (compsCollapsed)
		{
			// Folded: only the pinned comp and the one the board heads for.
			var top = shown.Where(c => ManualComps.IsPinned(c) || c == best).Distinct().ToList();
			if (top.Count == 0)
			{
				list.Visibility = Visibility.Collapsed;
			}
			foreach (CompGuideInfo item in top)
			{
				list.Children.Add(Row(item, item == best, board, stat(item)));
				if (item.Name == expanded)
				{
					list.Children.Add(Details(item, board));
				}
			}
			return;
		}
		foreach (CompGuideInfo item in shown)
		{
			list.Children.Add(Row(item, item == best, board, stat(item)));
			if (item.Name == expanded)
			{
				list.Children.Add(Details(item, board));
			}
		}
		if (moreA > 0)
		{
			var more = new Border
			{
				Tag = "comp:" + MoreTag,
				Background = Brushes.Transparent,
				Cursor = Cursors.Hand,
				Padding = new Thickness(4.0, 5.0, 4.0, 3.0),
				Child = new TextBlock
				{
					Text = showA ? "▴ Hide the other comps" : $"▾ {moreA} more comps for this lobby",
					FontSize = 11.0,
					Foreground = Gold
				}
			};
			list.Children.Add(more);
		}
		if (!string.IsNullOrEmpty(ManualComps.Source))
		{
			list.Children.Add(new TextBlock
			{
				Text = "Comps: " + ManualComps.Source,
				FontSize = 10.0,
				Foreground = Muted,
				Margin = new Thickness(4.0, 4.0, 0.0, 0.0)
			});
		}
		if (stat != null && shown.Any((CompGuideInfo c) => stat(c) != null))
		{
			list.Children.Add(new TextBlock
			{
				Text = "% = share of first places in lobbies like this",
				FontSize = 10.0,
				Foreground = Muted,
				Margin = new Thickness(2.0, 4.0, 0.0, 0.0)
			});
		}
	}

	private FrameworkElement Row(CompGuideInfo comp, bool match, List<BoardMinion> board, LobbyComp stat)
	{
		Grid grid = new Grid
		{
			Height = 34.0
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(30.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(54.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		bool pinned = ManualComps.IsPinned(comp);
		Grid grid2 = Theme.HexBadge(comp.Letter ?? ((comp.Tier >= 1 && comp.Tier <= 5) ? "SABCD"[comp.Tier - 1].ToString() : "–"), Theme.TierFill(comp.Tier), 25.0, match ? Gold : null, match, 13.5);
		grid2.VerticalAlignment = VerticalAlignment.Center;
		grid2.HorizontalAlignment = HorizontalAlignment.Left;
		Grid.SetColumn(grid2, 0);
		grid.Children.Add(grid2);
		Border border = new Border
		{
			Height = 26.0,
			CornerRadius = new CornerRadius(3.0),
			Background = ArtBrush(comp.RepId),
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(2.0, 0.0, 4.0, 0.0)
		};
		border.OpacityMask = new LinearGradientBrush(Colors.Black, Color.FromArgb(48, 0, 0, 0), 0.0);
		Grid.SetColumn(border, 1);
		grid.Children.Add(border);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = ManualComps.DisplayName(comp),
			FontFamily = new FontFamily("Segoe UI"),
			FontWeight = (match ? FontWeights.Bold : FontWeights.SemiBold),
			FontSize = 12.5,
			Foreground = (match ? Gold : TextBrush),
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		int num = Tier7Data.CoreOnBoard(comp, board);
		int num2 = 0;
		try
		{
			num2 = comp.CoreCards?.Count((GuideCard c) => c != null && !c.InLobby(lobbyRaces) && !owned.Contains(c.Dbf)) ?? 0;
		}
		catch
		{
			num2 = 0;
		}
		if (comp.Core.Count > 0 && (num > 0 || match || num2 > 0))
		{
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
			};
			for (int num3 = 0; num3 < comp.Core.Count && num3 < 8; num3++)
			{
				FrameworkElement frameworkElement = ((num3 >= comp.Core.Count - num2) ? MissingPip(7.0) : Theme.HexPip(num3 < num, 7.0));
				frameworkElement.Margin = new Thickness(0.0, 0.0, 2.0, 0.0);
				stackPanel2.Children.Add(frameworkElement);
			}
			if (num2 > 0)
			{
				stackPanel2.Children.Add(new TextBlock
				{
					Text = $"{num2} core not in this game",
					FontFamily = Theme.Ui,
					FontSize = 9.5,
					Foreground = LossText,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(3.0, -1.0, 0.0, 0.0)
				});
			}
			stackPanel.Children.Add(stackPanel2);
		}
		if ((comp.CoreCards?.Count ?? 0) > 0 && num2 * 2 >= comp.CoreCards.Count)
		{
			grid.Opacity = 0.55;
		}
		Grid.SetColumn(stackPanel, 2);
		grid.Children.Add(stackPanel);
		if (stat != null)
		{
			TextBlock element = new TextBlock
			{
				Text = stat.FirstPlace.ToString("0.#") + "%",
				FontFamily = Theme.Ui,
				FontWeight = FontWeights.SemiBold,
				FontSize = 12.5,
				Foreground = Gold,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(4.0, 0.0, 2.0, 0.0)
			};
			Grid.SetColumn(element, 3);
			grid.Children.Add(element);
		}
		// Pin: the comp we go for (first in the list, its minions tagged in Bob's shop).
		FrameworkElement pin = PinButton(comp, pinned);
		Grid.SetColumn(pin, 4);
		grid.Children.Add(pin);
		Border border2 = new Border
		{
			Child = grid,
			Background = (match ? MatchBg : (pinned ? PinnedBg : RowBg)),
			BorderBrush = ((match || pinned) ? Gold : Brushes.Transparent),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(2.0),
			Padding = new Thickness(4.0, 0.0, 4.0, 0.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 3.0),
			ToolTip = Tooltip(comp, num, stat, match, pinned),
			Tag = "comp:" + comp.Name,
			Cursor = Cursors.Hand
		};
		if (match)
		{
			border2.Effect = new DropShadowEffect
			{
				Color = Theme.GoldColor,
				BlurRadius = 10.0,
				ShadowDepth = 0.0,
				Opacity = 0.7
			};
		}
		return border2;
	}

	private FrameworkElement Details(CompGuideInfo comp, List<BoardMinion> board)
	{
		StackPanel box = new StackPanel
		{
			Margin = new Thickness(4.0, -1.0, 0.0, 6.0)
		};
		// Minions the player added by hand (the "+ Add minions" picker): their own list, tagged in the shop too.
		// While Track (scam) is on, the lobby's scam minions join "My minions" for this game: shown, not saved (no ✕;
		// they go when Track goes off).
		var scam = new HashSet<int>();
		var mine = comp.MineCards.ToList();
		if (ScamModule.AnyTracked)
		{
			foreach (var c in ScamModule.TrackedInLobby())
			{
				if (!comp.Core.Contains(c.DbfId) && !comp.Addon.Contains(c.DbfId) && !comp.Mine.Contains(c.DbfId) && scam.Add(c.DbfId))
				{
					mine.Add(new GuideCard { Dbf = c.DbfId, Id = c.Id, Name = c.Name, Tier = c.TechLevel, Attack = c.Attack, Health = c.Health });
				}
			}
		}
		Section("CORE", comp.CoreCards, false);
		Section("ADD-ONS", comp.AddonCards, true);
		Section("MY MINIONS", mine, true);
		if (!string.IsNullOrEmpty(comp.HowToPlay))
		{
			box.Children.Add(new TextBlock
			{
				Text = "HOW TO PLAY",
				FontFamily = new FontFamily("Segoe UI"),
				FontWeight = FontWeights.Bold,
				FontSize = 10.5,
				Foreground = Muted,
				Margin = new Thickness(2.0, 3.0, 0.0, 2.0)
			});
			box.Children.Add(new TextBlock
			{
				Text = comp.HowToPlay,
				FontSize = 10.5,
				Foreground = Theme.Text,
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = 220.0,
				Margin = new Thickness(2.0, 0.0, 0.0, 2.0)
			});
		}
		if (comp.CoreCards.Count == 0 && comp.AddonCards.Count == 0 && mine.Count == 0)
		{
			box.Children.Add(new TextBlock
			{
				Text = "No minions yet: add them with \"+ Add minions\".",
				FontSize = 11.0,
				Foreground = Theme.Text,
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = 220.0,
				Margin = new Thickness(2.0, 3.0, 0.0, 4.0)
			});
		}
		// Pin it, and add minions from this lobby's pool. (The old "Replace with my board" overwrote the comp's key
		// minions in one click, edits included, and "Edit list" opened Notepad over the game: both taken out.)
		bool isPinned = ManualComps.IsPinned(comp);
		bool picking = pickerFor == comp.Name;
		var more = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2.0, 4.0, 0.0, 0.0) };
		more.Children.Add(ActButton(isPinned ? "Unpin" : "Pin as my comp", "pin2:" + comp.Name, () => TogglePin(comp.Name), isPinned));
		more.Children.Add(ActButton(picking ? "Close the pool" : "+ Add minions", "pick:" + comp.Name, delegate
		{
			ClearSearch();
			if (picking)
			{
				pickerFor = null;
				return;
			}
			pickerFor = comp.Name;
			int tier = 0;
			try
			{
				tier = Core.Game.Player?.Hero?.GetTag(HearthDb.Enums.GameTag.PLAYER_TECH_LEVEL) ?? 0;
			}
			catch
			{
			}
			pickTier = tier >= 1 && tier <= 7 ? tier : 1;
		}, picking));
		box.Children.Add(more);
		if (picking)
		{
			box.Children.Add(Picker(comp));
		}
		if (comp.Difficulty > 0)
		{
			box.Children.Add(new TextBlock
			{
				Text = "Difficulty: " + ((comp.Difficulty == 1) ? "hard" : ((comp.Difficulty == 2) ? "medium" : "easy")),
				FontSize = 10.5,
				Foreground = Muted,
				Margin = new Thickness(2.0, 4.0, 0.0, 0.0)
			});
		}
		return new Border
		{
			Child = box,
			BorderBrush = Theme.GoldLine,
			BorderThickness = new Thickness(1.0, 0.0, 0.0, 0.0),
			Padding = new Thickness(4.0, 0.0, 0.0, 0.0),
			Margin = new Thickness(8.0, 0.0, 0.0, 3.0)
		};
		void Section(string title, List<GuideCard> cards, bool addon)
		{
			if (cards.Count == 0)
			{
				return;
			}
			int num = cards.Count((GuideCard c) => owned.Contains(c.Dbf));
			box.Children.Add(new TextBlock
			{
				Text = $"{title}  {num}/{cards.Count}",
				FontFamily = new FontFamily("Segoe UI"),
				FontWeight = FontWeights.Bold,
				FontSize = 10.5,
				Foreground = Muted,
				Margin = new Thickness(2.0, 3.0, 0.0, 2.0)
			});
			foreach (GuideCard card in from c in cards
				orderby c.Tier, c.Name
				select c)
			{
				// ✕ takes it out of the comp for this game (comps.txt is not changed). A tracked scam minion has a "Scam" note instead.
				var remove = scam.Contains(card.Dbf)
					? new TextBlock { Text = "Scam", FontSize = 9.5, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4.0, 0.0, 4.0, 0.0), ToolTip = "In \"My minions\" while Track scam is on (not saved)" }
					: ActGlyph("✕", "del:" + comp.Name + ":" + card.Dbf, () => Edited(ManualComps.RemoveMinion(comp.Name, card.Name)),
					"Take " + card.Name + " out of this comp (this game only)");
				box.Children.Add(CardRow(card, owned.Contains(card.Dbf), card.InLobby(lobbyRaces), remove));
			}
		}
	}

	private static readonly Brush PinnedBg = Frozen(Color.FromArgb(70, 242, 179, 61));

	private void TogglePin(string compName)
	{
		if (ManualComps.IsPinned(new CompGuideInfo { Name = compName }))
		{
			ManualComps.Pin(null);
			return;
		}
		ManualComps.Pin(compName);
		expanded = compName;
	}

	/// <summary>
	/// Adds a minion from the pool. Shop tags follow the pinned comp only, so editing a comp while none is pinned
	/// pins it (adding minions to a comp means going for it; before, the new minion then went untagged in the shop).
	/// </summary>
	private void AddFromPool(string compName, string cardName)
	{
		bool added = ManualComps.AddMinion(compName, cardName);
		Edited(added);
		if (added && ManualComps.PinnedName == null && Core.Game != null && Core.Game.IsBattlegroundsMatch && !Core.Game.IsInMenu)
		{
			ManualComps.Pin(compName);
		}
	}

	/// <summary>An edit from the panel (this game only): read the list again so the panel shows it straight away.</summary>
	private void Edited(bool changed)
	{
		if (!changed)
		{
			return;
		}
		try
		{
			var fresh = Tier7Data.ReadGuides(out string scope);
			if (fresh != null)
			{
				lastGuides = fresh;
				lastScope = scope;
			}
		}
		catch (Exception ex)
		{
			Log.Tier7.Debug("comps: reading the list again failed: " + ex.Message);
		}
	}

	private FrameworkElement PinButton(CompGuideInfo comp, bool pinned)
	{
		var glyph = new TextBlock
		{
			Text = pinned ? "" : "",
			FontFamily = Theme.GlyphFont,
			FontSize = 13.0,
			Foreground = pinned ? Gold : TextBrush,
			Opacity = pinned ? 1.0 : 0.35,
			VerticalAlignment = VerticalAlignment.Center
		};
		var border = new Border
		{
			Child = glyph,
			Background = Brushes.Transparent,
			Padding = new Thickness(5.0, 4.0, 1.0, 4.0),
			VerticalAlignment = VerticalAlignment.Center,
			Cursor = Cursors.Hand,
			ToolTip = pinned ? "Unpin" : "Pin: the comp you are going for. It goes to the top and its minions are tagged in Bob's shop."
		};
		if (!pinned)
		{
			border.MouseEnter += delegate { glyph.Opacity = 1.0; glyph.Foreground = Gold; };
			border.MouseLeave += delegate { glyph.Opacity = 0.35; glyph.Foreground = TextBrush; };
		}
		Act(border, "pin:" + comp.Name, () => TogglePin(comp.Name));
		return border;
	}

	/// <summary>Marks an element as clickable: the panel runs the action on mouse-down (see OnDown).</summary>
	private void Act(FrameworkElement element, string key, Action action)
	{
		actions[key] = action;
		element.Tag = "act:" + key;
	}

	private FrameworkElement ActButton(string text, string key, Action action, bool on = false)
	{
		var border = new Border
		{
			Child = new TextBlock { Text = text, FontSize = 11.0, Foreground = on ? Theme.OnAccent : Theme.Text },
			Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
			CornerRadius = new CornerRadius(4.0),
			Background = on ? Theme.Gold : Theme.AccentMid,
			BorderBrush = Theme.AccentStrong,
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
			Cursor = Cursors.Hand
		};
		Act(border, key, action);
		return border;
	}

	private FrameworkElement ActGlyph(string glyph, string key, Action action, string tip)
	{
		var text = new TextBlock
		{
			Text = glyph,
			FontSize = 11.0,
			Foreground = Muted,
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		var border = new Border
		{
			Child = text,
			Background = Brushes.Transparent,
			Width = 18.0,
			VerticalAlignment = VerticalAlignment.Stretch,
			Cursor = Cursors.Hand,
			ToolTip = tip
		};
		border.MouseEnter += delegate { text.Foreground = LossText; };
		border.MouseLeave += delegate { text.Foreground = Muted; };
		Act(border, key, action);
		return border;
	}

	/// <summary>The top search result (Enter adds it), or null.</summary>
	private string firstMatch;

	/// <summary>
	/// The picker's search box. Typing searches this game's pool across all tiers; Enter adds the top match,
	/// Esc clears the text (a second Esc gives the keyboard back to the game). Clicking it lets the overlay take
	/// the keyboard (it normally never does, so keys reach the game); clicking back in the game gives it back.
	/// </summary>
	private FrameworkElement SearchField()
	{
		if (searchField == null)
		{
			searchBox = new TextBox
			{
				FontFamily = Theme.Ui,
				FontSize = 12.0,
				Padding = new Thickness(18.0, 2.0, 4.0, 3.0),
				BorderThickness = new Thickness(1.0),
				VerticalContentAlignment = VerticalAlignment.Center,
				ToolTip = "Type part of a name: Enter adds the top match, Esc clears"
			};
			// (Theme brushes are set in code, never in styles: see DEVELOPMENT.md.)
			searchBox.Background = Frozen(Color.FromArgb(150, 0, 0, 0));
			searchBox.Foreground = Theme.Text;
			searchBox.CaretBrush = Theme.Gold;
			searchBox.SelectionBrush = Theme.Gold;
			searchBox.BorderBrush = Theme.AccentStrong;
			var icon = new TextBlock
			{
				Text = "",
				FontFamily = Theme.GlyphFont,
				FontSize = 11.0,
				Foreground = Muted,
				IsHitTestVisible = false,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(5.0, 1.0, 0.0, 0.0)
			};
			var hint = new TextBlock
			{
				Text = "Search minions",
				FontFamily = Theme.Ui,
				FontSize = 11.5,
				FontStyle = FontStyles.Italic,
				Foreground = Muted,
				IsHitTestVisible = false,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(20.0, 0.0, 0.0, 1.0)
			};
			searchField = new Grid { Margin = new Thickness(2.0, 0.0, 4.0, 5.0) };
			searchField.Children.Add(searchBox);
			searchField.Children.Add(icon);
			searchField.Children.Add(hint);
			searchBox.PreviewMouseLeftButtonDown += delegate
			{
				Core.OverlayWindow?.BeginTyping(searchBox);
			};
			searchBox.TextChanged += delegate
			{
				hint.Visibility = searchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
				string q = searchBox.Text.Trim();
				if (q != pickQuery)
				{
					pickQuery = q;
					Refresh();
				}
			};
			searchBox.PreviewKeyDown += delegate(object s, KeyEventArgs e)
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
				else if (e.Key == Key.Enter)
				{
					e.Handled = true;
					if (firstMatch != null && pickerFor != null)
					{
						string add = firstMatch;
						searchBox.Text = "";
						AddFromPool(pickerFor, add);
						Refresh();
					}
				}
			};
		}
		// The panel redraws often: move the same box into this drawing, and keep the keyboard on it while typing.
		(searchField.Parent as Panel)?.Children.Remove(searchField);
		if (Core.OverlayWindow?.Typing == true)
		{
			searchBox.Dispatcher.BeginInvoke(new Action(delegate
			{
				if (Core.OverlayWindow?.Typing == true && searchBox.IsVisible && !searchBox.IsKeyboardFocused)
				{
					Keyboard.Focus(searchBox);
					searchBox.CaretIndex = searchBox.Text.Length;
				}
			}), System.Windows.Threading.DispatcherPriority.Input);
		}
		return searchField;
	}

	/// <summary>
	/// What the picker says when a search finds nothing to add. Minions already in the comp are left out of the
	/// pool, so a search for one of them used to say "no minion matches" as if the search were broken.
	/// </summary>
	private string NoMatchText(CompGuideInfo comp)
	{
		var already = comp.CoreCards.Concat(comp.AddonCards).Concat(comp.MineCards)
			.Where(c => Matches(c.Name, pickQuery)).Select(c => c.Name).Distinct().ToList();
		return already.Count > 0
			? "Already in this comp: " + string.Join(", ", already) + "."
			: "No minion in this game matches \"" + pickQuery + "\".";
	}

	/// <summary>Empties the search box and gives the keyboard back to the game.</summary>
	private void ClearSearch()
	{
		pickQuery = "";
		if (searchBox != null && searchBox.Text.Length > 0)
		{
			searchBox.Text = "";
		}
		Core.OverlayWindow?.EndTyping();
	}

	/// <summary>Whether a minion's name matches the search (case, spaces and apostrophes ignored).</summary>
	private static bool Matches(string name, string query)
	{
		if (string.IsNullOrEmpty(name))
		{
			return false;
		}
		if (name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return true;
		}
		string Plain(string t) => new string(t.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
		string q = Plain(query);
		return q.Length > 0 && Plain(name).Contains(q);
	}

	/// <summary>
	/// The lobby's minion pool by tier: click one to add it to the comp (as a key minion or an add-on).
	/// Minions already in the comp and tribes not in this game are left out.
	/// </summary>
	private FrameworkElement Picker(CompGuideInfo comp)
	{
		var box = new StackPanel { Margin = new Thickness(0.0, 6.0, 0.0, 2.0) };
		box.Children.Add(SearchField());
		bool searching = pickQuery.Length > 0;
		var tiers = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 0.0, 0.0, 4.0), Opacity = searching ? 0.45 : 1.0 };
		for (int t = 1; t <= 7; t++)
		{
			int tier = t;
			ImageSource icon = MinionView.Load($"tier-{tier}.png");
			FrameworkElement face;
			if (icon != null)
			{
				var image = new Image { Source = icon, Width = 26.0, Height = 26.0 };
				RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
				face = image;
			}
			else
			{
				face = new TextBlock { Text = tier.ToString(), FontWeight = FontWeights.Bold, FontSize = 13.0, Foreground = Gold, HorizontalAlignment = HorizontalAlignment.Center };
			}
			var cell = new Border
			{
				Child = face,
				Width = 30.0,
				Padding = new Thickness(1.0),
				Background = Brushes.Transparent,
				BorderBrush = tier == pickTier ? Gold : Brushes.Transparent,
				BorderThickness = new Thickness(0.0, 0.0, 0.0, 2.0),
				Opacity = tier == pickTier ? 1.0 : 0.55,
				Cursor = Cursors.Hand,
				ToolTip = "Tavern tier " + tier
			};
			Act(cell, "tier:" + tier, delegate
			{
				// Picking a tier goes back to browsing.
				pickTier = tier;
				ClearSearch();
			});
			tiers.Children.Add(cell);
		}
		box.Children.Add(tiers);
		var tribes = new HashSet<string>(RolcsysBGHelper.Game.LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
		bool complete = RolcsysBGHelper.Game.LobbyTribes.Complete;
		bool duos = Core.Game.IsBattlegroundsDuosMatch;
		var have = new HashSet<int>(comp.Core.Concat(comp.Addon).Concat(comp.Mine));
		var pool = RolcsysBGHelper.Game.CardDb.All
			.Where(c => c.IsBaconPoolMinion && (searching ? Matches(c.Name, pickQuery) : c.TechLevel == pickTier) && (duos || !c.IsDuosExclusive) && !have.Contains(c.DbfId)
				&& (tribes.Count == 0 || MinionTiersModule.InLobby(c, tribes, complete)))
			.GroupBy(c => c.Name).Select(g => g.OrderBy(c => c.DbfId).First())
			// Searching: every tier, names starting with the text first.
			.OrderBy(c => searching && !c.Name.StartsWith(pickQuery, StringComparison.OrdinalIgnoreCase) ? 1 : 0)
			.ThenBy(c => searching ? c.TechLevel : 0)
			.ThenBy(c => c.Name)
			.Take(searching ? 20 : int.MaxValue).ToList();
		if (pool.Count == 0)
		{
			box.Children.Add(new TextBlock
			{
				Text = searching ? NoMatchText(comp) : "No other minions of this tier in this game.",
				FontSize = 11.0,
				Foreground = Muted,
				TextWrapping = TextWrapping.Wrap,
				MaxWidth = 220.0,
				Margin = new Thickness(2.0, 2.0, 0.0, 2.0)
			});
		}
		firstMatch = searching && pool.Count > 0 ? pool[0].Name : null;
		foreach (var c in pool)
		{
			var card = new GuideCard { Dbf = c.DbfId, Id = c.Id, Name = c.Name, Tier = c.TechLevel, Attack = c.Attack, Health = c.Health };
			var plus = new TextBlock { Text = "+", FontWeight = FontWeights.Bold, FontSize = 14.0, Foreground = Gold, Width = 18.0, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
			var row = new Border
			{
				Child = CardRow(card, false, true, plus),
				Background = Brushes.Transparent,
				Cursor = Cursors.Hand,
				ToolTip = "Add " + c.Name + " to my minions"
			};
			string name = c.Name;
			Act(row, "add:" + comp.Name + ":" + c.DbfId, () => AddFromPool(comp.Name, name));
			box.Children.Add(row);
		}
		return new Border
		{
			Child = box,
			Background = Frozen(Color.FromArgb(60, 0, 0, 0)),
			CornerRadius = new CornerRadius(3.0),
			Padding = new Thickness(4.0, 2.0, 4.0, 2.0),
			Margin = new Thickness(0.0, 2.0, 4.0, 0.0)
		};
	}

	private static Button SmallButton(string text, Action click)
	{
		var label = new TextBlock { Text = text, FontSize = 11.0, Foreground = Theme.Text };
		var border = new Border
		{
			Child = label,
			Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
			CornerRadius = new CornerRadius(4.0),
			Background = Theme.AccentMid,
			BorderBrush = Theme.AccentStrong,
			BorderThickness = new Thickness(1.0)
		};
		var template = new ControlTemplate(typeof(Button));
		var factory = new FrameworkElementFactory(typeof(ContentPresenter));
		template.VisualTree = factory;
		var button = new Button { Content = border, Template = template, Cursor = Cursors.Hand, Margin = new Thickness(0.0, 0.0, 6.0, 0.0) };
		button.Click += (s, e) =>
		{
			try
			{
				click();
			}
			catch (Exception ex)
			{
				Log.Tier7.Error("comps: '" + text + "' failed", ex);
			}
		};
		return button;
	}

	private static FrameworkElement MissingPip(double width)
	{
		double num = Theme.HexHeight(width);
		return new Grid
		{
			Width = width,
			Height = num,
			ToolTip = "Its tribe isn't in this game",
			Children = 
			{
				(UIElement)new Polygon
				{
					Points = Theme.Hex(width, num, 0.5),
					Stroke = LossText,
					StrokeThickness = 0.8,
					Fill = Frozen(Color.FromArgb(64, 236, 105, 105))
				},
				(UIElement)new Line
				{
					X1 = 1.0,
					Y1 = num - 1.0,
					X2 = width - 1.0,
					Y2 = 1.0,
					Stroke = LossText,
					StrokeThickness = 1.0
				}
			}
		};
	}

	private static FrameworkElement CardRow(GuideCard card, bool onBoard, bool available = true, FrameworkElement extra = null)
	{
		Grid grid = new Grid
		{
			Height = 27.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
		};
		if (!available && !onBoard)
		{
			grid.Opacity = 0.45;
			grid.ToolTip = card.Name + ": its tribe isn't in this game, so it can't show up";
		}
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(28.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(52.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(16.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		ImageSource imageSource = ((card.Tier >= 1 && card.Tier <= 7) ? MinionView.Load($"tier-{card.Tier}.png") : null);
		FrameworkElement element;
		if (imageSource != null)
		{
			Image obj = new Image
			{
				Source = imageSource,
				Width = 25.0,
				Height = 25.0,
				VerticalAlignment = VerticalAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Center,
				ToolTip = "Tavern tier " + card.Tier
			};
			RenderOptions.SetBitmapScalingMode(obj, BitmapScalingMode.HighQuality);
			element = obj;
		}
		else
		{
			element = new TextBlock
			{
				Text = ((card.Tier > 0) ? card.Tier.ToString() : ""),
				FontWeight = FontWeights.Bold,
				FontSize = 12.0,
				Foreground = Gold,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
		}
		Grid.SetColumn(element, 0);
		grid.Children.Add(element);
		Border border = new Border
		{
			Height = 22.0,
			CornerRadius = new CornerRadius(3.0),
			Background = ArtBrush(card.Id),
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(2.0, 0.0, 6.0, 0.0)
		};
		border.OpacityMask = new LinearGradientBrush(Colors.Black, Color.FromArgb(64, 0, 0, 0), 0.0);
		Grid.SetColumn(border, 1);
		grid.Children.Add(border);
		TextBlock textBlock = new TextBlock
		{
			Text = card.Name,
			FontFamily = new FontFamily("Segoe UI"),
			FontSize = 12.0,
			FontWeight = (onBoard ? FontWeights.Bold : FontWeights.Normal),
			Foreground = (onBoard ? Gold : TextBrush),
			VerticalAlignment = VerticalAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		if (!available && !onBoard)
		{
			textBlock.TextDecorations = TextDecorations.Strikethrough;
			textBlock.Foreground = LossText;
		}
		Grid.SetColumn(textBlock, 2);
		grid.Children.Add(textBlock);
		if (onBoard)
		{
			TextBlock element2 = new TextBlock
			{
				Text = "✓",
				FontWeight = FontWeights.Bold,
				FontSize = 13.0,
				Foreground = Gold,
				VerticalAlignment = VerticalAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Center,
				ToolTip = "On your board"
			};
			Grid.SetColumn(element2, 3);
			grid.Children.Add(element2);
		}
		if (extra != null)
		{
			Grid.SetColumn(extra, 4);
			grid.Children.Add(extra);
		}
		// The whole card on hover (and its golden version after a moment).
		grid.Background = Brushes.Transparent;
		CardPreview.Attach(grid, card.Id);
		return grid;
	}

	private static string Tooltip(CompGuideInfo comp, int have, LobbyComp stat, bool match, bool pinned)
	{
		List<string> list = new List<string> { ManualComps.DisplayName(comp) };
		if (pinned)
		{
			list.Add("Pinned: the comp you are going for (its minions are tagged in Bob's shop)");
		}
		if (match)
		{
			list.Add("Your board is heading for this comp");
		}
		if (comp.Core.Count > 0)
		{
			list.Add($"Core cards on board: {have} of {comp.Core.Count}");
		}
		if (stat != null)
		{
			list.Add($"First place in {stat.FirstPlace:0.#}% of similar lobbies, avg place {stat.AvgPlace:0.00}");
		}
		if (comp.Difficulty > 0)
		{
			list.Add("Difficulty: " + ((comp.Difficulty == 1) ? "hard" : ((comp.Difficulty == 2) ? "medium" : "easy")));
		}
		list.Add("Click to show its cards");
		return string.Join("\n", list);
	}

	internal static Brush ArtBrush(string cardId)
	{
		if (string.IsNullOrEmpty(cardId))
		{
			return RowBg;
		}
		if (artCache.TryGetValue(cardId, out var value))
		{
			return value;
		}
		Brush brush;
		try
		{
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.UriSource = new Uri("https://art.hearthstonejson.com/v1/tiles/" + cardId + ".png");
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.EndInit();
			brush = new ImageBrush(bitmapImage)
			{
				Stretch = Stretch.UniformToFill,
				AlignmentX = AlignmentX.Right
			};
		}
		catch (Exception ex)
		{
			Log.Tier7.Debug("no art for " + cardId + ": " + ex.Message);
			brush = RowBg;
		}
		artCache[cardId] = brush;
		return brush;
	}

	private static Brush TierBrush(int tier)
	{
		Color startColor;
		Color endColor;
		switch (tier)
		{
		case 1:
			startColor = Color.FromRgb(64, 138, 191);
			endColor = Color.FromRgb(56, 95, 122);
			break;
		case 2:
			startColor = Color.FromRgb(107, 160, 54);
			endColor = Color.FromRgb(88, 121, 55);
			break;
		case 3:
			startColor = Color.FromRgb(146, 160, 54);
			endColor = Color.FromRgb(104, 121, 55);
			break;
		case 4:
			startColor = Color.FromRgb(160, 124, 54);
			endColor = Color.FromRgb(121, 95, 55);
			break;
		case 5:
			startColor = Color.FromRgb(160, 72, 54);
			endColor = Color.FromRgb(121, 66, 55);
			break;
		default:
			startColor = Color.FromRgb(112, 112, 112);
			endColor = Color.FromRgb(64, 64, 64);
			break;
		}
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush(startColor, endColor, 45.0);
		linearGradientBrush.Freeze();
		return linearGradientBrush;
	}

	private void Position()
	{
		Settings instance = Settings.Instance;
		double height = Core.OverlayWindow.ViewHeight;
		double width = Core.OverlayWindow.ViewWidth;
		double length = ((instance.compsLeft >= 0.0) ? instance.compsLeft : (width - 260.0 * scale.ScaleX - height * 0.03));
		double length2 = ((instance.compsTop >= 0.0) ? instance.compsTop : (height * 0.08));
		// (Docked in the left column, the shared layout moves it afterwards: use where it was last placed.)
		double placed = Canvas.GetTop(root);
		Canvas.SetLeft(root, length);
		Canvas.SetTop(root, length2);
		Panel.SetZIndex(root, 1000);
		FitHeight(instance.dockColumn && !instance.editOverlays && !double.IsNaN(placed) ? Math.Max(placed, length2) : length2);
	}

	/// <summary>The list may use the screen down to the bottom edge (where the panel really is, also when docked).</summary>
	private void FitHeight(double top)
	{
		double height = Core.OverlayWindow.ViewHeight;
		double zoom = scale.ScaleX * Math.Max(0.6, Math.Min(1.6, Settings.Instance.overlayScale));
		double room = (height - top - 24.0) / Math.Max(0.3, zoom) - 52.0;
		listScroll.MaxHeight = Math.Max(160.0, room);
	}

	private void SetScale(double ratio)
	{
		ratio = Math.Max(0.5, Math.Min(ratio, 2.5));
		scale.ScaleX = ratio;
		scale.ScaleY = ratio;
	}

	private string lastTarget;

	private DateTime lastClick;

	private void OnDown(object sender, MouseButtonEventArgs e)
	{
		mouseDown = true;
		dragging = false;
		downMouse = e.GetPosition(Core.OverlayCanvas);
		downPos = new Point(Canvas.GetLeft(root), Canvas.GetTop(root));
		downOnHeader = IsInside(e.OriginalSource as DependencyObject, header);
		downComp = (downOnHeader ? null : CompUnder(e.OriginalSource as DependencyObject));
		// Outside "move overlays" a click acts at once (waiting for the button release lost clicks over the game).
		if (!Settings.Instance.editOverlays)
		{
			// A second click on the same thing right after the first (a double click, or the click arriving twice)
			// would close what the first one opened: ignore it.
			string act = downOnHeader ? null : ActUnder(e.OriginalSource as DependencyObject);
			string target = act != null ? "act:" + act : (downOnHeader ? "header" : downComp);
			if (target != null && target == lastTarget && (e.ClickCount > 1 || (DateTime.Now - lastClick).TotalMilliseconds < 400))
			{
				mouseDown = false;
				e.Handled = true;
				return;
			}
			lastTarget = target;
			lastClick = DateTime.Now;
			if (act != null && !actions.ContainsKey(act))
			{
				Log.Tier7.Debug("comps: click on " + act + " has no action (panel redrawn?)");
			}
			if (act != null && actions.TryGetValue(act, out var action))
			{
				Log.Tier7.Debug("comps: click on " + act);
				mouseDown = false;
				e.Handled = true;
				try
				{
					action();
				}
				catch (Exception ex)
				{
					Log.Tier7.Error("comps: click on " + act + " failed", ex);
				}
				Refresh();
				return;
			}
			OnUp(sender, e);
			return;
		}
		root.CaptureMouse();
		e.Handled = true;
	}

	private void OnMove(object sender, MouseEventArgs e)
	{
		if (!mouseDown)
		{
			return;
		}
		if (e.LeftButton != MouseButtonState.Pressed)
		{
			EndMouse();
			return;
		}
		Point position = e.GetPosition(Core.OverlayCanvas);
		if (!dragging && Settings.Instance.editOverlays && (Math.Abs(position.X - downMouse.X) > 4.0 || Math.Abs(position.Y - downMouse.Y) > 4.0))
		{
			dragging = true;
		}
		if (dragging)
		{
			Point point = EditMode.Snap(root, Math.Max(0.0, downPos.X + position.X - downMouse.X), Math.Max(0.0, downPos.Y + position.Y - downMouse.Y), Canvas.GetLeft(root), Canvas.GetTop(root));
			Settings.Instance.compsLeft = Math.Max(0.0, point.X);
			Settings.Instance.compsTop = Math.Max(0.0, point.Y);
			Position();
		}
	}

	private void OnUp(object sender, MouseButtonEventArgs e)
	{
		if (!mouseDown)
		{
			return;
		}
		bool num = dragging;
		EndMouse();
		if (num)
		{
			Settings.Save();
			Log.Tier7.Debug($"comps panel moved to {Settings.Instance.compsLeft:0},{Settings.Instance.compsTop:0}");
		}
		else if (downOnHeader)
		{
			Settings.Instance.compsCollapsed = !Settings.Instance.compsCollapsed;
			Settings.Save();
			shownKey = null;
			if (!shownKeyIsEdit)
			{
				try
				{
					redraw?.Invoke();
				}
				catch (Exception ex)
				{
					Log.Tier7.Error("comps panel redraw failed", ex);
				}
			}
		}
		else if (downComp == MoreTag)
		{
			showA = !showA;
			shownKey = null;
			Log.Tier7.Debug(showA ? "showing the other comps" : "other comps hidden");
		}
		else if (downComp != null)
		{
			expanded = ((expanded == downComp) ? null : downComp);
			Log.Tier7.Debug((expanded != null) ? ("showing the cards of " + expanded) : "comp cards closed");
			shownKey = null;
			try
			{
				redraw?.Invoke();
			}
			catch (Exception ex2)
			{
				Log.Tier7.Error("comps panel redraw failed", ex2);
			}
		}
		e.Handled = true;
	}

	private void EndMouse()
	{
		mouseDown = false;
		dragging = false;
		root.ReleaseMouseCapture();
	}

	private void OnWheel(object sender, MouseWheelEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			SetScale(EditMode.SnapScale(root, scale.ScaleX, scale.ScaleX + ((e.Delta > 0) ? 0.1 : (-0.1))));
			Settings.Instance.compsScale = scale.ScaleX;
			Settings.Save();
			Position();
			e.Handled = true;
		}
	}

	/// <summary>Draws the panel again now with the last data (after a click in it).</summary>
	private void Refresh()
	{
		shownKey = null;
		try
		{
			Update(lastInGame, lastGuides, lastScope, lastStats, lastBoard);
		}
		catch (Exception ex)
		{
			Log.Tier7.Error("comps panel redraw failed", ex);
		}
	}

	private static string ActUnder(DependencyObject source)
	{
		while (source != null)
		{
			if (source is FrameworkElement { Tag: string tag } && tag.StartsWith("act:"))
			{
				return tag.Substring(4);
			}
			source = ((source is Visual) ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source));
		}
		return null;
	}

	private static string CompUnder(DependencyObject source)
	{
		while (source != null)
		{
			if (source is FrameworkElement { Tag: string tag } && tag.StartsWith("comp:"))
			{
				return tag.Substring(5);
			}
			source = ((source is Visual) ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source));
		}
		return null;
	}

	private static bool IsInside(DependencyObject source, DependencyObject target)
	{
		while (source != null)
		{
			if (source == target)
			{
				return true;
			}
			source = ((source is Visual) ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source));
		}
		return false;
	}

	private static Brush Frozen(Color c)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(c);
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
}
