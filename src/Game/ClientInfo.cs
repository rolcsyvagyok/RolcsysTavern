using System;
using System.Collections.Generic;
using System.Linq;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.API;

namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// What the app knows about the player and the lobby, from its own sources only:
	/// Hearthstone's game log, the public Battlegrounds leaderboard and the minions seen in the game.
	/// (No other program's libraries, and no reading of Hearthstone's memory.)
	/// </summary>
	public static class ClientInfo
	{
		/// <summary>"Name#1234" from the game log (remembered between games), or null.</summary>
		public static string BattleTag()
		{
			string name = Core.Game.Player.Name;
			if (!string.IsNullOrWhiteSpace(name) && name.IndexOf("UNKNOWN", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return name;
			}
			string saved = BGCompanion.Settings.Instance.playerName;
			return string.IsNullOrWhiteSpace(saved) ? null : saved;
		}

		public static string BattleTagName() => BattleTag()?.Split('#')[0];

		/// <summary>The Solo/Duos choice in the menu is not in the game log.</summary>
		public static string SelectedBattlegroundsMode() => null;

		/// <summary>The player's rating from the public leaderboard (0 when not on it or not downloaded yet).</summary>
		public static (int Solo, int Duos) Rating()
		{
			string name = BattleTagName();
			var board = BGCompanion.MmrTracker.LastBoard;
			if (name == null || board == null || !board.TryGetValue(name, out string text) || !int.TryParse(text, out int rating))
			{
				return (0, 0);
			}
			return BGCompanion.MmrTracker.LastBoardDuos ? (0, rating) : (rating, 0);
		}

		/// <summary>The lobby tribes found so far (all 5 once LobbyTribes.Complete).</summary>
		public static HashSet<string> AvailableRaces() => new HashSet<string>(LobbyTribes.Seen);
	}

	/// <summary>
	/// Works out the lobby's tribes from the minions seen in the game (Bob's shop, boards, discovers):
	/// every Battlegrounds pool minion with a single tribe comes from a tribe that is in this lobby.
	/// The lobby has 5 tribes; the list is reported once all 5 are seen (usually in the first turns).
	/// </summary>
	public static class LobbyTribes
	{
		private const int TribesPerLobby = 5;

		// Tribe names as the card data writes them (BEAST, MECHANICAL...): the Race enum has aliases (PET = BEAST).
		private static readonly HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private static readonly HashSet<int> checkedEntities = new HashSet<int>();

		private static DateTime game;

		public static IReadOnlyCollection<string> Seen => seen;

		public static void Update()
		{
			var g = Core.Game;
			if (g.StartTime != game)
			{
				game = g.StartTime;
				seen.Clear();
				checkedEntities.Clear();
			}
			if (!g.IsBattlegroundsMatch || seen.Count >= TribesPerLobby || !CardDb.Loaded)
			{
				return;
			}
			foreach (var e in g.Entities.Values.ToList())
			{
				if (string.IsNullOrEmpty(e.CardId) || !e.IsMinion || checkedEntities.Contains(e.Id))
				{
					continue;
				}
				checkedEntities.Add(e.Id);
				string id = CardDb.TripleToNormal[e.CardId] as string ?? e.CardId;
				var card = CardDb.ById(id);
				if (card == null || !card.IsBaconPoolMinion || card.Races.Length != 1)
				{
					continue;
				}
				string race = card.Races[0].ToUpperInvariant();
				if (race != "ALL" && race != "INVALID" && seen.Add(race))
				{
					BGCompanion.Log.Tribes.Info($"lobby tribe found: {race} (from {card.Name}), {seen.Count}/{TribesPerLobby}");
				}
			}
		}

		public static bool Complete => seen.Count >= TribesPerLobby;

		public static HashSet<string> Known() => Complete ? new HashSet<string>(seen) : new HashSet<string>();
	}
}
