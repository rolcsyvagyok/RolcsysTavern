using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>
/// Remembers each opponent's board from the last time you fought them, and shows it when you hover
/// their portrait on the leaderboard (left side of the screen).
/// </summary>
public class OpponentBoardsModule : Module
{
	public class Snapshot
	{
		public string HeroId;

		public int PlayerId;

		public int Turn;

		public List<BoardMinion> Board = new List<BoardMinion>();

		public List<Trinket> Trinkets = new List<Trinket>();

		public int Tier;

		public int Health;

		public DateTime Seen;

		/// <summary>Read the moment it came in: a bigger board after that only means minions summoned in the fight.</summary>
		public bool Complete;
	}

	/// <summary>Last board seen per opponent, keyed by their PLAYER_ID (and hero card id as a fallback).</summary>
	public static readonly Dictionary<int, Snapshot> ByPlayer = new Dictionary<int, Snapshot>();

	private static readonly Dictionary<string, Snapshot> ByHero = new Dictionary<string, Snapshot>();

	private static bool wasCombat;

	private static DateTime combatStart;

	private static Snapshot currentFight;

	private DateTime gameStart;

	private FrameworkElement panel;

	private int shownFor = -1;

	private int shownSignature;

	private const string EditName = "Opponent boards";

	private bool mouseDown;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	public override string Name => "Opponent boards";

	public override ModuleLog Log => BGCompanion.Log.Tier7;

	/// <summary>Always on: the stats page needs the boards too. The setting only hides the hover panel.</summary>
	public override bool EnabledInSettings => true;

	protected override void OnStart()
	{
	}

	protected override void OnStop()
	{
		RemovePanel();
	}

	protected override void OnHide()
	{
		RemovePanel();
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		if (!game.IsBattlegroundsMatch || game.IsInMenu)
		{
			RemovePanel();
			return;
		}
		if (game.StartTime != gameStart)
		{
			gameStart = game.StartTime;
			ByPlayer.Clear();
			ByHero.Clear();
			wasCombat = false;
			MatchState.RestoreBoards(gameStart, ByPlayer, ByHero);
		}
		Track();
		if (Settings.Instance.showOpponentBoards && !OverlayLayout.FriendsListOpen)
		{
			Hover();
		}
		else
		{
			RemovePanel();
		}
	}

	/// <summary>
	/// Duos: called by the log reader when the game names a new fighter. The second enemy's board is complete then and
	/// nothing has attacked yet, so it is kept as it is.
	/// </summary>
	internal static void OnFighterChanged()
	{
		if (!wasCombat || currentFight == null || currentFight.PlayerId <= 0 || !Core.Game.IsBattlegroundsDuosMatch || RolcsysBGHelper.Game.GameTracker.CatchingUp)
		{
			return;
		}
		try
		{
			int pid = Tier7Data.OpponentPlayerId();
			if (pid <= 0 || pid == currentFight.PlayerId)
			{
				return;
			}
			var board = Tier7Data.ReadOpponentBoard();
			if (board.Count > 0)
			{
				// Track fills in the hero and files it on the next tick.
				currentFight = new Snapshot { PlayerId = pid, Turn = Core.Game.GetTurnNumber(), Seen = DateTime.Now, Board = board, Complete = true };
			}
		}
		catch (Exception ex)
		{
			BGCompanion.Log.Tier7.Debug("second enemy board not read: " + ex.Message);
		}
	}

