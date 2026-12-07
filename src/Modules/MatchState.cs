using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hearthstone_Deck_Tracker;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>
/// What the app has learned during a match that is not in the game log: the boards seen in fights and the last
/// battle odds. Saved before the app restarts mid-game (an update), and put back when the restarted app has
/// read the same game from the log again.
/// </summary>
public static class MatchState
{
	public class SavedSim
	{
		public int PlayerId;

		public string HeroCardId;

		public int Turn;

		public int Minions;

		public string InfoJson;
	}

	public class Saved
	{
		public DateTime GameStart;

		public DateTime SavedAt;

		public List<OpponentBoardsModule.Snapshot> Boards = new List<OpponentBoardsModule.Snapshot>();

		public List<SavedSim> SimBoards = new List<SavedSim>();

		public bool HasOdds;

		public double Win, Tie, Loss, WinLethal, LossLethal, DamageWon, DamageLost, MinDamageWon, MaxDamageWon, MinDamageLost, MaxDamageLost;

		public string PartnerNote;

		public string TheirPartnerNote;

		/// <summary>Taken just before Reconnect: the game log starts the match over when the game rejoins.</summary>
		public bool Reconnect;
	}

	private static string FilePath => Path.Combine(Settings.Folder, "MatchState.xml");

	private static Saved pending;

	private static bool loaded;

	/// <summary>Writes the current match's state (only during a Battlegrounds game). Never throws.</summary>
	public static void Save()
	{
		try
		{
			var s = Snapshot();
			if (s == null)
			{
				return;
			}
			XmlManager<Saved>.Save(FilePath, s);
			Log.Core.Info($"match state saved: {s.Boards.Count} boards, {s.SimBoards.Count} simulator boards");
		}
		catch (Exception ex)
		{
			Log.Core.Error("could not save the match state", ex);
		}
	}

	/// <summary>
	/// Keeps the match's state in memory before Reconnect: the game rejoins as a new game in the log (fights
	/// before it are gone), so the next game start within 2 minutes gets these boards back. Never throws.
	/// </summary>
	public static void SaveForReconnect()
	{
		try
		{
			var s = Snapshot();
			if (s == null)
			{
				return;
			}
			s.Reconnect = true;
			pending = s;
			loaded = true; // a file left by a restart is older than this
			Log.Core.Info($"match state kept for the reconnect: {s.Boards.Count} boards, {s.SimBoards.Count} simulator boards");
		}
		catch (Exception ex)
		{
			Log.Core.Error("could not keep the match state for the reconnect", ex);
		}
	}

	private static Saved Snapshot()
	{
		var game = Hearthstone_Deck_Tracker.API.Core.Game;
		if (!game.IsBattlegroundsMatch || game.IsInMenu)
		{
			return null;
		}
		{
			var s = new Saved
			{
				GameStart = game.StartTime,
				SavedAt = DateTime.Now,
				Boards = OpponentBoardsModule.ByPlayer.Values.ToList(),
				SimBoards = BattleCapture.Export().Select(b => new SavedSim { PlayerId = b.PlayerId, HeroCardId = b.HeroCardId, Turn = b.Turn, Minions = b.Minions, InfoJson = b.InfoJson }).ToList(),
				PartnerNote = BattleCapture.PartnerNote,
				TheirPartnerNote = BattleCapture.TheirPartnerNote
			};
			var r = BattleCapture.Current;
			if (r != null && r.Done && r.Error == null)
			{
				s.HasOdds = true;
				s.Win = r.Win;
				s.Tie = r.Tie;
				s.Loss = r.Loss;
				s.WinLethal = r.WinLethal;
				s.LossLethal = r.LossLethal;
				s.DamageWon = r.DamageWon;
				s.DamageLost = r.DamageLost;
				s.MinDamageWon = r.MinDamageWon;
				s.MaxDamageWon = r.MaxDamageWon;
				s.MinDamageLost = r.MinDamageLost;
				s.MaxDamageLost = r.MaxDamageLost;
			}
			return s;
		}
	}

	/// <summary>The saved state for the game that started at <paramref name="gameStart"/>, if there is one.</summary>
	private static Saved For(DateTime gameStart)
	{
		if (!loaded)
		{
			loaded = true;
			try
			{
				if (File.Exists(FilePath))
				{
					pending = XmlManager<Saved>.Load(FilePath);
					File.Delete(FilePath);
					if ((DateTime.Now - pending.SavedAt).TotalHours > 3)
					{
						pending = null;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Core.Warn("saved match state unreadable: " + ex.Message);
				pending = null;
			}
		}
		if (pending == null)
		{
			return null;
		}
		bool sameGame = Math.Abs((pending.GameStart - gameStart).TotalSeconds) <= 2;
		// after Reconnect the rejoined game starts anew in the log, seconds after the snapshot
		bool rejoined = pending.Reconnect && gameStart > pending.SavedAt.AddSeconds(-5) && gameStart < pending.SavedAt.AddMinutes(2);
		return sameGame || rejoined ? pending : null;
	}

	/// <summary>Called when a game is (re)read from the log: puts back the boards seen before the restart.</summary>
	public static void RestoreBoards(DateTime gameStart, Dictionary<int, OpponentBoardsModule.Snapshot> byPlayer, Dictionary<string, OpponentBoardsModule.Snapshot> byHero)
	{
		var s = For(gameStart);
		if (s == null)
		{
			return;
		}
		foreach (var b in s.Boards)
		{
			byPlayer[b.PlayerId] = b;
			if (!string.IsNullOrEmpty(b.HeroId))
			{
				byHero[b.HeroId] = b;
			}
		}
		Log.Core.Info($"restored {s.Boards.Count} opponent boards from before the restart");
	}

	/// <summary>Same for the battle simulator's boards and the last odds.</summary>
	public static void RestoreSim(DateTime gameStart)
	{
		var s = For(gameStart);
		if (s == null)
		{
			return;
		}
		var odds = s.HasOdds ? new SimResult { Done = true, Win = s.Win, Tie = s.Tie, Loss = s.Loss, WinLethal = s.WinLethal, LossLethal = s.LossLethal, DamageWon = s.DamageWon, DamageLost = s.DamageLost, MinDamageWon = s.MinDamageWon, MaxDamageWon = s.MaxDamageWon, MinDamageLost = s.MinDamageLost, MaxDamageLost = s.MaxDamageLost } : null;
		BattleCapture.Import(s.SimBoards.Select(b => (b.PlayerId, b.HeroCardId, b.Turn, b.Minions, b.InfoJson)), odds, s.PartnerNote, s.TheirPartnerNote);
		Log.Core.Info($"restored {s.SimBoards.Count} simulator boards from before the restart");
	}
}
