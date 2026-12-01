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
		var canvas = Core.OverlayCanvas;
		canvas.Children.Add(panel);
		Panel.SetZIndex(panel, 5000);
		panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		double w = Core.OverlayWindow.Width;
		double h = Core.OverlayWindow.Height;
		double screenRatio = 4.0 / 3.0 / (w / h);
		double left = w * (1.0 - screenRatio) / 2.0 + w * screenRatio * 0.12;
		double top = Math.Max(8.0, Math.Min(h - panel.DesiredSize.Height - 8.0, h * 0.42 - panel.DesiredSize.Height / 2.0));
		Canvas.SetLeft(panel, left);
		Canvas.SetTop(panel, top);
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
			Core.OverlayCanvas?.Children.Remove(panel);
			panel = null;
		}
		shownFor = -1;
	}
}