	private void Track()
	{
		// While old log lines are being re-read the table changes faster than a fight: boards seen then are not reliable.
		if (RolcsysBGHelper.Game.GameTracker.CatchingUp)
		{
			wasCombat = false;
			currentFight = null;
			return;
		}
		bool combat = Tier7Data.InCombat();
		if (combat && !wasCombat)
		{
			combatStart = DateTime.Now;
			currentFight = new Snapshot { Turn = Core.Game.GetTurnNumber(), Seen = DateTime.Now };
		}
		if (combat && currentFight != null)
		{
			Entity hero = Tier7Data.OpponentHero();
			int heroPid = hero == null ? 0 : TileLabels.Tag(hero, "PLAYER_ID");
			// Duos: when the first opponent's board is beaten, their teammate's board comes in. That is another
			// player: start a new snapshot instead of filing the first board under the second player.
			if (heroPid > 0 && currentFight.PlayerId > 0 && heroPid != currentFight.PlayerId)
			{
				combatStart = DateTime.Now;
				currentFight = new Snapshot { Turn = Core.Game.GetTurnNumber(), Seen = DateTime.Now };
			}
			if (hero != null)
			{
				currentFight.HeroId = hero.CardId;
				currentFight.PlayerId = heroPid;
				currentFight.Tier = hero.GetTag(HearthDb.Enums.GameTag.PLAYER_TECH_LEVEL);
				currentFight.Health = hero.GetTag(HearthDb.Enums.GameTag.HEALTH) + hero.GetTag(HearthDb.Enums.GameTag.ARMOR) - hero.GetTag(HearthDb.Enums.GameTag.DAMAGE);
			}
			// The board is complete a moment after combat starts; keep the biggest version from the first 3 seconds.
			var board = Tier7Data.ReadOpponentBoard();
			if (board.Count > 0 && (currentFight.Board.Count == 0 || (!currentFight.Complete && board.Count > currentFight.Board.Count && (DateTime.Now - combatStart).TotalSeconds < 3.0)))
			{
				currentFight.Board = board;
			}
			if (currentFight.Trinkets.Count == 0)
			{
				currentFight.Trinkets = Tier7Data.ReadOpponentTrinkets() ?? new List<Trinket>();
			}
			if (currentFight.PlayerId > 0 && currentFight.Board.Count > 0)
			{
				ByPlayer[currentFight.PlayerId] = currentFight;
			}
			if (!string.IsNullOrEmpty(currentFight.HeroId) && currentFight.Board.Count > 0)
			{
				ByHero[currentFight.HeroId] = currentFight;
			}
		}
		if (!combat && wasCombat && currentFight != null && currentFight.Board.Count > 0)
		{
			Log.Debug($"remembered board of player {currentFight.PlayerId} ({Tier7Data.HeroName(currentFight.HeroId) ?? currentFight.HeroId}), turn {currentFight.Turn}: {currentFight.Board.Count} minions");
		}
		wasCombat = combat;
	}

	/// <summary>The opponent whose leaderboard portrait is under the mouse, or null.</summary>
	private static Snapshot SnapFor(Entity hero, int pid)
	{
		ByPlayer.TryGetValue(pid, out var snap);
		if (snap == null && !string.IsNullOrEmpty(hero.CardId))
		{
			ByHero.TryGetValue(hero.CardId, out snap);
		}
		return snap;
	}

	private static Entity HeroUnderCursor()
	{
		var window = Core.OverlayWindow;
		if (window == null || !Hearthstone.GetCursorPos(out var p))
		{
			return null;
		}
		Point pt;
		try
		{
			pt = Core.OverlayCanvas.PointFromScreen(new Point(p.X, p.Y));
		}
		catch
		{
			return null;
		}
		double width = window.ViewWidth;
		double height = window.ViewHeight;
		if (width <= 0 || height <= 0 || pt.X < 0 || pt.Y < 0 || pt.X > width * 0.3)
		{
			return null;
		}
		bool duos = Core.Game.IsBattlegroundsDuosMatch;
		double screenRatio = 4.0 / 3.0 / (width / height);
		double tile = duos ? height * 0.69 * 0.863 / 8.0 : height * 0.69 / 8.0;
		double duosSpacing = height * 0.69 * 0.137 / 3.0;
		var heroes = TileLabels.LeaderboardHeroes();
		int perPlace = duos ? 2 : 1;
		foreach (var group in heroes.GroupBy(GameTracker.ScreenPlace))
		{
			var ordered = group.OrderByDescending(h => duos ? TileLabels.TagById(h, 2975) : 0).ThenBy(h => TileLabels.Tag(h, "PLAYER_ID")).ToList();
			if (Settings.Instance.duosSwapTeammates)
			{
				ordered.Reverse();
			}
			for (int i = 0; i < ordered.Count && i < perPlace; i++)
			{
				int slot = (group.Key - 1) * perPlace + i;
				double top = duos ? height * 0.15 + tile * slot + duosSpacing * (slot / 2) : height * 0.15 + tile * slot;
				double left = width * screenRatio * Settings.Instance.leaderboardColumnX + width * (1.0 - screenRatio) / 2.0;
				// The portrait is a bit wider than tall; the current opponent's tile sticks out a little more.
				if (pt.X >= left && pt.X <= left + tile * 1.35 && pt.Y >= top && pt.Y <= top + tile)
				{
					return ordered[i];
				}
			}
		}
		return null;
	}

