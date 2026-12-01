using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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

		public DateTime Seen;
	}

	/// <summary>Last board seen per opponent, keyed by their PLAYER_ID (and hero card id as a fallback).</summary>
	public static readonly Dictionary<int, Snapshot> ByPlayer = new Dictionary<int, Snapshot>();

	private static readonly Dictionary<string, Snapshot> ByHero = new Dictionary<string, Snapshot>();

	private bool wasCombat;

	private DateTime combatStart;

	private Snapshot currentFight;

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

	public override bool EnabledInSettings => Settings.Instance.showOpponentBoards;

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
		}
		Track();
		Hover();
	}

	private void Track()
	{
		bool combat = Tier7Data.InCombat();
		if (combat && !wasCombat)
		{
			combatStart = DateTime.Now;
			currentFight = new Snapshot { Turn = Core.Game.GetTurnNumber(), Seen = DateTime.Now };
		}
		if (combat && currentFight != null)
		{
			Entity hero = Tier7Data.OpponentHero();
			if (hero != null)
			{
				currentFight.HeroId = hero.CardId;
				currentFight.PlayerId = TileLabels.Tag(hero, "PLAYER_ID");
			}
			// The board is complete a moment after combat starts; keep the biggest version from the first 3 seconds.
			var board = Tier7Data.ReadOpponentBoard();
			if (board.Count > 0 && (currentFight.Board.Count == 0 || (board.Count > currentFight.Board.Count && (DateTime.Now - combatStart).TotalSeconds < 3.0)))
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
			pt = window.PointFromScreen(new Point(p.X, p.Y));
		}
		catch
		{
			return null;
		}
		double width = window.Width;
		double height = window.Height;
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
		foreach (var group in heroes.GroupBy(h => TileLabels.Tag(h, "PLAYER_LEADERBOARD_PLACE")))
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
		ByPlayer.TryGetValue(pid, out var snap);
		if (snap == null && !string.IsNullOrEmpty(hero.CardId))
		{
			ByHero.TryGetValue(hero.CardId, out snap);
		}
		int signature = snap == null ? 0 : snap.Seen.GetHashCode() ^ snap.Board.Count;
		if (panel != null && shownFor == pid && shownSignature == signature)
		{
			return;
		}
		RemovePanel();
		shownFor = pid;
		shownSignature = signature;
		panel = Build(hero, pid, snap);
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
			panel.MouseWheel += OnWheel;
			EditMode.Register(panel, EditName);
		}
		PlacePanel();
	}

	private void PlacePanel()
	{
		panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		double w = Core.OverlayWindow.Width;
		double h = Core.OverlayWindow.Height;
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
			double screenRatio = 4.0 / 3.0 / (w / h);
			left = w * (1.0 - screenRatio) / 2.0 + w * screenRatio * 0.12;
			top = h * 0.42 - ph / 2.0;
		}
		Canvas.SetLeft(panel, Math.Max(0.0, Math.Min(w - pw, left)));
		Canvas.SetTop(panel, Math.Max(8.0, Math.Min(h - ph - 8.0, top)));
	}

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
			double w = Core.OverlayWindow.Width;
			double h = Core.OverlayWindow.Height;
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

	private static FrameworkElement Build(Entity hero, int pid, Snapshot snap)
	{
		double scale = Math.Max(0.6, Math.Min(2.0, Settings.Instance.opponentBoardScale));
		var (name, mmr) = LobbyInfo.Player(pid) ?? (null, 0);
		string heroName = Tier7Data.HeroName(hero.CardId) ?? hero.Name;
		string title = (name ?? heroName) + (name != null ? " - " + heroName : "") + (mmr > 0 ? $" ({mmr:N0})" : "");
		var body = new StackPanel { Margin = new Thickness(10, 6, 10, 8) };
		if (snap == null || snap.Board.Count == 0)
		{
			body.Children.Add(Theme.Label("You have not fought this player yet", 13.0, Theme.Muted));
		}
		else
		{
			int ago = Core.Game.GetTurnNumber() - snap.Turn;
			string when = ago <= 0 ? "this turn" : ago == 1 ? "last turn" : $"{ago} turns ago";
			body.Children.Add(Theme.Label($"Board from turn {snap.Turn} ({when})", 12.0, Theme.Muted));
			var board = MinionView.Board(snap.Board, 62.0);
			board.Margin = new Thickness(0, 6, 0, 0);
			body.Children.Add(board);
			if (snap.Trinkets.Count > 0)
			{
				body.Children.Add(Theme.Label("Trinkets: " + string.Join(", ", snap.Trinkets.Select(t => t.Name)), 11.0, Theme.Muted));
			}
		}
		var frame = Theme.Frame(title, body, out _);
		frame.LayoutTransform = new ScaleTransform(scale, scale);
		frame.IsHitTestVisible = false;
		return frame;
	}

	private void RemovePanel()
	{
		if (panel != null)
		{
			EditMode.Unregister(panel);
			Core.OverlayCanvas?.Children.Remove(panel);
			panel = null;
		}
		shownFor = -1;
	}
}
