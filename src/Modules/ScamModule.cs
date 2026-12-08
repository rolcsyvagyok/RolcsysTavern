using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>
/// "Scam" panel: every minion in this lobby that kills whatever it touches (Venomous / Poisonous, those that
/// give it, Leeroy...), by tavern tier, in its own movable panel.
/// </summary>
public class ScamModule : Module
{
	public const string OverlayName = "Scam";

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

	public override string Name => "Scam";

	public override ModuleLog Log => BGCompanion.Log.Tribes;

	public override bool EnabledInSettings => Settings.Instance.showScam;

	/// <summary>Scam minions the text rules don't catch, by name.</summary>
	private static readonly HashSet<string> ExtraScam = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Leeroy the Reckless", "Heroic Underdog" };

	/// <summary>Venomous / Poisonous minions, those that give it, "destroy the minion that killed this" (Leeroy), Heroic Underdog.</summary>
	public static bool IsScam(Card card)
	{
		string text = Regex.Replace(card.Text ?? "", "<[^>]+>", "");
		return text.IndexOf("Venomous", StringComparison.OrdinalIgnoreCase) >= 0
			|| text.IndexOf("Poisonous", StringComparison.OrdinalIgnoreCase) >= 0
			|| text.IndexOf("destroy the minion that killed", StringComparison.OrdinalIgnoreCase) >= 0
			// Attack set to the enemy's Health: it always kills what it hits.
			|| Regex.IsMatch(text, @"Attack\b[^.]{0,60}\b(equal to|to)\b[^.]{0,60}\b(enemy|target|defender|it attacks|attacked|attacking)\b[^.]{0,40}Health", RegexOptions.IgnoreCase)
			|| ExtraScam.Contains(card.Name);
	}

	/// <summary>This game's scam minions (the panel's list), by tier then name. While Track is on, the comps panel lists them under "My minions" too.</summary>
	public static List<Card> InLobby() => InLobby(IsScam);

	/// <summary>Minions that make Tavern spells give more ("Your Tavern spells give an extra +1/+1"), and Squirky.</summary>
	public static bool IsSpellPower(Card card)
	{
		string text = Regex.Replace(card.Text ?? "", "<[^>]+>", "");
		return Regex.IsMatch(text, @"spells\s+give\s+an\s+extra", RegexOptions.IgnoreCase) || card.Name == "Squirky";
	}

	/// <summary>Economy minions the text rule catches but that are too weak to list (the owner's call).</summary>
	private static readonly HashSet<string> WeakEconomy = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Ambitious Cannoneer", "Wanderer Cho" };

	/// <summary>Gold and shop economy: gain Gold, max Gold, free / Health-paid Refreshes, cost reductions, sells for Gold, Tavern Coins, free Passes (Duos), free / cheap Bounties (Sky Admiral Rogers...). Not stat-only "after you spend N Gold" triggers.</summary>
	public static bool IsEconomy(Card card)
	{
		if (WeakEconomy.Contains(card.Name))
		{
			return false;
		}
		string text = Regex.Replace(card.Text ?? "", "<[^>]+>", "");
		return Regex.IsMatch(text, @"\bgains?\s+\d+\s+Gold|maximum\s+Gold|free\s+Refresh|instead\s+of\s+Gold|reduce\s+the\s+cost|costs?\s+\(\d+\)\s+less|sells\s+for\s+\d+\s+Gold|Tavern\s+Coin|Pass\s+each\s+turn\s+is\s+free|get\s+a\s+random\s+Bounty|Bounties\s+that\s+cost", RegexOptions.IgnoreCase);
	}

	private static readonly (string Label, Func<Card, bool> Pick, string Empty)[] TabDefs =
	{
		("Scam", IsScam, "No scam minions in this lobby."),
		("Spell power", IsSpellPower, "No spell power minions in this lobby."),
		("Economy", IsEconomy, "No economy minions in this lobby.")
	};

	private static int CurrentTab => Math.Max(0, Math.Min(TabDefs.Length - 1, Settings.Instance.scamTab));

