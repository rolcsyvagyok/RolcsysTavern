using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>
/// "Timewarp pool" panel: the Timewarped minions this lobby's Timewarp (Chronum) shop can offer, Minor (tier 3) and
/// Major (tier 5) tabs, grouped by tribe like the minion list, with a search box. Clicking the title bar folds it to
/// one line (every game starts folded). Built like the Scam panel.
/// </summary>
public class TimewarpPoolModule : Module
{
	public const string OverlayName = "Timewarp pool";

	private Border root;

	private StackPanel list;

	private ScrollViewer scroller;

	private FrameworkElement header;

	private FrameworkElement body;

	private TextBlock chevron;

	private TextBox searchBox;

	private string searchQuery = "";

	private readonly ScaleTransform scale = new ScaleTransform(1.0, 1.0);

	private string shownKey;

	private DateTime shownGame;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	private readonly List<Action> paintTabs = new List<Action>();

	public override string Name => OverlayName;

	public override ModuleLog Log => BGCompanion.Log.Tribes;

	public override bool EnabledInSettings => Settings.Instance.showTimewarpPool;

	/// <summary>Tab 0 = Minor Timewarp (tier 3 cards), 1 = Major Timewarp (tier 5).</summary>
	private static int CurrentTab => Settings.Instance.timewarpTab == 1 ? 1 : 0;

	/// <summary>
	/// This lobby's Timewarped minions of one Timewarp tier (0 = both). cards.json marks every Timewarp shop card with
	/// battlegroundsTimewarpCard; the golden copies (no golden id of their own) are left out.
	/// </summary>
	internal static List<Card> Pool(int tier)
	{
		var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
		bool duos = Core.Game?.IsBattlegroundsDuosMatch ?? false;
		return CardDb.All.Where(c => c.IsTimewarp && c.Type == "MINION" && c.GoldenDbfId > 0 && (tier == 0 ? c.TechLevel == 3 || c.TechLevel == 5 : c.TechLevel == tier)
			&& (duos || !c.IsDuosExclusive) && MinionTiersModule.InLobby(c, tribes, LobbyTribes.Complete)).ToList();
	}

	/// <summary>The name without the "Timewarped " every card here has.</summary>
	private static string ShortName(Card card) => card.Name.StartsWith("Timewarped ", StringComparison.Ordinal) ? card.Name.Substring(11) : card.Name;