	private void Hover()
	{
		if (EditMode.Preview(EditName))
		{
			ShowSample();
			return;
		}
		Entity hero = HeroUnderCursor();
		int myId = Core.Game.Player.Id;
		int pid = hero == null ? -1 : TileLabels.Tag(hero, "PLAYER_ID");
		if (hero == null || pid == myId || pid <= 0)
		{
			RemovePanel();
			return;
		}
		// Duos: show the whole team, the hovered player first.
		var players = new List<(Entity, int, Snapshot)> { (hero, pid, SnapFor(hero, pid)) };
		if (Core.Game.IsBattlegroundsDuosMatch)
		{
			int place = TileLabels.Tag(hero, "PLAYER_LEADERBOARD_PLACE");
			var mate = TileLabels.LeaderboardHeroes().FirstOrDefault(x => TileLabels.Tag(x, "PLAYER_LEADERBOARD_PLACE") == place && TileLabels.Tag(x, "PLAYER_ID") != pid);
			int matePid = mate == null ? 0 : TileLabels.Tag(mate, "PLAYER_ID");
			if (mate != null && matePid > 0 && matePid != myId)
			{
				players.Add((mate, matePid, SnapFor(mate, matePid)));
			}
		}
		int signature = players.Aggregate(17, (acc, x) => acc * 31 + x.Item2 * 7 + (x.Item3 == null ? 0 : x.Item3.Seen.GetHashCode() ^ x.Item3.Board.Count));
		if (panel != null && shownFor == pid && shownSignature == signature)
		{
			return;
		}
		RemovePanel();
		shownFor = pid;
		shownSignature = signature;
		panel = Build(players);
		AddPanel(false);
	}

	/// <summary>While moving overlays: a stand-in panel to drag (and scroll to resize).</summary>
	private void ShowSample()
	{
		if (panel != null && shownFor == -2)
		{
			if (!mouseDown)
			{
				PlacePanel();
			}
			return;
		}
		RemovePanel();
		shownFor = -2;
		double scale = Math.Max(0.6, Math.Min(2.0, Settings.Instance.opponentBoardScale));
		var body = new StackPanel { Margin = new Thickness(10, 6, 10, 8) };
		body.Children.Add(Theme.Label("Hover an opponent on the leaderboard to see their board here.", 13.0, Theme.Muted));
		body.Children.Add(Theme.Label("Drag to move, scroll to resize.", 12.0, Theme.Muted));
		var frame = Theme.Frame("Opponent board", body, out _);
		frame.LayoutTransform = new ScaleTransform(scale, scale);
		frame.Width = 420;
		panel = frame;
		AddPanel(true);
	}

	private void AddPanel(bool editable)
	{
		var canvas = Core.OverlayCanvas;
		canvas.Children.Add(panel);
		Panel.SetZIndex(panel, 5000);
		panel.IsHitTestVisible = editable;
		Hearthstone_Deck_Tracker.Utility.Extensions.OverlayExtensions.SetIsOverlayHitTestVisible(panel, editable);
		if (editable)
		{
			panel.MouseLeftButtonDown += OnDown;
			panel.MouseMove += OnMove;
			panel.MouseLeftButtonUp += OnUp;
			panel.PreviewMouseWheel += OnWheel;
			EditMode.Register(panel, EditName);
		}
		PlacePanel();
	}

	private void PlacePanel()
	{
		panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		double w = Core.OverlayWindow.ViewWidth;
		double h = Core.OverlayWindow.ViewHeight;
		double pw = panel.DesiredSize.Width;
		double ph = panel.DesiredSize.Height;
		double left;
		double top;
		if (Settings.Instance.opponentBoardX >= 0.0)
		{
			left = Settings.Instance.opponentBoardX * w;
			top = Settings.Instance.opponentBoardY * h;
		}
		else
		{
			// A band across the top of the screen, centred (the game shows its own card by the leaderboard).
			left = (w - pw) / 2.0;
			top = 0.0;
		}
		left = Math.Max(0.0, Math.Min(w - pw, left));
		top = Math.Max(0.0, Math.Min(h - ph - 8.0, top));
		Canvas.SetLeft(panel, left);
		Canvas.SetTop(panel, top);
		Bounds = new Rect(left, top, pw, ph);
	}

	/// <summary>Where the board band is while it shows (empty otherwise): the battle odds move out of its way.</summary>
	public static Rect Bounds { get; private set; } = Rect.Empty;