	/// <summary>Whether a tab's "Add to tracked" is on (each tab has its own).</summary>
	private static bool TabTracked(int tab)
	{
		var s = Settings.Instance;
		return tab == 0 ? s.trackScam : tab == 1 ? s.trackSpellPower : s.trackEconomy;
	}

	private static void SetTabTracked(int tab, bool on)
	{
		var s = Settings.Instance;
		if (tab == 0) s.trackScam = on;
		else if (tab == 1) s.trackSpellPower = on;
		else s.trackEconomy = on;
	}

	/// <summary>Any tab's "Add to tracked" is on.</summary>
	public static bool AnyTracked => Settings.Instance.trackScam || Settings.Instance.trackSpellPower || Settings.Instance.trackEconomy;

	/// <summary>The minion belongs to a tab whose "Add to tracked" is on (My minions in the comps, a star in Bob's shop).</summary>
	public static bool IsTracked(Card card)
	{
		for (int i = 0; i < TabDefs.Length; i++)
		{
			if (TabTracked(i) && TabDefs[i].Pick(card))
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>This game's tracked minions from all tabs, by tier then name.</summary>
	public static List<Card> TrackedInLobby() => InLobby(IsTracked);

	/// <summary>The Track settings as one key part, so lists redraw when one changes.</summary>
	public static string TrackKey => $"{Settings.Instance.trackScam}{Settings.Instance.trackSpellPower}{Settings.Instance.trackEconomy}";

	private static List<Card> InLobby(Func<Card, bool> pick)
	{
		var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
		bool duos = Core.Game?.IsBattlegroundsDuosMatch ?? false;
		return CardDb.All.Where(c => c.IsBaconPoolMinion && c.TechLevel > 0 && (duos || !c.IsDuosExclusive)
			&& MinionTiersModule.InLobby(c, tribes, LobbyTribes.Complete) && pick(c))
			.OrderBy(c => c.TechLevel).ThenBy(c => c.Name).ToList();
	}

	private readonly List<Action> paintTabs = new List<Action>();

	/// <summary>Scam | Spell power | Economy: acts on mouse-down like Track (mouse-up was sometimes lost over the game).</summary>
	private FrameworkElement Tabs()
	{
		var row = new UniformGrid { Rows = 1, Margin = new Thickness(4.0, 6.0, 4.0, 0) };
		for (int i = 0; i < TabDefs.Length; i++)
		{
			row.Children.Add(Tab(TabDefs[i].Label, i));
		}
		return row;
	}

	private FrameworkElement Tab(string text, int index)
	{
		var label = new TextBlock { Text = text, FontFamily = Theme.Ui, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
		var tab = new Border { Child = label, CornerRadius = new CornerRadius(4.0), Padding = new Thickness(4.0, 2.0, 4.0, 3.0), Margin = new Thickness(2.0, 0, 2.0, 0), Cursor = Cursors.Hand };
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
			Settings.Instance.scamTab = index;
			Settings.Save();
			paintTabs.ForEach(p => p());
			TrackChanged?.Invoke(); // the Track button shows this tab's state
			shownKey = null;
		};
		return tab;
	}

	protected override void OnStart()
	{
		list = new StackPanel { Margin = new Thickness(6.0) };
		// ✕ in the header hides the list (like the comps panel's); it comes back from the ⚙ menu.
		Grid hide = Hiding.HeaderButton(OverlayName, () => OnHide());
		// "Track" next to the ✕: these minions get the shop tags' gold star in Bob's shop.
		var headerRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		headerRight.Children.Add(TrackButton());
		headerRight.Children.Add(hide);
		paintTabs.Clear();
		var body = new StackPanel();
		body.Children.Add(Tabs());
		body.Children.Add(list);
		FrameworkElement frame = Theme.Frame("Scam", body, out header, headerRight, 250.0);
		header.ToolTip = "Scam: minions in this lobby that destroy what they hit (Venomous, Poisonous, Leeroy...). Spell power: minions that make Tavern spells give more. Economy: gold, refreshes and discounts. Drag to move, scroll to resize in Move & resize mode.";
		root = new Border { Background = Brushes.Transparent, Child = frame, LayoutTransform = scale, Visibility = Visibility.Collapsed };
		header.MouseLeftButtonDown += OnDown;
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

	private static DateTime lastTrackClick = DateTime.MinValue;

	/// <summary>Raised when Track is switched, so the Scam panel's button repaints.</summary>
	internal static event Action TrackChanged;

	/// <summary>Switches the current tab's Track (with a 400 ms guard against a double click switching it straight back).</summary>
	internal static void ToggleTrack()
	{
		if ((DateTime.Now - lastTrackClick).TotalMilliseconds < 400.0)
		{
			return;
		}
		lastTrackClick = DateTime.Now;
		int tab = CurrentTab;
		bool on = !TabTracked(tab);
		SetTabTracked(tab, on);
		Settings.Save();
		TrackChanged?.Invoke();
		BGCompanion.Log.Tier7.Info(TabDefs[tab].Label.ToLowerInvariant() + " minions " + (on ? "tagged in Bob's shop (Track on)" : "no longer tagged in the shop (Track off)"));
	}

	/// <summary>
	/// The Track toggle: off = a dark pill with an outlined star; on = filled in the shop tags' gold
	/// ("In tracked"). Acts on mouse-down (mouse-up was sometimes lost over the game); doesn't start a header drag.
	/// Used in the Scam panel's title bar (the "Tracking" switch, <see cref="TrackButtonModule"/>, turns all the stars on or off).
	/// </summary>
	internal static FrameworkElement TrackButton(string offText = "Add to tracked", string onText = "In tracked")
	{
		var gold = Theme.Frozen(ShopTagsModule.TagColor);
		var ink = Theme.Frozen(Color.FromRgb(24, 18, 8));
		var icon = new TextBlock { FontFamily = Theme.GlyphFont, FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 4, 0) };
		var label = new TextBlock { FontFamily = Theme.Ui, FontSize = 11.0, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
		var row = new StackPanel { Orientation = Orientation.Horizontal };
		row.Children.Add(icon);
		row.Children.Add(label);
		var button = new Border
		{
			Child = row,
			CornerRadius = new CornerRadius(9.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(7.0, 1.0, 8.0, 2.0),
			Margin = new Thickness(0, 0, 6, 0),
			VerticalAlignment = VerticalAlignment.Center,
			Cursor = Cursors.Hand
		};
		bool hover = false;
		Paint();
		button.MouseEnter += delegate { hover = true; Paint(); };
		button.MouseLeave += delegate { hover = false; Paint(); };
		button.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			e.Handled = true;
			ToggleTrack();
		};
		button.Loaded += delegate { TrackChanged -= Paint; TrackChanged += Paint; Paint(); };
		button.Unloaded += delegate { TrackChanged -= Paint; };
		return button;
		void Paint()
		{
			bool on = TabTracked(CurrentTab);
			label.Text = on ? onText : offText;
			icon.Text = on ? "" : "";
			icon.Foreground = label.Foreground = on ? ink : hover ? gold : Theme.Text;
			button.Background = on ? gold : Theme.Frozen(Color.FromArgb(208, 28, 32, 34));
			button.BorderBrush = on || hover ? gold : Theme.Line;
			button.ToolTip = on ? "These minions are in your tracked minions (My minions in the comps, gold star in Bob's shop). Click to take them out." : "Add these minions to your tracked minions: My minions in the comps, and a gold star in Bob's shop";
		}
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
		bool preview = EditMode.Preview(OverlayName);
		if (!preview && (!game.IsBattlegroundsMatch || game.IsInMenu))
		{
			OnHide();
			return;
		}
		double wanted = Math.Max(0.5, Math.Min(2.5, Settings.Instance.scamScale));
		if (Math.Abs(scale.ScaleX - wanted) > 0.001)
		{
			scale.ScaleX = scale.ScaleY = wanted;
		}
		var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
		bool duos = game.IsBattlegroundsDuosMatch;
		int tab = CurrentTab;
		string key = string.Join(",", tribes.OrderBy(t => t)) + "|" + duos + "|" + LobbyTribes.Complete + "|" + CardDb.Count + "|" + tab;
		if (key != shownKey)
		{
			shownKey = key;
			Fill(InLobby(TabDefs[tab].Pick), TabDefs[tab].Empty);
		}
		Position();
		root.Visibility = Visibility.Visible;
	}

	private void Fill(List<Card> cards, string empty)
	{
		list.Children.Clear();
		if (cards.Count == 0)
		{
			list.Children.Add(new TextBlock { Text = empty, Foreground = Theme.Muted, FontSize = 11.5, Margin = new Thickness(4.0) });
			return;
		}
		foreach (var card in cards)
		{
			list.Children.Add(Row(card));
		}
	}

	private FrameworkElement Row(Card card)
	{
		var grid = new Grid { Margin = new Thickness(0, 0, 0, 2) };
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		var tier = new Border
		{
			Width = 20.0,
			Height = 20.0,
			CornerRadius = new CornerRadius(10.0),
			Background = Theme.AccentMid,
			BorderBrush = Theme.GoldLine,
			BorderThickness = new Thickness(1.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = new TextBlock { Text = card.TechLevel.ToString(), FontFamily = Theme.TitleFont, FontSize = 12.0, Foreground = Theme.Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
		};
		grid.Children.Add(tier);
		var art = new Border
		{
			Width = 42.0,
			Height = 24.0,
			Margin = new Thickness(6.0, 0, 6.0, 0),
			CornerRadius = new CornerRadius(3.0),
			Background = ArtCache.Art(card.Id) is ImageSource img ? new ImageBrush(img) { Stretch = Stretch.UniformToFill } : (Brush)Theme.Row,
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid.SetColumn(art, 1);
		grid.Children.Add(art);
		var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		text.Children.Add(new TextBlock { Text = card.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, TextTrimming = TextTrimming.CharacterEllipsis });
		text.Children.Add(new TextBlock { Text = AnomalyModule.Clean(card.Text), FontSize = 10.5, Foreground = Theme.Muted, TextTrimming = TextTrimming.CharacterEllipsis });
		Grid.SetColumn(text, 2);
		grid.Children.Add(text);
		var row = new Border
		{
			Child = grid,
			Background = Theme.Row,
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(4.0, 3.0, 4.0, 3.0)
		};
		row.MouseEnter += delegate { row.Background = Theme.RowHover; };
		row.MouseLeave += delegate { row.Background = Theme.Row; };
		CardPreview.Attach(row, card.Id);
		return row;
	}

	/// <summary>Its own spot: the right-hand column, below the comps, unless moved.</summary>
	private void Position()
	{
		var s = Settings.Instance;
		double height = Core.OverlayWindow.ViewHeight;
		double width = Core.OverlayWindow.ViewWidth;
		double left = s.scamLeft >= 0.0 ? s.scamLeft : width - 250.0 * scale.ScaleX - height * 0.03;
		double top = s.scamTop >= 0.0 ? s.scamTop : DefaultTop(height, height * 0.56);
		Canvas.SetLeft(root, left);
		Canvas.SetTop(root, top);
	}

	/// <summary>Below the comps panel when it is in the same column (it hides while the comps cover it).</summary>
	internal static double DefaultTop(double height, double fallback)
	{
		Rect comps = OverlayLayout.BoundsOf(CompsPanel.Root);
		if (!comps.IsEmpty && comps.Left > Core.OverlayWindow.ViewWidth * 0.5 && comps.Bottom + 8.0 < height * 0.85)
		{
			return Math.Max(fallback, comps.Bottom + 8.0);
		}
		return fallback;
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
		Settings.Instance.scamLeft = Math.Max(0.0, snapped.X);
		Settings.Instance.scamTop = Math.Max(0.0, snapped.Y);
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
			Settings.Instance.scamScale = Math.Max(0.5, Math.Min(2.5, next));
			Settings.Save();
			e.Handled = true;
		}
	}
}
