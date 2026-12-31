using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;
using BGCompanion;
using Hearthstone_Deck_Tracker.API;
using RolcsysBGHelper.Game;

namespace RolcsysBGHelper.App
{
	/// <summary>The app's main window: status, overlay settings, statistics, the minion fix, updates and more.</summary>
	public class MainWindow : Window
	{
		private static MainWindow instance;

		private static readonly Brush Bg = BGCompanion.Theme.WinBg;
		private static readonly Brush Side = BGCompanion.Theme.WinSide;
		private static readonly Brush CardBg = BGCompanion.Theme.WinCard;
		private static readonly Brush CardLine = BGCompanion.Theme.WinCardLine;
		private static readonly Brush Hover = BGCompanion.Theme.WinHover;
		private static readonly Brush Text = BGCompanion.Theme.Text;
		private static readonly Brush Muted = BGCompanion.Theme.Muted;
		private static readonly Brush Gold = BGCompanion.Theme.Gold;
		private static readonly Brush GoldSoft = BGCompanion.Theme.GoldSoft;
		private static readonly Brush Green = Br("#FF5BD27A");
		private static readonly Brush Red = Br("#FFEC6969");
		private static readonly Brush TrackOff = Br("#FF3A3F45");
		private static readonly FontFamily Ui = new FontFamily("Segoe UI Variable Text, Segoe UI");
		private static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

		private readonly Dictionary<string, Func<FrameworkElement>> pages = new Dictionary<string, Func<FrameworkElement>>();
		private readonly Dictionary<string, Border> navItems = new Dictionary<string, Border>();
		private readonly ContentControl content = new ContentControl();
		private readonly DispatcherTimer refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
		private readonly Grid scenery = new Grid { IsHitTestVisible = false };
		private string current;
		private Action refreshPage;

		/// <summary>A slim see-through scroll bar that fits every theme (fixed colours: theme brushes can't go in a style).</summary>
		private const string ScrollBarStyle = @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
  <Setter Property='Width' Value='12'/><Setter Property='MinWidth' Value='12'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
    <Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'>
      <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
      <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
      <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
        <Border x:Name='bar' Background='#55FFFFFF' CornerRadius='3' Margin='3,2'/>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bar' Property='Background' Value='#99FFFFFF'/></Trigger></ControlTemplate.Triggers>
      </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
    </Track></Grid>
  </ControlTemplate></Setter.Value></Setter>
</Style>";

		public static void ShowWindow(string page = null)
		{
			if (instance == null)
			{
				instance = new MainWindow();
				instance.Closed += delegate { instance = null; };
				instance.Show();
			}
			if (instance.WindowState == WindowState.Minimized)
			{
				instance.WindowState = WindowState.Normal;
			}
			instance.Activate();
			instance.Topmost = true;
			instance.Topmost = false;
			if (page != null)
			{
				instance.Navigate(page);
			}
		}

		private MainWindow()
		{
			Title = "Bob's Grotto";
			Width = 920;
			Height = 640;
			MinWidth = 760;
			MinHeight = 520;
			WindowStartupLocation = WindowStartupLocation.CenterScreen;
			Background = Bg;
			Foreground = Text;
			FontFamily = Ui;
			FontSize = 13.5;
			try
			{
				Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/RolcsysTavern;component/app.ico"));
			}
			catch
			{
			}
			WindowStyle = WindowStyle.None;
			ResizeMode = ResizeMode.CanResize;
			WindowChrome.SetWindowChrome(this, new WindowChrome
			{
				CaptionHeight = 44,
				ResizeBorderThickness = new Thickness(6),
				CornerRadius = new CornerRadius(0),
				GlassFrameThickness = new Thickness(0),
				UseAeroCaptionButtons = false
			});

			pages["Home"] = HomePage;
			pages["Overlays"] = OverlaysPage;
			pages["Look"] = LookPage;
			pages["Statistics"] = StatisticsPage;
			pages["Minion fix"] = MinionFixPage;
			pages["Updates"] = UpdatesPage;
			pages["General"] = GeneralPage;
			pages["About"] = AboutPage;

			var root = new Grid();
			root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
			root.ColumnDefinitions.Add(new ColumnDefinition());
			root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
			root.RowDefinitions.Add(new RowDefinition());

			var sideBg = new Border { Background = Side, BorderBrush = CardLine, BorderThickness = new Thickness(0, 0, 1, 0) };
			Grid.SetRowSpan(sideBg, 2);
			root.Children.Add(sideBg);
			Grid.SetRowSpan(scenery, 2);
			Grid.SetColumnSpan(scenery, 2);
			root.Children.Add(scenery);

			// Title bar: logo + name on the left, window buttons on the right
			var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
			brand.Children.Add(Logo(22));
			brand.Children.Add(new TextBlock { Text = "Bob's Grotto", FontFamily = Fonts.Title, FontSize = 17, Foreground = Gold, Margin = new Thickness(10, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center });
			root.Children.Add(brand);

			var caption = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
			caption.Children.Add(CaptionButton("", () => WindowState = WindowState.Minimized, false));
			caption.Children.Add(CaptionButton("", Close, true));
			Grid.SetColumn(caption, 1);
			root.Children.Add(caption);

			var nav = new StackPanel { Margin = new Thickness(10, 8, 10, 10) };
			AddNav(nav, "Home", "");
			AddNav(nav, "Overlays", "");
			AddNav(nav, "Look", "\uE790");
			AddNav(nav, "Statistics", "");
			AddNav(nav, "Minion fix", "");
			AddNav(nav, "Updates", "");
			AddNav(nav, "General", "");
			AddNav(nav, "About", "");
			var navHost = new DockPanel { LastChildFill = false };
			DockPanel.SetDock(nav, Dock.Top);
			navHost.Children.Add(nav);
			var version = new TextBlock { Text = "Version " + BGCompanionPlugin.PluginVersion, Foreground = Muted, FontSize = 11.5, Margin = new Thickness(20, 0, 0, 14) };
			DockPanel.SetDock(version, Dock.Bottom);
			navHost.Children.Add(version);
			Grid.SetRow(navHost, 1);
			root.Children.Add(navHost);

			var scroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(28, 4, 28, 24) };
			scroll.Resources.Add(typeof(ScrollBar), System.Windows.Markup.XamlReader.Parse(ScrollBarStyle));
			Grid.SetRow(scroll, 1);
			Grid.SetColumn(scroll, 1);
			root.Children.Add(scroll);

			Content = root;
			refresh.Tick += delegate { refreshPage?.Invoke(); };
			refresh.Start();
			ShowScenery();
			void NewTheme()
			{
				ShowScenery();
				Navigate(current);
			}
			Theme.ThemeChanged += NewTheme;
			Closed += delegate
			{
				refresh.Stop();
				Theme.ThemeChanged -= NewTheme;
			};
			Navigate("Home");
		}

		/// <summary>The theme's picture behind the page and its strip beside the menu.</summary>
		private void ShowScenery()
		{
			scenery.Children.Clear();
			var picture = Scenery.Backdrop();
			picture.Margin = new Thickness(210, 0, 0, 0);
			var veil = Scenery.Veil();
			veil.Margin = picture.Margin;
			var seam = Scenery.Seam();
			seam.HorizontalAlignment = HorizontalAlignment.Left;
			seam.Margin = new Thickness(190, 0, 0, 0);
			scenery.Children.Add(picture);
			scenery.Children.Add(veil);
			scenery.Children.Add(seam);
		}