	protected override void OnStart()
	{
		list = new StackPanel();
		scroller = new ScrollViewer
		{
			Content = list,
			VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Focusable = false
		};
		paintTabs.Clear();
		var tabs = new UniformGrid { Rows = 1, Margin = new Thickness(3.0, 4.0, 3.0, 0) };
		tabs.Children.Add(Tab("Minor", 0));
		tabs.Children.Add(Tab("Major", 1));
		var stack = new StackPanel();
		stack.Children.Add(tabs);
		stack.Children.Add(SearchField());
		stack.Children.Add(scroller);
		body = stack;
		// Title bar: ▾/▴ folds it, ✕ hides it (back from the ⚙ menu).
		chevron = new TextBlock { FontFamily = Theme.GlyphFont, FontSize = 11.0, Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 8, 0), IsHitTestVisible = false };
		var headerRight = new StackPanel { Orientation = Orientation.Horizontal };
		headerRight.Children.Add(chevron);
		headerRight.Children.Add(Hiding.HeaderButton(OverlayName, () => OnHide()));
		// As wide as the comps panel it sits under.
		FrameworkElement frame = Theme.Frame("Timewarp pool", body, out header, headerRight, 260.0);
		header.ToolTip = "Timewarped minions this lobby's Timewarp shop can offer. Click to open or fold; hover a minion to see it.";
		header.Cursor = Cursors.Hand;
		root = new Border { Background = Brushes.Transparent, Child = frame, LayoutTransform = scale, Visibility = Visibility.Collapsed };
		header.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Game);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		Panel.SetZIndex(root, 1000);
		EditMode.Register(root, OverlayName);
		// While open, panels under the list fade out (not the minion tiers: their open list hides this one instead).
		OverlayLayout.SetBlocker(root, () => body.Visibility == Visibility.Visible && body.IsVisible && body.ActualWidth > 0 && root.Opacity > 0.05
			? body.TransformToAncestor(Core.OverlayCanvas).TransformBounds(new Rect(0, 0, body.ActualWidth, body.ActualHeight))
			: Rect.Empty, el => el != MinionTiersModule.Root);
		ShowOpen();
	}

	private void ShowOpen()
	{
		bool open = Settings.Instance.timewarpOpen;
		body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
		chevron.Text = open ? "" : "";
		if (!open && Core.OverlayWindow?.Typing == true)
		{
			Core.OverlayWindow.EndTyping();
		}
	}

	/// <summary>Minor | Major: acts on mouse-down like the Scam tabs.</summary>
	private FrameworkElement Tab(string text, int index)
	{
		var label = new TextBlock { Text = text, FontFamily = Theme.Ui, FontSize = 11.0, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
		var tab = new Border { Child = label, CornerRadius = new CornerRadius(3.0), Padding = new Thickness(4.0, 1.0, 4.0, 2.0), Margin = new Thickness(1.0, 0, 1.0, 0), Cursor = Cursors.Hand };
		void Paint()
		{
			bool on = CurrentTab == index;
			tab.Background = on ? Theme.Gold : Theme.Row;
			label.Foreground = on ? Theme.OnAccent : Theme.Text;
		}
		paintTabs.Add(Paint);
		Paint();
		tab.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			e.Handled = true;
			if (CurrentTab == index)
			{
				return;
			}
			Settings.Instance.timewarpTab = index;
			Settings.Save();
			paintTabs.ForEach(p => p());
			shownKey = null;
		};
		return tab;
	}

	/// <summary>The search box, as the minion list's: clicking it takes the keyboard, Esc clears, a second Esc gives it back.</summary>
	private FrameworkElement SearchField()
	{
		searchBox = new TextBox
		{
			FontFamily = Theme.Ui,
			FontSize = 12.0,
			Padding = new Thickness(18.0, 2.0, 4.0, 3.0),
			BorderThickness = new Thickness(1.0),
			VerticalContentAlignment = VerticalAlignment.Center,
			ToolTip = "Name or card text, Minor and Major (\"divine\", \"gold\"). Esc clears"
		};
		// (Theme brushes are set in code, never in styles: see DEVELOPMENT.md.)
		searchBox.Background = Theme.Body;
		searchBox.Foreground = Theme.Text;
		searchBox.CaretBrush = Theme.Gold;
		searchBox.SelectionBrush = Theme.Gold;
		searchBox.BorderBrush = Theme.Outline;
		var hint = new TextBlock { Text = "Search", FontFamily = Theme.Ui, FontSize = 11.5, FontStyle = FontStyles.Italic, Foreground = Theme.Muted, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20.0, 0, 0, 1.0) };
		var icon = new TextBlock { Text = "", FontFamily = Theme.GlyphFont, FontSize = 11.0, Foreground = Theme.Muted, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5.0, 1.0, 0, 0) };
		var field = new Grid { Margin = new Thickness(3.0, 4.0, 3.0, 2.0) };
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
					Core.OverlayWindow?.EndTyping();
				}
			}
		};
		return field;
	}

	protected override void OnStop()
	{
		if (root != null)
		{
			EditMode.Unregister(root);
			Core.OverlayCanvas.Children.Remove(root);
		}
		root = null;
		shownKey = null;
	}

	protected override void OnHide()
	{
		if (root != null)
		{
			root.Visibility = Visibility.Collapsed;
		}
		CardPreview.Hide();
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		if (!EditMode.Preview(OverlayName) && (!game.IsBattlegroundsMatch || game.IsInMenu))
		{
			OnHide();
			return;
		}
		// Every game starts folded (the owner's call); opening it lasts until the game ends.
		if (game.StartTime != shownGame)
		{
			shownGame = game.StartTime;
			if (Settings.Instance.timewarpOpen)
			{
				Settings.Instance.timewarpOpen = false;
				Settings.Save();
			}
			searchBox.Text = "";
			ShowOpen();
		}
		double wanted = Math.Max(0.5, Math.Min(2.5, Settings.Instance.timewarpScale));
		if (Math.Abs(scale.ScaleX - wanted) > 0.001)
		{
			scale.ScaleX = scale.ScaleY = wanted;
		}
		scroller.MaxHeight = Math.Max(150.0, Core.OverlayWindow.ViewHeight * 0.5 / wanted);
		// A search looks through Minor and Major together.
		int tier = searchQuery.Length > 0 ? 0 : CurrentTab == 1 ? 5 : 3;
		string key = string.Join(",", LobbyTribes.Seen.OrderBy(t => t)) + "|" + game.IsBattlegroundsDuosMatch + "|" + LobbyTribes.Complete + "|" + CardDb.Count + "|" + tier + "|" + searchQuery;
		if (key != shownKey)
		{
			shownKey = key;
			var cards = Pool(tier);
			ArtCache.Prefetch(cards.Select(c => c.Id).ToList());
			Fill(cards.Where(Found).ToList(), tier == 0);
		}
		Position();
		root.Visibility = Visibility.Visible;
	}

	private bool Found(Card card)
	{
		return searchQuery.Length == 0 || ShortName(card).IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0
			|| AnomalyModule.Clean(card.Text).IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0;
	}

	/// <summary>Grouped as in the minion list: each lobby tribe, then minions of every tribe, then neutral ones.</summary>
	private void Fill(List<Card> cards, bool bothTiers)
	{
		list.Children.Clear();
		scroller.ScrollToVerticalOffset(0.0);
		if (cards.Count == 0)
		{
			string empty = searchQuery.Length > 0 ? $"Nothing matches \"{searchQuery}\"." : CardDb.Loaded ? "No Timewarped minions found for this lobby yet." : "Card data is still loading.";
			list.Children.Add(new TextBlock { Text = empty, Foreground = Theme.Muted, FontSize = 11.0, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6.0, 4.0, 6.0, 6.0) });
			return;
		}
		var groups = LobbyTribes.Seen.OrderBy(MinionTiersModule.TribeLabel)
			.Select(t => (Title: MinionTiersModule.Plural(MinionTiersModule.TribeLabel(t)), Cards: cards.Where(c => c.Races.Contains(t) || (c.Races.Length == 0 && c.AssociatedRaces.Contains(t))).ToList()))
			.Concat(new[]
			{
				(Title: "All tribes", Cards: cards.Where(c => c.Races.Contains("ALL")).ToList()),
				(Title: "Neutral", Cards: cards.Where(c => c.Races.Length == 0 && c.AssociatedRaces.Length == 0).ToList())
			});
		foreach (var (title, rows) in groups)
		{
			if (rows.Count == 0)
			{
				continue;
			}
			list.Children.Add(GroupHeader(title, rows.Count));
			foreach (var card in rows.OrderBy(c => c.TechLevel).ThenBy(c => c.Name))
			{
				list.Children.Add(Row(card, bothTiers));
			}
		}
	}

	private static FrameworkElement GroupHeader(string title, int count)
	{
		var row = new DockPanel { Margin = new Thickness(6.0, 5.0, 6.0, 1.0) };
		var n = new TextBlock { Text = count.ToString(), FontSize = 10.5, Foreground = Theme.Muted, VerticalAlignment = VerticalAlignment.Center };
		DockPanel.SetDock(n, Dock.Right);
		row.Children.Add(n);
		row.Children.Add(new TextBlock { Text = title.ToUpperInvariant(), FontFamily = Theme.Ui, FontSize = 10.0, FontWeight = FontWeights.Bold, Foreground = Theme.Gold, VerticalAlignment = VerticalAlignment.Center });
		return row;
	}

	/// <summary>A slim version of the minion list's row: art fading in from the right behind the name.</summary>
	private static FrameworkElement Row(Card card, bool showTier)
	{
		var grid = new Grid { Height = 24.0, ClipToBounds = true, Background = MinionTiersModule.RowBack, Cursor = Cursors.Hand };
		if (ArtCache.Art(card.Id) is ImageSource art)
		{
			var brush = new ImageBrush(art) { Stretch = Stretch.UniformToFill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = new Rect(0.1, 0.3, 0.8, 0.22), AlignmentY = AlignmentY.Center };
			RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
			grid.Children.Add(new Rectangle { Fill = brush, Width = 130.0, HorizontalAlignment = HorizontalAlignment.Right, OpacityMask = MinionTiersModule.ArtMask, IsHitTestVisible = false });
		}
		grid.Children.Add(new Rectangle { Fill = MinionTiersModule.NameShade, IsHitTestVisible = false });
		var name = Theme.CenteredText(ShortName(card), Theme.TitleFont, 12.5, Brushes.White, outline: true, null, 2.4);
		((FrameworkElement)name).HorizontalAlignment = HorizontalAlignment.Left;
		((FrameworkElement)name).Margin = new Thickness(7.0, 0, showTier ? 26.0 : 4.0, 0);
		grid.Children.Add(name);
		if (showTier)
		{
			// While searching both tiers: Minor (3) or Major (5).
			var tier = Theme.CenteredText(card.TechLevel.ToString(), Theme.TitleFont, 12.0, Theme.Gold, outline: true);
			((FrameworkElement)tier).HorizontalAlignment = HorizontalAlignment.Right;
			((FrameworkElement)tier).Margin = new Thickness(0, 0, 8.0, 0);
			grid.Children.Add(tier);
		}
		var outline = new Rectangle { Stroke = Theme.Gold, StrokeThickness = 1.0, IsHitTestVisible = false, Visibility = Visibility.Hidden };
		grid.Children.Add(outline);
		var row = new Border { Child = grid, BorderBrush = Brushes.Black, BorderThickness = new Thickness(0, 0, 0, 1.0) };
		row.MouseEnter += delegate { outline.Visibility = Visibility.Visible; };
		row.MouseLeave += delegate { outline.Visibility = Visibility.Hidden; };
		CardPreview.Attach(row, card.Id);
		return row;
	}

	/// <summary>Its own spot unless moved: right under the comps panel, same left edge (top right if the comps are off).</summary>
	private void Position()
	{
		var s = Settings.Instance;
		double height = Core.OverlayWindow.ViewHeight;
		double width = Core.OverlayWindow.ViewWidth;
		double w = root.ActualWidth > 0 ? root.ActualWidth : 262.0 * scale.ScaleX;
		Rect comps = OverlayLayout.BoundsOf(CompsPanel.Root);
		double left = comps.IsEmpty ? width - w - height * 0.03 : comps.Left;
		double top = comps.IsEmpty ? height * 0.12 : Math.Min(height - 40.0, comps.Bottom + 8.0);
		Canvas.SetLeft(root, s.timewarpLeft >= 0.0 ? s.timewarpLeft : Math.Max(0.0, Math.Min(width - w, left)));
		Canvas.SetTop(root, s.timewarpTop >= 0.0 ? s.timewarpTop : top);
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
			return;
		}
		// Outside Move & resize a click on the title bar opens or folds the list.
		Settings.Instance.timewarpOpen = !Settings.Instance.timewarpOpen;
		Settings.Save();
		ShowOpen();
		e.Handled = true;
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
		Settings.Instance.timewarpLeft = Math.Max(0.0, snapped.X);
		Settings.Instance.timewarpTop = Math.Max(0.0, snapped.Y);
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
			Settings.Instance.timewarpScale = Math.Max(0.5, Math.Min(2.5, next));
			Settings.Save();
			e.Handled = true;
		}
	}
}