	private void OnDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
	{
		if (Settings.Instance.editOverlays && panel != null)
		{
			mouseDown = true;
			dragging = false;
			downMouse = e.GetPosition(Core.OverlayCanvas);
			downPos = new Point(Canvas.GetLeft(panel), Canvas.GetTop(panel));
			panel.CaptureMouse();
			e.Handled = true;
		}
	}

	private void OnMove(object sender, System.Windows.Input.MouseEventArgs e)
	{
		if (!mouseDown || panel == null)
		{
			return;
		}
		if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed)
		{
			OnUp(sender, null);
			return;
		}
		Point p = e.GetPosition(Core.OverlayCanvas);
		if (dragging || Math.Abs(p.X - downMouse.X) + Math.Abs(p.Y - downMouse.Y) >= 4.0)
		{
			dragging = true;
			double w = Core.OverlayWindow.ViewWidth;
			double h = Core.OverlayWindow.ViewHeight;
			Point snapped = EditMode.Snap(panel, downPos.X + p.X - downMouse.X, downPos.Y + p.Y - downMouse.Y, Canvas.GetLeft(panel), Canvas.GetTop(panel));
			double left = Math.Max(0.0, Math.Min(w - panel.ActualWidth, snapped.X));
			double top = Math.Max(0.0, Math.Min(h - panel.ActualHeight, snapped.Y));
			Canvas.SetLeft(panel, left);
			Canvas.SetTop(panel, top);
			Settings.Instance.opponentBoardX = left / w;
			Settings.Instance.opponentBoardY = top / h;
		}
	}

	private void OnUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
	{
		if (!mouseDown)
		{
			return;
		}
		mouseDown = false;
		panel?.ReleaseMouseCapture();
		if (dragging)
		{
			Settings.Save();
		}
	}

	private void OnWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
	{
		if (Settings.Instance.editOverlays && panel != null)
		{
			double now = Settings.Instance.opponentBoardScale;
			double val = EditMode.SnapScale(panel, now, now + (e.Delta > 0 ? 0.1 : -0.1));
			Settings.Instance.opponentBoardScale = Math.Round(Math.Max(0.6, Math.Min(2.0, val)), 3);
			Settings.Save();
			shownFor = -1;
			e.Handled = true;
		}
	}

	/// <summary>
	/// The hovered player's last seen board, drawn like the game (and HDT): full-size minions with their keywords,
	/// the hero with tavern tier and health, how long ago it was seen, and trinkets.
	/// </summary>
	private static readonly Brush Readable = Theme.Frozen(Color.FromRgb(214, 218, 222));

	/// <summary>
	/// The hovered player's board (in Duos the whole team, one row each) in a band across the top of the screen,
	/// like HDT/Firestone: the game shows its own player card next to the leaderboard, so the top is free.
	/// </summary>
	private static FrameworkElement Build(List<(Entity Hero, int Pid, Snapshot Snap)> players)
	{
		double scale = Math.Max(0.6, Math.Min(2.0, Settings.Instance.opponentBoardScale));
		double h = Core.OverlayWindow.ViewHeight;
		double minionWidth = Math.Max(52.0, h * (players.Count > 1 ? 0.064 : 0.075));
		var rows = new StackPanel { Margin = new Thickness(14, 8, 14, 10) };
		for (int i = 0; i < players.Count; i++)
		{
			if (i > 0)
			{
				rows.Children.Add(new Border { Height = 1, Background = Theme.GoldLine, Margin = new Thickness(0, 6, 0, 6) });
			}
			rows.Children.Add(BandRow(players[i].Hero, players[i].Pid, players[i].Snap, minionWidth));
		}
		// A little see-through so the game shows behind it; follows the Panel opacity setting (Look page).
		double opacity = Math.Max(0.4, Math.Min(1.0, Settings.Instance.panelOpacity)) * 0.85;
		var fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
		fade.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(255 * opacity), 16, 18, 21), 0.0));
		fade.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(240 * opacity), 22, 24, 28), 1.0));
		return new Border
		{
			Child = rows,
			Background = fade,
			BorderBrush = Theme.Outline,
			BorderThickness = new Thickness(1.5, 0, 1.5, 1.5),
			CornerRadius = new CornerRadius(0, 0, 12, 12),
			Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 20, ShadowDepth = 3, Direction = 270, Opacity = 0.8 },
			LayoutTransform = new ScaleTransform(scale, scale),
			IsHitTestVisible = false
		};
	}

	/// <summary>One player: a compact label on the left (who, hero, MMR, when seen, tier and health), the board on the right.</summary>
	private static FrameworkElement BandRow(Entity hero, int pid, Snapshot snap, double minionWidth)
	{
		var (name, mmr) = LobbyInfo.Player(pid) ?? (null, 0);
		string heroName = Tier7Data.HeroName(hero.CardId) ?? hero.Name;
		// Same size every time (a full board's worth), whatever the board, so the band never jumps around.
		var grid = new Grid { Height = Math.Round(MinionView.HeightFor(minionWidth) + 6), Width = 210 + Math.Round(7 * minionWidth * 1.08) };
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
		var top = new StackPanel { Orientation = Orientation.Horizontal };
		top.Children.Add(new Ellipse { Width = 34, Height = 34, Fill = DeityIcon.ArtBrush(hero.CardId) ?? (Brush)Theme.Muted, Stroke = Theme.Gold, StrokeThickness = 1.5, Margin = new Thickness(0, 0, 8, 0) });
		var title = Theme.CenteredText(name ?? heroName, Theme.TitleFont, 18.0, Brushes.White, outline: true);
		((FrameworkElement)title).HorizontalAlignment = HorizontalAlignment.Left;
		((FrameworkElement)title).VerticalAlignment = VerticalAlignment.Center;
		top.Children.Add(title);
		label.Children.Add(top);
		string line2 = (name != null ? heroName : "") + (mmr > 0 ? (name != null ? " · " : "") + $"{mmr:N0} MMR" : "");
		if (line2.Length > 0)
		{
			label.Children.Add(new TextBlock { Text = line2, Foreground = Readable, FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
		}
		int tier = snap?.Tier > 0 ? snap.Tier : hero.GetTag(HearthDb.Enums.GameTag.PLAYER_TECH_LEVEL);
		int health = hero.GetTag(HearthDb.Enums.GameTag.HEALTH) + hero.GetTag(HearthDb.Enums.GameTag.ARMOR) - hero.GetTag(HearthDb.Enums.GameTag.DAMAGE);
		string when = "";
		if (snap != null && snap.Board.Count > 0)
		{
			int ago = Core.Game.GetTurnNumber() - snap.Turn;
			when = ago <= 0 ? "seen this turn" : ago == 1 ? "seen last turn" : $"seen {ago} turns ago";
		}
		string line3 = string.Join(" · ", new[] { tier > 0 ? $"Tier {tier}" : null, health > 0 ? $"{health} health" : null, when.Length > 0 ? when : null }.Where(x => x != null));
		if (line3.Length > 0)
		{
			label.Children.Add(new TextBlock { Text = line3, Foreground = Theme.Gold, FontSize = 12.5, Margin = new Thickness(0, 2, 0, 0) });
		}
		if (snap != null && snap.Trinkets.Count > 0)
		{
			label.Children.Add(new TextBlock { Text = string.Join(", ", snap.Trinkets.Select(t => t.Name)), Foreground = Readable, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
		}
		grid.Children.Add(label);
		FrameworkElement boardView;
		if (snap == null || snap.Board.Count == 0)
		{
			boardView = new TextBlock { Text = "Not fought yet", Foreground = Readable, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
		}
		else
		{
			var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
			foreach (var m in snap.Board)
			{
				var minion = MinionView.Create(m, minionWidth);
				minion.Margin = new Thickness(minionWidth * 0.04, 0, minionWidth * 0.04, 0);
				row.Children.Add(minion);
			}
			boardView = row;
		}
		Grid.SetColumn(boardView, 1);
		grid.Children.Add(boardView);
		return grid;
	}

	private static FrameworkElement Section(Entity hero, int pid, Snapshot snap, double minionWidth)
	{
		var (name, mmr) = LobbyInfo.Player(pid) ?? (null, 0);
		string heroName = Tier7Data.HeroName(hero.CardId) ?? hero.Name;
		var body = new StackPanel();

		// Header: hero art, player, tier and health.
		var header = new Grid();
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		header.ColumnDefinitions.Add(new ColumnDefinition());
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		var portrait = new Ellipse
		{
			Width = 52,
			Height = 52,
			Fill = DeityIcon.ArtBrush(hero.CardId) ?? (Brush)Theme.Muted,
			Stroke = Theme.Gold,
			StrokeThickness = 2
		};
		header.Children.Add(portrait);
		var who = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
		var title = Theme.CenteredText(name ?? heroName, Theme.TitleFont, 22.0, Brushes.White, outline: true);
		((FrameworkElement)title).HorizontalAlignment = HorizontalAlignment.Left;
		who.Children.Add(title);
		string sub = (name != null ? heroName : "") + (mmr > 0 ? (name != null ? "  ·  " : "") + $"{mmr:N0} MMR" : "");
		if (snap != null && snap.Board.Count > 0)
		{
			int ago = Core.Game.GetTurnNumber() - snap.Turn;
			string when = ago <= 0 ? "this turn" : ago == 1 ? "last turn" : $"{ago} turns ago";
			sub += (sub.Length > 0 ? "  ·  " : "") + $"seen turn {snap.Turn} ({when})";
		}
		if (sub.Length > 0)
		{
			who.Children.Add(new TextBlock { Text = sub, Foreground = Readable, FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 3, 0, 0) });
		}
		Grid.SetColumn(who, 1);
		header.Children.Add(who);
		int tier = snap?.Tier > 0 ? snap.Tier : hero.GetTag(HearthDb.Enums.GameTag.PLAYER_TECH_LEVEL);
		var stats = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		if (tier > 0 && RolcsysBGHelper.App.Art.Get($"tier-{tier}.png") is ImageSource tierIcon)
		{
			stats.Children.Add(new Image { Source = tierIcon, Width = 40, Height = 40, Margin = new Thickness(0, 0, 8, 0) });
		}
		int health = hero.GetTag(HearthDb.Enums.GameTag.HEALTH) + hero.GetTag(HearthDb.Enums.GameTag.ARMOR) - hero.GetTag(HearthDb.Enums.GameTag.DAMAGE);
		if (health > 0)
		{
			var hp = new Grid { Width = 40, Height = 40 };
			hp.Children.Add(new Ellipse { Fill = new RadialGradientBrush(Color.FromRgb(230, 70, 60), Color.FromRgb(140, 20, 20)), Stroke = Brushes.Black, StrokeThickness = 1.5 });
			hp.Children.Add(Theme.CenteredText(health.ToString(), Theme.TitleFont, 17.0, Brushes.White, outline: true));
			stats.Children.Add(hp);
		}
		Grid.SetColumn(stats, 2);
		header.Children.Add(stats);
		body.Children.Add(header);

		if (snap == null || snap.Board.Count == 0)
		{
			body.Children.Add(new TextBlock
			{
				Text = "You have not fought this player yet.",
				Foreground = Readable,
				FontSize = 15,
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0, 14, 0, 4)
			});
		}
		else
		{
			// One row of full-size minions, left to right as on their board.
			var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
			foreach (var m in snap.Board)
			{
				var minion = MinionView.Create(m, minionWidth);
				minion.Margin = new Thickness(minionWidth * 0.02, 0, minionWidth * 0.02, 0);
				row.Children.Add(minion);
			}
			body.Children.Add(row);
			var extras = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
			foreach (var t in snap.Trinkets)
			{
				extras.Children.Add(Chip(t.CardId, "Trinket: " + t.Name));
			}
			foreach (var g in snap.Board.SelectMany(m => m.Gifts ?? new List<DarkGift>()).GroupBy(g => g.Name))
			{
				extras.Children.Add(Chip(null, "Dark Gift: " + g.Key + (g.Count() > 1 ? $" x{g.Count()}" : "")));
			}
			if (extras.Children.Count > 0)
			{
				body.Children.Add(extras);
			}
		}
		return body;
	}

	private static FrameworkElement Chip(string cardId, string text)
	{
		var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 2, 6, 2) };
		if (cardId != null && DeityIcon.ArtBrush(cardId) is Brush art)
		{
			p.Children.Add(new Ellipse { Width = 26, Height = 26, Fill = art, Stroke = Theme.GoldLine, StrokeThickness = 1, Margin = new Thickness(0, 0, 6, 0) });
		}
		p.Children.Add(new TextBlock { Text = text, Foreground = Brushes.White, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
		return new Border { Child = p, Background = Theme.Frozen(Color.FromArgb(150, 0, 0, 0)), CornerRadius = new CornerRadius(14), Padding = new Thickness(4, 2, 8, 2), Margin = new Thickness(4) };
	}

	private void RemovePanel()
	{
		if (panel != null)
		{
			EditMode.Unregister(panel);
			Core.OverlayCanvas?.Children.Remove(panel);
			panel = null;
		}
		Bounds = Rect.Empty;
		shownFor = -1;
	}
}