		private void Navigate(string page)
		{
			if (!pages.ContainsKey(page))
			{
				return;
			}
			current = page;
			refreshPage = null;
			foreach (var item in navItems)
			{
				bool on = item.Key == page;
				item.Value.Background = on ? Scenery.NavOn : Brushes.Transparent;
				((item.Value.Child as StackPanel)?.Children[0] as TextBlock).Foreground = on ? Text : Muted;
				((item.Value.Child as StackPanel)?.Children[1] as TextBlock).Foreground = on ? Text : Muted;
			}
			var view = pages[page]();
			view.Opacity = 0;
			content.Content = view;
			view.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
		}

		// ---------- pages ----------

		private FrameworkElement HomePage()
		{
			void MoveOverlays()
			{
				Settings.Instance.editOverlays = true;
				Settings.Save();
				Notify("Move & resize is on: it shows in Battlegrounds. Press Done there when you are finished.");
			}
			var games = new List<SessionData.SavedGame>();
			try
			{
				games = SessionData.LoadSavedGames();
			}
			catch (Exception ex)
			{
				Log.Core.Warn("home page: could not read the saved games: " + ex.Message);
			}
			var page = new StackPanel { MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
			page.Children.Add(Banner(games));
			var tiles = new UniformGrid { Columns = 3, Margin = new Thickness(-6, 8, -6, 2) };
			tiles.Children.Add(Tile("Stats page", "Charts, heroes, placements", StatsPage.Open));
			tiles.Children.Add(Tile("Move & resize", "Put the overlays your way", MoveOverlays));
			tiles.Children.Add(Tile("Data folder", "Settings, logs, history", () => OpenFolder(Settings.Folder)));
			page.Children.Add(tiles);
			var grid = new UniformGrid { Columns = 2, Margin = new Thickness(-6, 0, -6, 0) };
			var hs = StatusCard("", "Hearthstone");
			var you = StatusCard("", "You");
			var game = StatusCard("", "Current game");
			var update = StatusCard("", "Updates");
			grid.Children.Add(hs.Card);
			grid.Children.Add(you.Card);
			grid.Children.Add(game.Card);
			grid.Children.Add(update.Card);
			page.Children.Add(grid);

			RecentGames(page, games);

			refreshPage = () =>
			{
				bool running = Hearthstone.IsRunning;
				hs.Set(running ? "Running" : "Not running", running ? Green : Muted,
					running ? (Program.LogFile != null ? "Reading " + Path.GetFileName(Program.LogFile) : "Waiting for the game log... restart Hearthstone once if this stays.") : "Start Hearthstone and the overlay appears on top of it.");
				string tag = ClientInfo.BattleTag();
				var (solo, duos) = ClientInfo.Rating();
				int rating = Math.Max(solo, duos);
				you.Set(tag ?? "Not seen yet", tag != null ? Text : Muted,
					rating > 0 ? $"Rating {rating:N0} ({(duos > 0 ? "Duos" : "Solo")}, from the leaderboard)" : "Your rating shows during a game if you are on the leaderboard.");
				var g = Core.Game;
				if (g.IsInMenu || !g.IsBattlegroundsMatch)
				{
					game.Set(g.CurrentMode == "BACON" ? "In the Battlegrounds menu" : "No game", Muted, "Tribes and boards show here during a Battlegrounds game.");
				}
				else
				{
					string tribes = LobbyTribes.Seen.Count == 0 ? "tribes: looking..." : "Tribes: " + string.Join(", ", LobbyTribes.Seen.Select(TribeName)) + (LobbyTribes.Seen.Count < 5 ? " (still looking)" : "");
					game.Set((g.IsBattlegroundsDuosMatch ? "Duos" : "Solo") + $", turn {g.GetTurnNumber()}", Gold, tribes);
				}
				update.Set(Updater.Available != null ? $"Version {Updater.Available} is out" : "Version " + BGCompanionPlugin.PluginVersion,
					Updater.Available != null ? Gold : Text, Updater.Available != null ? "Open Updates to install it." : Updater.Status);
			};
			refreshPage();
			return page;
		}

		/// <summary>Home's banner: the theme's picture, with the rating and how the last 10 games went.</summary>
		private static FrameworkElement Banner(List<SessionData.SavedGame> games)
		{
			// Solo and Duos places and ratings don't mix: the mode of the latest game.
			var last = games.Where(g => g.Duos == games[0].Duos && g.Placement > 0).Take(10).ToList();
			var panel = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
			panel.Children.Add(new TextBlock { Text = "Home", FontFamily = Fonts.Title, FontSize = 30 });
			panel.Children.Add(new TextBlock { Text = games.Count == 0 ? "Play a game and your results show here." : games[0].Duos ? "Battlegrounds Duos" : "Battlegrounds Solo", Foreground = Text, Margin = new Thickness(0, 4, 0, 16) });
			if (last.Count > 0)
			{
				var figures = new WrapPanel();
				int? rating = last.Select(g => g.RatingAfter).FirstOrDefault(r => r.HasValue);
				int change = last.Sum(g => g.Delta ?? 0);
				string lastGames = last.Count == 1 ? "last game" : "last " + last.Count + " games";
				figures.Children.Add(Figure(rating?.ToString("N0") ?? "-", "Rating", Text));
				figures.Children.Add(Figure(change.ToString("+#,0;-#,0;0"), "MMR, " + lastGames, change < 0 ? Red : Green));
				figures.Children.Add(Figure(last.Average(g => g.Placement).ToString("0.0"), "Average place, " + lastGames, Text));
				panel.Children.Add(figures);
			}
			return new Border { Background = Scenery.Banner(), BorderBrush = Gold, BorderThickness = new Thickness(1.5), CornerRadius = CardCorners, Margin = new Thickness(0, 8, 0, 0), MinHeight = 190, Child = panel };
		}

		private static Border Figure(string value, string label, Brush color)
		{
			var panel = new StackPanel();
			panel.Children.Add(new TextBlock { Text = value, FontFamily = Fonts.Title, FontSize = 24, Foreground = color, HorizontalAlignment = HorizontalAlignment.Center });
			panel.Children.Add(new TextBlock { Text = label, FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
			return new Border { Child = panel, Background = CardBg, BorderBrush = CardLine, BorderThickness = new Thickness(1), CornerRadius = CardCorners, Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 8, 0), MinWidth = 96 };
		}

		private static Button Tile(string title, string hint, Action click)
		{
			var b = MakeButton(null, "", click, CardBg, Text, Hover);
			var text = new StackPanel();
			text.Children.Add(new TextBlock { Text = title, FontFamily = Fonts.Title, FontSize = 15 });
			text.Children.Add(new TextBlock { Text = hint, Foreground = Muted, FontSize = 12, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
			var arrow = new TextBlock { Text = "\uE76C", FontFamily = Icons, FontSize = 11, Foreground = Gold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
			DockPanel.SetDock(arrow, Dock.Right);
			var row = new DockPanel();
			row.Children.Add(arrow);
			row.Children.Add(text);
			b.Content = row;
			b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
			b.BorderBrush = CardLine;
			b.BorderThickness = new Thickness(1);
			b.Margin = new Thickness(6);
			return b;
		}

		private static void RecentGames(StackPanel page, List<SessionData.SavedGame> games)
		{
			if (games.Count == 0)
			{
				return;
			}
			var list = Group(page, "Recent games");
			foreach (var g in games.Take(5))
			{
				if (list.Children.Count > 0)
				{
					Divider(list);
				}
				var row = new Grid { Margin = new Thickness(16, 9, 16, 9) };
				row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
				row.ColumnDefinitions.Add(new ColumnDefinition());
				row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
				row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
				void Cell(int column, string text, Brush color, bool right)
				{
					var t = new TextBlock { Text = text, Foreground = color, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = right ? TextAlignment.Right : TextAlignment.Left };
					Grid.SetColumn(t, column);
					row.Children.Add(t);
				}
				bool top = g.Placement > 0 && g.Placement <= (g.Duos ? 2 : 4);
				Cell(0, g.Placement > 0 ? "#" + g.Placement : "-", top ? Gold : Muted, false);
				Cell(1, g.Hero, Text, false);
				Cell(2, g.Delta?.ToString("+0;-0;0") ?? "", g.Delta < 0 ? Red : Green, true);
				Cell(3, g.Start.ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture), Muted, true);
				list.Children.Add(row);
			}
		}

		private FrameworkElement OverlaysPage()
		{
			var s = Settings.Instance;
			var page = Page("Overlays", "What shows on top of Hearthstone, grouped by when you see it. Switch one on to set its size.");

			var tools = Group(page, null);
			ActionRow(tools, "", "Move & resize", "Drag panels to move them, scroll over one to resize it. It opens in Battlegrounds; press Done there.", "Move & resize", () =>
			{
				s.editOverlays = true;
				Settings.Save();
				Notify("Move & resize is on: it shows in Battlegrounds. Press Done there when you are finished.");
			}, true);
			ActionRow(tools, "", "Reset positions", "Puts every panel back where it starts.", "Reset", () =>
			{
				OverlayMenu.ResetPositions();
				Notify("Overlay positions reset.");
			}, false);

			var shop = Group(page, "In the shop");
			OverlayRow(shop, "", "Minion tiers", "Tier buttons at the top; click one to list its minions for this lobby.", s.showMinionTiers, v => s.showMinionTiers = v, s.minionTiersScale, 0.5, 2.0, v => s.minionTiersScale = v);
			OverlayRow(shop, "", "Turn counter", "\"Turn N\" next to the tier buttons.", s.showTurnCounter, v => s.showTurnCounter = v);
			var favourites = TribesStrip.Favourites();
			var fav = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
			foreach (var t in TribesStrip.Tribes.Where(t => t.Key != "ABERRATION").OrderBy(t => t.Value.Label))
			{
				string race = t.Key;
				fav.Children.Add(Chip(t.Value.Label, favourites.Contains(race), on => TribesStrip.SetFavourite(race, on)));
			}
			OverlayRow(shop, "", "Tribes", "The lobby's tribes. Favourites (below) are highlighted.", s.showTribes, v => s.showTribes = v, s.tribesScale, 0.5, 2.0, v => s.tribesScale = v, fav);
			OverlayRow(shop, "", "Anomaly", "The lobby's anomaly at the end of the tribe strip; hover it for the card.", s.showAnomaly, v => s.showAnomaly = v, s.anomalyScale, 0.6, 2.0, v => s.anomalyScale = v,
				Chip("Banner at the start of a game", s.anomalyBanner, on => { s.anomalyBanner = on; BGCompanion.Settings.Save(); }));
			OverlayRow(shop, "", "Scam", "Minions in this lobby that destroy what they hit (Venomous, Poisonous, Leeroy...), by tier. Tabs for Spell power (Tavern spells give more) and Economy (gold, refreshes, discounts) minions too.", s.showScam, v => s.showScam = v, s.scamScale, 0.5, 2.5, v => s.scamScale = v);
			OverlayRow(shop, "", "Counters", "Blood Gem size, tavern spell power, free refreshes, gold next turn, Elemental and Pirate buffs. Only the ones in play show.", s.showCounters, v => s.showCounters = v, s.countersScale, 0.5, 2.5, v => s.countersScale = v);
			OverlayRow(shop, "", "Top compositions", "The top comps with their key minions (from HSReplay.net's comp guides). Edit the list, or share it with a friend.", s.showCompsPanel, v => s.showCompsPanel = v, s.compsScale, 0.5, 2.0, v => s.compsScale = v,
				CompsButtons());
			OverlayRow(shop, "", "Shop tags", "Pin a comp (the pin on its row in the comps panel): its minions get a tag when they show up in Bob's shop. Line the tags up in Move & resize.", s.showShopTags, v => s.showShopTags = v, s.shopTagScale, 0.6, 2.0, v => s.shopTagScale = v);
			OverlayRow(shop, "", "Dark Gift counter", "How many Dark Gift uses are left.", s.showDarkGiftCounter, v => s.showDarkGiftCounter = v, s.darkGiftLabelScale, 0.5, 2.5, v => s.darkGiftLabelScale = v);

			var combat = Group(page, "In combat");
			OverlayRow(combat, "", "Battle odds", "Win / tie / loss from Firestone's simulator, at the top of the screen. A thin bar that opens when you hover it; in the shop it shows the last fight the same way.", s.showBattleSim, v => s.showBattleSim = v, s.battleSimScale, 0.6, 2.0, v => s.battleSimScale = v,
				Chip("Always open", s.battleSimAlwaysOpen, on => { s.battleSimAlwaysOpen = on; BGCompanion.Settings.Save(); }));

			var board = Group(page, "On the leaderboard");
			OverlayRow(board, "", "Opponent boards", "Hover a player to see their last board (in Duos, the whole team).", s.showOpponentBoards, v => s.showOpponentBoards = v, s.opponentBoardScale, 0.6, 2.0, v => s.opponentBoardScale = v);
			OverlayRow(board, "", "Player MMRs", "Ratings next to each player (only for players on the public leaderboard).", s.showTileLabels, v => s.showTileLabels = v);
			OverlayRow(board, "", "Player levels", "Tavern tier badges.", s.showTierBadges, v => s.showTierBadges = v);

			var menu = Group(page, "In the menu");
			OverlayRow(menu, "", "Match history", "This session: MMR, games, placements.", s.sessionWindowOpen, v => s.sessionWindowOpen = v, s.sessionScale, 0.5, 2.0, v => s.sessionScale = v);

			var duos = Group(page, "Duos only");
			OverlayRow(duos, "", "Team MMR", "Every team's rating.", s.showTeamPanel, v => s.showTeamPanel = v);
			OverlayRow(duos, "", "Partner's Dark Gift", "Your partner's Dark Discovery choices.", s.showPartnerGifts, v => s.showPartnerGifts = v, s.partnerGiftsScale, 0.5, 2.0, v => s.partnerGiftsScale = v);
			return page;
		}

		private FrameworkElement LookPage()
		{
			var s = Settings.Instance;
			var page = Page("Look", "How every overlay looks. Changes show straight away.");
			var style = Group(page, "Style");
			// Theme: the colours of every panel and of this window.
			var themeRow = new Grid { Margin = new Thickness(16, 12, 16, 4) };
			themeRow.ColumnDefinitions.Add(new ColumnDefinition());
			themeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			var themeText = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
			themeText.Children.Add(new TextBlock { Text = "Theme" });
			themeText.Children.Add(new TextBlock { Text = "Classic: gold, by the fire in Bob's tavern. Grotto: turquoise, a wreck on a reef. Midnight: silver-grey, a keep under the moon. Crystal: rose, a crystal cave.", Foreground = Muted, FontSize = 12, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
			themeRow.Children.Add(themeText);
			var themeSegments = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
			var themeButtons = new System.Collections.Generic.List<(Border Button, string Value)>();
			void PaintThemes()
			{
				foreach (var (b, v) in themeButtons)
				{
					bool on = (s.panelTheme ?? "classic") == v;
					b.Background = on ? Gold : Brushes.Transparent;
					((TextBlock)b.Child).Foreground = on ? Theme.OnAccent : Text;
				}
			}
			foreach (var (label, value, corners) in new[] { ("Classic", "classic", new CornerRadius(8, 0, 0, 8)), ("Grotto", "grotto", new CornerRadius(0)), ("Midnight", "midnight", new CornerRadius(0)), ("Crystal", "crystal", new CornerRadius(0, 8, 8, 0)) })
			{
				var b = new Border
				{
					Child = new TextBlock { Text = label, Margin = new Thickness(14, 6, 14, 6) },
					BorderBrush = Gold,
					BorderThickness = new Thickness(1),
					CornerRadius = corners,
					Cursor = Cursors.Hand
				};
				b.MouseLeftButtonUp += delegate
				{
					s.panelTheme = value;
					Settings.Save();
					// Straight away (the overlays follow on their next tick).
					Theme.ApplyLook(s.panelStyle == "glass", Math.Max(0.4, Math.Min(1.0, s.panelOpacity)), value);
					PaintThemes();
				};
				themeButtons.Add((b, value));
				themeSegments.Children.Add(b);
			}
			PaintThemes();
			Grid.SetColumn(themeSegments, 1);
			themeRow.Children.Add(themeSegments);
			style.Children.Add(themeRow);
			var styleRow = new Grid { Margin = new Thickness(16, 12, 16, 12) };
			styleRow.ColumnDefinitions.Add(new ColumnDefinition());
			styleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			var styleText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
			styleText.Children.Add(new TextBlock { Text = "Panels" });
			styleText.Children.Add(new TextBlock { Text = "Solid: dark and easy to read. Glass: lighter and see-through.", Foreground = Muted, FontSize = 12, Margin = new Thickness(0, 2, 0, 0) });
			styleRow.Children.Add(styleText);
			var segments = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
			Border solid = null, glass = null;
			void Paint()
			{
				bool g = s.panelStyle == "glass";
				solid.Background = g ? Brushes.Transparent : Gold;
				((TextBlock)solid.Child).Foreground = g ? Text : Theme.OnAccent;
				glass.Background = g ? Gold : Brushes.Transparent;
				((TextBlock)glass.Child).Foreground = g ? Theme.OnAccent : Text;
			}
			Border Segment(string label, string value, CornerRadius corners)
			{
				var b = new Border
				{
					Child = new TextBlock { Text = label, Margin = new Thickness(16, 6, 16, 6) },
					BorderBrush = Gold,
					BorderThickness = new Thickness(1),
					CornerRadius = corners,
					Cursor = Cursors.Hand
				};
				b.MouseLeftButtonUp += delegate
				{
					s.panelStyle = value;
					Settings.Save();
					Paint();
				};
				return b;
			}
			solid = Segment("Solid", "solid", new CornerRadius(8, 0, 0, 8));
			glass = Segment("Glass", "glass", new CornerRadius(0, 8, 8, 0));
			segments.Children.Add(solid);
			segments.Children.Add(glass);
			Paint();
			Grid.SetColumn(segments, 1);
			styleRow.Children.Add(segments);
			style.Children.Add(styleRow);
			Slider(style, "Panel opacity", s.panelOpacity, 0.4, 1.0, v => s.panelOpacity = v);
			Slider(style, "Overall size", s.overlayScale, 0.6, 1.6, v => s.overlayScale = v);
			Toggle(style, "Shrink with the game window", "When Hearthstone runs in a window smaller than the screen, the whole overlay shrinks with it so every panel keeps its place.", s.fitToGameWindow, v => s.fitToGameWindow = v);

			var layout = Group(page, "Layout");
			Toggle(layout, "Only what's needed", "Always: match history. Shop: tribes, minion tiers, team MMR and the rest. Combat: battle odds. Panels fade in and out; everything shows while moving overlays.", s.smartOverlays, v => s.smartOverlays = v);
			Toggle(layout, "Panels in one column", "Match history, Team MMR, top compositions and partner's Dark Discovery one under the other; drag any of them (Move overlays) to move the whole column. Off: each panel goes where you put it.", s.dockColumn, v => s.dockColumn = v);
			return page;
		}

		/// <summary>One overlay: icon, name, what it does, an on/off switch, and (while on) its size.</summary>
		/// <summary>Edit the comps list, or share it with a friend: as a file or through the clipboard (e.g. Discord).</summary>
		private static FrameworkElement CompsButtons()
		{
			var panel = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
			void Add(string icon, string text, Action click)
			{
				var b = SecondaryButton(icon, text, () =>
				{
					try
					{
						click();
					}
					catch (Exception ex)
					{
						MessageBox.Show("That did not work: " + ex.Message, "Bob's Grotto");
					}
				});
				b.Margin = new Thickness(0, 0, 8, 8);
				panel.Children.Add(b);
			}
			void Imported(int n) => MessageBox.Show(n > 0 ? $"Comps list imported: {n} comps. It shows in your next game (your old list is saved as comps.backup.txt)." : "That is not a comps list.", "Bob's Grotto");
			Add("\uE70F", "Edit list", () => { ManualComps.Load(); Process.Start("notepad.exe", "\"" + ManualComps.FilePath + "\""); });
			Add("\uE72D", "Share as file", () =>
			{
				var dialog = new Microsoft.Win32.SaveFileDialog { FileName = "Bob's Grotto comps.txt", Filter = "Comps list (*.txt)|*.txt", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop) };
				if (dialog.ShowDialog() == true)
				{
					File.WriteAllText(dialog.FileName, ManualComps.ExportText());
					MessageBox.Show("Saved. Send this file to your friend; they click \"Import file\" in the same place.", "Bob's Grotto");
				}
			});
			Add("\uE8B5", "Import file", () =>
			{
				var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Comps list (*.txt)|*.txt|All files|*.*" };
				if (dialog.ShowDialog() == true)
				{
					Imported(ManualComps.Import(File.ReadAllText(dialog.FileName)));
				}
			});
			Add("\uE8C8", "Copy", () =>
			{
				Clipboard.SetText(ManualComps.ExportText());
				MessageBox.Show("Comps list copied. Paste it to your friend (e.g. on Discord); they copy it and click \"Paste\".", "Bob's Grotto");
			});
			Add("\uE77F", "Paste", () => Imported(ManualComps.Import(Clipboard.GetText())));
			return panel;
		}

		private static void OverlayRow(StackPanel list, string icon, string title, string hint, bool on, Action<bool> set,
			double size = double.NaN, double min = 0.5, double max = 2.0, Action<double> setSize = null, FrameworkElement extra = null)
		{
			if (list.Children.Count > 0)
			{
				Divider(list);
			}
			var outer = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };
			var grid = new Grid();
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			grid.Children.Add(new TextBlock { Text = icon, FontFamily = Icons, FontSize = 17, Foreground = Gold, VerticalAlignment = VerticalAlignment.Center });
			var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
			text.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold });
			text.Children.Add(new TextBlock { Text = hint, Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
			Grid.SetColumn(text, 1);
			grid.Children.Add(text);
			var sw = new ToggleSwitch { IsOn = on, VerticalAlignment = VerticalAlignment.Center };
			Grid.SetColumn(sw, 2);
			grid.Children.Add(sw);
			outer.Children.Add(grid);
			// Settings that only matter while it is on, indented under the name.
			var more = new StackPanel { Margin = new Thickness(34, 8, 0, 0), Visibility = on ? Visibility.Visible : Visibility.Collapsed };
			if (setSize != null)
			{
				var sizeRow = new Grid();
				sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
				sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
				sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
				sizeRow.Children.Add(new TextBlock { Text = "Size", Foreground = Muted, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
				var label = new TextBlock { Text = $"{size:0.0}x", Foreground = Muted, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
				var slider = new System.Windows.Controls.Slider { Minimum = min, Maximum = max, Value = size, SmallChange = 0.1, LargeChange = 0.2, TickFrequency = 0.1, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
				slider.ValueChanged += (o, e) =>
				{
					setSize(e.NewValue);
					label.Text = $"{e.NewValue:0.0}x";
					Settings.Save();
				};
				Grid.SetColumn(slider, 1);
				Grid.SetColumn(label, 2);
				sizeRow.Children.Add(slider);
				sizeRow.Children.Add(label);
				more.Children.Add(sizeRow);
			}
			if (extra != null)
			{
				more.Children.Add(extra);
			}
			if (more.Children.Count > 0)
			{
				outer.Children.Add(more);
			}
			sw.Toggled += value =>
			{
				set(value);
				Settings.Save();
				more.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
			};
			grid.Background = Brushes.Transparent;
			grid.Cursor = Cursors.Hand;
			grid.MouseLeftButtonUp += (o, e) =>
			{
				if (!(e.OriginalSource is DependencyObject d && IsInside(d, sw)) && sw.IsEnabled)
				{
					sw.IsOn = !sw.IsOn;
				}
			};
			list.Children.Add(outer);
		}

		private FrameworkElement StatisticsPage()
		{
			var page = Page("Statistics", "Your games, saved on this PC.");
			var card = Group(page, null);
			ActionRow(card, "", "Stats page", "Charts, heroes, placements, achievements, last fights.", "Open", StatsPage.Open, true);
			ActionRow(card, "", "Remove games", "Take test or broken games out of your statistics.", "Choose...", GamesWindow.ShowWindow, false);
			ActionRow(card, "", "Match history file", "MatchHistory.json, to back up or move to another PC.", "Show", ToolsWindow.OpenMatchHistory, false);
			return page;
		}

		private FrameworkElement MinionFixPage()
		{
			var page = Page("Minion fix", "Stops minions dancing, swapping around and ending up out of position.");
			var card = Group(page, null);
			var status = new TextBlock { FontSize = 13, Margin = new Thickness(16, 14, 16, 0), TextWrapping = TextWrapping.Wrap };
			card.Children.Add(status);
			ToggleSwitch sw = null;
			sw = Toggle(card, "Fix minion dancing", "Takes effect the next time Hearthstone starts. Close Hearthstone before changing it.",
				DanceFix.Current == DanceFix.State.On, on =>
				{
					string msg = DanceFix.Apply(on);
					Settings.Instance.fixMinionDance = DanceFix.Current == DanceFix.State.On;
					if (msg != null)
					{
						Notify(msg);
					}
					sw.Show(DanceFix.Current == DanceFix.State.On);
				});
			page.Children.Add(Note("", "The fix is a BepInEx mod that changes the Hearthstone client, which Blizzard's terms do not allow. Use it at your own risk."));
			page.Children.Add(Note("", "Made by RainWritesCode (Nomi's Kitchen). All credit for the fix goes to them.", "Open their GitHub", () => OpenUrl("https://github.com/RainWritesCode/NomisKitchenHDT")));
			refreshPage = () =>
			{
				var state = DanceFix.Current;
				string where = DanceFix.PluginsFolder;
				status.Text = (state == DanceFix.State.NotInstalled
					? (Hearthstone.InstallFolder == null
						? "Hearthstone's folder was not found. Start Hearthstone once, or pick its folder under General."
						: "Not installed. Run RolcsysTavernSetup.exe again and tick \"Fix minion dancing\" to add it.")
					: (state == DanceFix.State.On ? "On" : "Off") + ", from " + DanceFix.Source + ".")
					+ (where != null ? "\nChecked: " + where : "");
				status.Foreground = state == DanceFix.State.On ? Green : state == DanceFix.State.Off ? Muted : Gold;
				sw.IsEnabled = state != DanceFix.State.NotInstalled;
			};
			refreshPage();
			return page;
		}

		private FrameworkElement UpdatesPage()
		{
			var page = Page("Updates", "New versions come from GitHub.");
			var card = Group(page, null);
			var head = new Grid { Margin = new Thickness(16, 16, 16, 16) };
			head.ColumnDefinitions.Add(new ColumnDefinition());
			head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			var info = new StackPanel();
			var title = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold };
			var sub = new TextBlock { Foreground = Muted, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
			info.Children.Add(title);
			info.Children.Add(sub);
			head.Children.Add(info);
			var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
			string answer = null;
			bool working = false;
			Button check = null, install = null;
			check = SecondaryButton("", "Check now", async () =>
			{
				check.IsEnabled = false;
				working = true;
				answer = null;
				sub.Text = "Checking GitHub...";
				// Wait for a check that is already running instead of reporting "already checking".
				while (Updater.Checking)
				{
					await System.Threading.Tasks.Task.Delay(200);
				}
				answer = await Updater.CheckAsync(install: false, userAsked: true);
				working = false;
				check.IsEnabled = true;
				refreshPage?.Invoke();
			});
			install = PrimaryButton("", "Update now", async () =>
			{
				if (!Core.Game.IsInMenu && !Program.ConfirmMidGameUpdate())
				{
					return;
				}
				install.IsEnabled = false;
				working = true;
				sub.Text = "Downloading...";
				string result = await Updater.CheckAsync(install: true, userAsked: true);
				working = false;
				install.IsEnabled = true;
				if (result != null && !result.StartsWith("restart:", StringComparison.Ordinal))
				{
					answer = result;
				}
				Program.FinishUpdate(result);
				refreshPage?.Invoke();
			});
			buttons.Children.Add(check);
			buttons.Children.Add(install);
			Grid.SetColumn(buttons, 1);
			head.Children.Add(buttons);
			card.Children.Add(head);
			Divider(card);
			Toggle(card, "Update automatically", "Installs new versions between games and restarts the app.", Settings.Instance.autoUpdate, v => Settings.Instance.autoUpdate = v);
			Toggle(card, "Also during a match", "Lets automatic updates restart the app mid-game. The boards seen so far and the last battle odds are saved and come back. \"Update now\" always works mid-game (it asks first).", Settings.Instance.autoUpdateInGame, v => Settings.Instance.autoUpdateInGame = v);
			// What's new: the newer version's notes when there is one, else this version's.
			var notesTitle = Section("What's new");
			page.Children.Add(notesTitle);
			var notesCard = Group(page, null);
			var notes = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };
			notesCard.Children.Add(notes);
			page.Children.Add(Note("\uE8A7", "Older versions are on GitHub.", "All releases", () => OpenUrl($"https://github.com/{Updater.Repository}/releases")));
			string shownNotes = null;
			refreshPage = () =>
			{
				bool available = Updater.Available != null;
				title.Text = available ? $"Version {Updater.Available} is available" : $"Bob's Grotto {BGCompanionPlugin.PluginVersion}";
				title.Foreground = available ? Gold : Text;
				if (!working)
				{
					if (available)
					{
						sub.Text = $"You have {BGCompanionPlugin.PluginVersion}.";
					}
					else if (Updater.Status.StartsWith("update check failed", StringComparison.Ordinal))
					{
						sub.Text = "Could not check: " + Updater.Status.Substring("update check failed: ".Length);
					}
					else
					{
						sub.Text = answer ?? (Updater.LastCheck == DateTime.MinValue ? "Not checked yet." : $"No update: you have the latest version ({BGCompanionPlugin.PluginVersion}).");
					}
				}
				install.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
				string text = available ? (Updater.AvailableNotes ?? Updater.NotesFor(Updater.Available)) : Updater.NotesFor(BGCompanionPlugin.PluginVersion);
				string heading = available ? $"What's new in {Updater.Available}" : $"What's new in {BGCompanionPlugin.PluginVersion}";
				if (text + heading != shownNotes)
				{
					shownNotes = text + heading;
					notesTitle.Text = heading.ToUpperInvariant();
					notes.Children.Clear();
					foreach (string line in (text ?? "Fixes and small improvements.").Split('\n').Select(l => l.Trim().TrimStart('-', '*', ' ')).Where(l => l.Length > 0))
					{
						var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
						row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
						row.ColumnDefinitions.Add(new ColumnDefinition());
						row.Children.Add(new TextBlock { Text = "•", Foreground = Gold });
						var t = new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap };
						Grid.SetColumn(t, 1);
						row.Children.Add(t);
						notes.Children.Add(row);
					}
				}
			};
			refreshPage();
			if (Updater.Available == null && Updater.LastCheck < DateTime.Now.AddMinutes(-10))
			{
				_ = Updater.CheckAsync(install: false, userAsked: false);
			}
			return page;
		}

		private FrameworkElement GeneralPage()
		{
			var s = Settings.Instance;
			var page = Page("General", null);
			var app = Group(page, "App");
			Toggle(app, "Start with Windows", "Starts quietly in the tray when you log in.", Autostart.Enabled, v => Autostart.Enabled = v);
			var hs = Group(page, "Hearthstone");
			var folder = new TextBlock { Foreground = Muted, TextWrapping = TextWrapping.Wrap };
			ActionRow(hs, "", "Hearthstone folder", null, "Change...", () =>
			{
				using var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Pick the folder that contains Hearthstone.exe" };
				if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
				{
					if (!File.Exists(Path.Combine(dlg.SelectedPath, "Hearthstone.exe")))
					{
						Notify("There is no Hearthstone.exe in that folder.");
						return;
					}
					s.hearthstoneFolder = dlg.SelectedPath;
					Settings.Save();
					Hearthstone.ForgetInstallFolder();
				}
			}, false, folder);
			// under 5 s rejoins on the game's 5 s retry; HsReconnectTool's 8-10 s waits for the 10 s one
			Slider(hs, "Reconnect: shortest block", s.reconnectMinSeconds, 1, 30, v => s.reconnectMinSeconds = v, 1, " s");
			Slider(hs, "Reconnect: longest block", s.reconnectMaxSeconds, 1, 30, v => s.reconnectMaxSeconds = v, 1, " s");
			var data = Group(page, "Data and logs");
			ActionRow(data, "", "Data folder", Settings.Folder, "Open", () => OpenFolder(Settings.Folder), false);
			ActionRow(data, "", "Settings file", "For settings that have no switch here.", "Edit", () =>
			{
				Settings.Save();
				Process.Start("notepad.exe", "\"" + Path.Combine(Settings.Folder, "BGCompanionSettings.xml") + "\"");
			}, false);
			ActionRow(data, "", "Reset settings", "Every setting back to its default.", "Reset", () =>
			{
				if (MessageBox.Show(this, "Reset all settings to their defaults?", "Bob's Grotto", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
				{
					Settings.Reset();
					Notify("Settings reset.");
				}
			}, false);
			var debug = Group(page, "Troubleshooting");
			var memStatus = new TextBlock { Foreground = Muted, TextWrapping = TextWrapping.Wrap };
			ActionRow(debug, "\uE950", "Game memory reading", "Lobby tribes, players, your rating. Write a dump during a Battlegrounds game when something is missing.", "Write dump", async () =>
			{
				// In the background: a dump can take a while, and the overlays must keep running.
				memStatus.Text = "Status: writing the dump (up to a minute)...";
				string file = await System.Threading.Tasks.Task.Run(() => Memory.Dump());
				memStatus.Text = "Status: " + Memory.Status;
				Notify("Written to " + file + ". Send this file over.");
			}, false, memStatus);
			var simStatus = new TextBlock { Foreground = Muted, TextWrapping = TextWrapping.Wrap };
			ActionRow(debug, "\uE9D9", "Battle simulator", "Downloads Node.js and Firestone's simulator the first time (about 35 MB), then checks for a newer simulator once a day. The last fights' boards are kept in the sim\\battles folder.", "Check now", async () =>
			{
				simStatus.Text = "Status: checking...";
				await System.Threading.Tasks.Task.Run(() => SimRuntime.EnsureAsync(checkForUpdate: true, force: true));
				Simulator.EnsureStarted();
				simStatus.Text = "Status: " + SimRuntime.Status + " / " + Simulator.Status;
			}, false, simStatus);
			Toggle(debug, "Detailed logging", "Writes more to the log. Only needed when sending a log for a bug.", s.debugCore, v => s.debugCore = s.debugMmr = s.debugTribes = s.debugSession = s.debugTier7 = s.debugDarkGift = s.debugDeity = v);
			refreshPage = () =>
			{
				folder.Text = Hearthstone.InstallFolder ?? "Not found yet (start Hearthstone once).";
				memStatus.Text = "Status: " + Memory.Status;
				simStatus.Text = "Status: " + SimRuntime.Status + " / " + Simulator.Status;
			};
			refreshPage();
			return page;
		}

		private FrameworkElement AboutPage()
		{
			var page = Page("About", null);
			var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
			head.Children.Add(Logo(56));
			var name = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
			name.Children.Add(new TextBlock { Text = "Bob's Grotto", FontFamily = Fonts.Title, FontSize = 26, Foreground = Gold });
			name.Children.Add(new TextBlock { Text = "Version " + BGCompanionPlugin.PluginVersion + "  ·  a Battlegrounds companion", Foreground = Muted, Margin = new Thickness(0, 4, 0, 0) });
			head.Children.Add(name);
			page.Children.Add(head);
			var links = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
			links.Children.Add(SecondaryButton("", "GitHub page", () => OpenUrl("https://github.com/" + Updater.Repository)));
			links.Children.Add(SecondaryButton("", "Report a problem", () => OpenUrl("https://github.com/" + Updater.Repository + "/issues")));
			page.Children.Add(links);
			page.Children.Add(Section("Credits"));
			foreach (var (who, what) in new[]
			{
				("RainWritesCode", "Nomi Can't Dance, the minion dancing fix (Nomi's Kitchen, MIT NON-AI)"),
				("BepInEx, HarmonyX, MonoMod, Mono.Cecil", "loading the fix into Hearthstone"),
				("Firestone (firestoneapp.com)", "the battle simulator, @firestone-hs/simulate-bgs-battle (MIT), downloaded from npm on your PC"),
				("Node.js", "runs the simulator (MIT), downloaded from nodejs.org on your PC"),
				("HearthSim", "HearthDb game enums (MIT) and HearthstoneJSON card data and art"),
				("The League of Moveable Type", "ChunkFive font (SIL Open Font License)"),
				("bgrank.fly.dev", "the public Battlegrounds leaderboard mirror")
			})
			{
				var row = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
				row.Children.Add(new TextBlock { Text = who, FontWeight = FontWeights.SemiBold });
				row.Children.Add(new TextBlock { Text = what, Foreground = Muted, TextWrapping = TextWrapping.Wrap });
				page.Children.Add(row);
			}
			page.Children.Add(new TextBlock { Text = "A fan project, not affiliated with or endorsed by Blizzard Entertainment. Hearthstone is a trademark of Blizzard Entertainment.", Foreground = Muted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) });
			return page;
		}

		// ---------- building blocks ----------

		private static StackPanel Page(string title, string subtitle)
		{
			var page = new StackPanel { MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
			page.Children.Add(new TextBlock { Text = title, FontFamily = Fonts.Title, FontSize = 26, Margin = new Thickness(0, 8, 0, 2) });
			page.Children.Add(new TextBlock { Text = subtitle ?? "", Foreground = Muted, Margin = new Thickness(0, 0, 0, 18), Visibility = subtitle == null ? Visibility.Collapsed : Visibility.Visible });
			return page;
		}

		private static TextBlock Section(string text) =>
			new TextBlock { Text = text.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Muted, Margin = new Thickness(2, 20, 0, 8) };

		/// <summary>Every card is cut like a gem: two sharp corners, two round ones.</summary>
		private static CornerRadius CardCorners => new CornerRadius(3, 14, 3, 14);

		private static StackPanel Group(StackPanel page, string title)
		{
			if (title != null)
			{
				page.Children.Add(Section(title));
			}
			var list = new StackPanel();
			page.Children.Add(new Border { Background = CardBg, BorderBrush = CardLine, BorderThickness = new Thickness(1), CornerRadius = CardCorners, Child = list, Margin = new Thickness(0, 0, 0, 4) });
			return list;
		}

		private static void Divider(StackPanel list)
		{
			list.Children.Add(new Border { Height = 1, Background = CardLine, Margin = new Thickness(16, 0, 16, 0) });
		}

		private static ToggleSwitch Toggle(StackPanel list, string title, string hint, bool value, Action<bool> set)
		{
			if (list.Children.Count > 0 && !(list.Children[list.Children.Count - 1] is Border b && b.Height == 1))
			{
				Divider(list);
			}
			var grid = new Grid { Margin = new Thickness(16, 12, 16, 12) };
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
			text.Children.Add(new TextBlock { Text = title });
			if (!string.IsNullOrEmpty(hint))
			{
				text.Children.Add(new TextBlock { Text = hint, Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
			}
			grid.Children.Add(text);
			var sw = new ToggleSwitch { IsOn = value, VerticalAlignment = VerticalAlignment.Center };
			sw.Toggled += on =>
			{
				set(on);
				Settings.Save();
			};
			Grid.SetColumn(sw, 1);
			grid.Children.Add(sw);
			grid.Background = Brushes.Transparent;
			grid.Cursor = Cursors.Hand;
			grid.MouseLeftButtonUp += (s, e) =>
			{
				if (!(e.OriginalSource is DependencyObject d && IsInside(d, sw)) && sw.IsEnabled)
				{
					sw.IsOn = !sw.IsOn;
				}
			};
			list.Children.Add(grid);
			return sw;
		}

		private static bool IsInside(DependencyObject d, DependencyObject parent)
		{
			while (d != null)
			{
				if (d == parent)
				{
					return true;
				}
				d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
			}
			return false;
		}

		private static void Slider(StackPanel list, string title, double value, double min, double max, Action<double> set, double step = 0.1, string unit = "x")
		{
			string Show(double v) => v.ToString(step < 1 ? "0.0" : "0") + unit;
			if (list.Children.Count > 0)
			{
				Divider(list);
			}
			var grid = new Grid { Margin = new Thickness(16, 12, 16, 12) };
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
			grid.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center });
			var label = new TextBlock { Text = Show(value), Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
			var slider = new System.Windows.Controls.Slider { Minimum = min, Maximum = max, Value = value, SmallChange = step, LargeChange = step * 2, TickFrequency = step, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, Foreground = Gold };
			slider.ValueChanged += (s, e) =>
			{
				set(e.NewValue);
				label.Text = Show(e.NewValue);
				Settings.Save();
			};
			Grid.SetColumn(slider, 1);
			Grid.SetColumn(label, 2);
			grid.Children.Add(slider);
			grid.Children.Add(label);
			list.Children.Add(grid);
		}

		private static void ActionRow(StackPanel list, string icon, string title, string hint, string button, Action click, bool primary, TextBlock extra = null)
		{
			if (list.Children.Count > 0)
			{
				Divider(list);
			}
			var grid = new Grid { Margin = new Thickness(16, 12, 16, 12) };
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			grid.Children.Add(new TextBlock { Text = icon, FontFamily = Icons, FontSize = 18, Foreground = Gold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
			var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
			text.Children.Add(new TextBlock { Text = title });
			if (!string.IsNullOrEmpty(hint))
			{
				text.Children.Add(new TextBlock { Text = hint, Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
			}
			if (extra != null)
			{
				extra.FontSize = 12;
				extra.Margin = new Thickness(0, 2, 0, 0);
				text.Children.Add(extra);
			}
			Grid.SetColumn(text, 1);
			grid.Children.Add(text);
			var btn = primary ? PrimaryButton(null, button, click) : SecondaryButton(null, button, click);
			btn.Margin = new Thickness(12, 0, 0, 0);
			Grid.SetColumn(btn, 2);
			grid.Children.Add(btn);
			list.Children.Add(grid);
		}

		private static Border Note(string icon, string text, string link = null, Action click = null)
		{
			var panel = new DockPanel();
			var glyph = new TextBlock { Text = icon, FontFamily = Icons, FontSize = 16, Foreground = Gold, Margin = new Thickness(0, 1, 12, 0) };
			DockPanel.SetDock(glyph, Dock.Left);
			panel.Children.Add(glyph);
			if (link != null)
			{
				var b = SecondaryButton(null, link, click);
				b.Margin = new Thickness(12, 0, 0, 0);
				DockPanel.SetDock(b, Dock.Right);
				panel.Children.Add(b);
			}
			panel.Children.Add(new TextBlock { Text = text, Foreground = Muted, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
			return new Border { Child = panel, Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 10, 0, 0), CornerRadius = CardCorners, BorderBrush = CardLine, BorderThickness = new Thickness(1), Background = CardBg };
		}

		private class Status
		{
			public Border Card;
			public TextBlock Value;
			public TextBlock Detail;

			public void Set(string value, Brush brush, string detail)
			{
				Value.Text = value;
				Value.Foreground = brush;
				Detail.Text = detail ?? "";
			}
		}

		private static Status StatusCard(string icon, string title)
		{
			var s = new Status();
			var panel = new StackPanel();
			var top = new StackPanel { Orientation = Orientation.Horizontal };
			top.Children.Add(new TextBlock { Text = icon, FontFamily = Icons, FontSize = 14, Foreground = Gold, Margin = new Thickness(0, 1, 8, 0) });
			top.Children.Add(new TextBlock { Text = title.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Muted });
			panel.Children.Add(top);
			s.Value = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 4), TextTrimming = TextTrimming.CharacterEllipsis };
			s.Detail = new TextBlock { Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap };
			panel.Children.Add(s.Value);
			panel.Children.Add(s.Detail);
			s.Card = new Border { Background = CardBg, BorderBrush = CardLine, BorderThickness = new Thickness(1), CornerRadius = CardCorners, Padding = new Thickness(16, 14, 16, 16), Margin = new Thickness(6), MinHeight = 118, Child = panel };
			return s;
		}

		private static Button PrimaryButton(string icon, string text, Action click) => MakeButton(icon, text, click, Gold, Theme.OnAccent, Theme.AccentHover);

		private static Button SecondaryButton(string icon, string text, Action click) => MakeButton(icon, text, click, Theme.WinButton, Text, Hover);

		private static Button MakeButton(string icon, string text, Action click, Brush bg, Brush fg, Brush hover)
		{
			var label = new StackPanel { Orientation = Orientation.Horizontal };
			if (icon != null)
			{
				label.Children.Add(new TextBlock { Text = icon, FontFamily = Icons, FontSize = 14, Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center });
			}
			label.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold });
			var border = new FrameworkElementFactory(typeof(Border));
			border.Name = "bd";
			// The colours are set on the button (not in the template): a brush put into a template gets locked,
			// and the theme's brushes must stay changeable.
			border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
			border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
			border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
			border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
			border.SetValue(Border.PaddingProperty, new Thickness(14, 8, 14, 8));
			var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
			presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
			border.AppendChild(presenter);
			var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
			var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
			disabled.Setters.Add(new Setter(OpacityProperty, 0.5));
			template.Triggers.Add(disabled);
			var button = new Button { Content = label, Template = template, Background = bg, Foreground = fg, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 8, 8), FontFamily = Ui, FontSize = 13 };
			button.MouseEnter += delegate { button.Background = hover; };
			button.MouseLeave += delegate { button.Background = bg; };
			button.Click += delegate { click?.Invoke(); };
			return button;
		}

		private static Border Chip(string text, bool on, Action<bool> set)
		{
			var chip = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 8), BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
			var label = new TextBlock { Text = text };
			chip.Child = label;
			void Paint()
			{
				chip.Background = on ? GoldSoft : CardBg;
				chip.BorderBrush = on ? Gold : CardLine;
				label.Foreground = on ? Gold : Text;
			}
			Paint();
			chip.MouseLeftButtonUp += delegate
			{
				on = !on;
				set(on);
				Paint();
			};
			return chip;
		}

		private void AddNav(Panel nav, string name, string icon)
		{
			var row = new StackPanel { Orientation = Orientation.Horizontal };
			row.Children.Add(new TextBlock { Text = icon, FontFamily = Icons, FontSize = 16, Width = 22, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
			row.Children.Add(new TextBlock { Text = name, Margin = new Thickness(10, 0, 0, 0), Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
			var item = new Border { Child = row, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 2), Background = Brushes.Transparent, Cursor = Cursors.Hand };
			item.MouseEnter += delegate
			{
				if (current != name)
				{
					item.Background = Hover;
				}
			};
			item.MouseLeave += delegate
			{
				if (current != name)
				{
					item.Background = Brushes.Transparent;
				}
			};
			item.MouseLeftButtonUp += delegate { Navigate(name); };
			navItems[name] = item;
			nav.Children.Add(item);
		}

		private static Button CaptionButton(string glyph, Action click, bool close)
		{
			var b = MakeButton(null, "", click, Brushes.Transparent, Text, close ? Br("#FFC42B1C") : Hover);
			b.Content = new TextBlock { Text = glyph, FontFamily = Icons, FontSize = 10 };
			b.Width = 46;
			b.Height = 34;
			b.Margin = new Thickness(0);
			WindowChrome.SetIsHitTestVisibleInChrome(b, true);
			return b;
		}

		/// <summary>The app's logo; app.ico holds a plainer picture for small sizes (drawn in src/Resources/logo.svg and logo-small.svg).</summary>
		internal static ImageSource LogoImage(double size)
		{
			var frames = System.Windows.Media.Imaging.BitmapDecoder.Create(new Uri("pack://application:,,,/RolcsysTavern;component/app.ico"),
				System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames.OrderBy(f => f.PixelWidth).ToList();
			return frames.FirstOrDefault(f => f.PixelWidth >= size * 1.25) ?? frames.Last();
		}


		private static FrameworkElement Logo(double size)
		{
			var image = new Image { Source = LogoImage(size), Width = size, Height = size };
			RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
			return image;
		}

		private static string TribeName(string key)
		{
			return TribesStrip.Tribes.TryGetValue(key, out var t) ? t.Label : key.Substring(0, 1) + key.Substring(1).ToLowerInvariant();
		}

		private void Notify(string text) => MessageBox.Show(this, text, "Bob's Grotto", MessageBoxButton.OK, MessageBoxImage.Information);

		private static void OpenFolder(string path)
		{
			Directory.CreateDirectory(path);
			Process.Start("explorer.exe", "\"" + path + "\"");
		}

		private static void OpenUrl(string url)
		{
			try
			{
				Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
			}
			catch
			{
			}
		}

		private static Brush Br(string hex)
		{
			var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
			b.Freeze();
			return b;
		}

	}

	/// <summary>A Windows 11 style on/off switch.</summary>
	public class ToggleSwitch : Border
	{
		private static readonly Brush On = BGCompanion.Theme.Gold;
		private static readonly Brush Off = new SolidColorBrush(Color.FromRgb(58, 63, 69));
		private readonly Border knob;
		private readonly TranslateTransform move = new TranslateTransform();
		private bool isOn;

		public event Action<bool> Toggled;

		public ToggleSwitch()
		{
			Width = 44;
			Height = 22;
			CornerRadius = new CornerRadius(11);
			Cursor = Cursors.Hand;
			knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4, 0, 0, 0), RenderTransform = move };
			Child = knob;
			Paint(false);
			MouseLeftButtonUp += (s, e) =>
			{
				if (IsEnabled)
				{
					IsOn = !IsOn;
					e.Handled = true;
				}
			};
			IsEnabledChanged += delegate { Opacity = IsEnabled ? 1.0 : 0.4; };
		}

		public bool IsOn
		{
			get => isOn;
			set
			{
				if (value == isOn)
				{
					return;
				}
				isOn = value;
				Paint(true);
				Toggled?.Invoke(value);
			}
		}

		/// <summary>Sets the state without raising Toggled.</summary>
		public void Show(bool on)
		{
			isOn = on;
			Paint(false);
		}

		private void Paint(bool animate)
		{
			Background = isOn ? On : Off;
			knob.Background = isOn ? BGCompanion.Theme.OnAccent : Brushes.White;
			double to = isOn ? 22 : 0;
			if (animate)
			{
				move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(120)) { EasingFunction = new QuadraticEase() });
			}
			else
			{
				move.BeginAnimation(TranslateTransform.XProperty, null);
				move.X = to;
			}
		}
	}
}
