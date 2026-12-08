using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Xml.Linq;
using BGCompanion;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.API;

namespace RolcsysBGHelper.Game
{
	/// <summary>
	/// Saves every finished Battlegrounds game (hero, placement, MMR before and after) to Games.xml in the
	/// settings folder. It uses the same layout as HDT's BgsLastGames.xml, so the match history reads both.
	/// </summary>
	public class GameRecorder
	{
		/// <summary>True between the end of a game and the moment its new rating arrives (up to ~20 seconds).</summary>
		public static bool WaitingForRating { get; private set; }

		public static string FilePath => Path.Combine(Settings.Folder, "Games.xml");

		private int ratingBefore;

		private bool duos;

		private string heroId;

		private int placement;

		private DateTime start;

		private bool active;

		public void OnGameStarted()
		{
			active = false;
			heroId = null;
			placement = 0;
			ratingBefore = 0;
			start = Core.Game.StartTime;
		}

		/// <summary>Called every tick: remembers the hero and placement while they are visible.</summary>
		public void Update()
		{
			var game = Core.Game;
			if (game.IsInMenu || !game.IsBattlegroundsMatch)
			{
				return;
			}
			if (!active)
			{
				active = true;
				duos = game.IsBattlegroundsDuosMatch;
				var (solo, duo) = ClientInfo.Rating();
				ratingBefore = duos ? duo : solo;
				game.CurrentBattlegroundsRating = ratingBefore > 0 ? ratingBefore : (int?)null;
				game.BattlegroundsRatingInfo = new Hearthstone_Deck_Tracker.Hearthstone.RatingInfo { Rating = solo, DuosRating = duo };
				game.BattlegroundsRatingInfoCachedAt = DateTime.Now;
				Log.Session.Info($"{(duos ? "duos" : "solo")} game, rating before: {ratingBefore}");
			}
			if (ratingBefore <= 0)
			{
				// The leaderboard downloads a few seconds into the game.
				var (s, d) = ClientInfo.Rating();
				int r = duos ? d : s;
				if (r > 0)
				{
					ratingBefore = r;
					game.CurrentBattlegroundsRating = r;
					game.BattlegroundsRatingInfo = new Hearthstone_Deck_Tracker.Hearthstone.RatingInfo { Rating = s, DuosRating = d };
					game.BattlegroundsRatingInfoCachedAt = DateTime.Now;
					Log.Session.Info($"rating from the leaderboard: {r}");
				}
			}
			var hero = game.Player.Hero;
			if (hero != null && !string.IsNullOrEmpty(hero.CardId))
			{
				heroId = hero.CardId;
				int place = hero.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE);
				if (place > 0)
				{
					placement = place;
				}
			}
		}

		public void OnGameEnded(DateTime end)
		{
			if (!active)
			{
				return;
			}
			active = false;
			var game = Core.Game;
			var hero = game.Entities.Values.Where(e => e.IsHero && e.GetTag(GameTag.CONTROLLER) == game.Player.Id && e.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE) > 0)
				.OrderByDescending(e => e.Id).FirstOrDefault();
			if (hero != null)
			{
				heroId = hero.CardId ?? heroId;
				placement = hero.GetTag(GameTag.PLAYER_LEADERBOARD_PLACE);
			}
			string player = game.Player.Name;
			bool friendly = game.IsFriendlyMatch;
			bool wasDuos = duos;
			int before = ratingBefore;
			string hid = heroId;
			int place = placement;
			DateTime begin = start;
			var dispatcher = Dispatcher.CurrentDispatcher;
			Log.Session.Info($"game ended: {hid}, place {place}");
			// The new rating reaches the client a few seconds after the game ends.
			WaitingForRating = true;
			Task.Run(async () =>
			{
				int after = 0;
				for (int i = 0; i < 30; i++)
				{
					await Task.Delay(2000);
					var (solo, duo) = ClientInfo.Rating();
					int now = wasDuos ? duo : solo;
					if (now > 0 && (now != before || i >= 10))
					{
						after = now;
						break;
					}
				}
				dispatcher.Invoke(() =>
				{
					WaitingForRating = false;
					Save(begin, end, hid, place, before, after, wasDuos, friendly, player);
					if (after > 0)
					{
						CacheRating(after, wasDuos);
					}
				});
				if (after > 0 && after != before)
				{
					return;
				}
				// The client often gets the new rating only minutes later (back in the lobby): keep looking for 5
				// minutes and fill it in, else the match history shows no MMR change for the game.
				for (int i = 0; i < 100; i++)
				{
					await Task.Delay(3000);
					var (solo, duo) = ClientInfo.Rating();
					int now = wasDuos ? duo : solo;
					if (now > 0 && now != before)
					{
						dispatcher.Invoke(() =>
						{
							SetRatingAfter(begin, now);
							CacheRating(now, wasDuos); // else the session panel's Current keeps the rating from before
						});
						return;
					}
				}
			});
		}

		private static void CacheRating(int rating, bool duos)
		{
			Core.Game.BattlegroundsRatingInfo = new Hearthstone_Deck_Tracker.Hearthstone.RatingInfo
			{
				Rating = duos ? Core.Game.BattlegroundsRatingInfo?.Rating ?? 0 : rating,
				DuosRating = duos ? rating : Core.Game.BattlegroundsRatingInfo?.DuosRating ?? 0
			};
			Core.Game.BattlegroundsRatingInfoCachedAt = DateTime.Now;
		}

		private static void SetRatingAfter(DateTime start, int after)
		{
			try
			{
				XDocument doc = XDocument.Load(FilePath);
				string startText = start.ToString("o");
				var game = doc.Root?.Elements("Game").FirstOrDefault(g => (string)g.Attribute("StartTime") == startText);
				if (game == null)
				{
					return;
				}
				game.SetAttributeValue("RatingAfter", after);
				Hearthstone_Deck_Tracker.SafeFile.Write(FilePath, stream => doc.Save(stream));
				Log.Session.Info($"rating after the game came in late: {after}");
			}
			catch (Exception ex)
			{
				Log.Session.Error("could not save the rating after the game", ex);
			}
		}

		private static void Save(DateTime start, DateTime end, string hero, int place, int rating, int after, bool duos, bool friendly, string player)
		{
			try
			{
				XDocument doc = File.Exists(FilePath) ? XDocument.Load(FilePath) : new XDocument(new XElement("BgsLastGames"));
				var root = doc.Root;
				string startText = start.ToString("o");
				if (root.Elements("Game").Any(g => (string)g.Attribute("StartTime") == startText))
				{
					return;
				}
				root.Add(new XElement("Game",
					new XAttribute("StartTime", startText),
					new XAttribute("EndTime", end.ToString("o")),
					new XAttribute("Hero", hero ?? ""),
					new XAttribute("Rating", rating),
					new XAttribute("RatingAfter", after),
					new XAttribute("Placemenent", place),
					new XAttribute("Duos", duos),
					new XAttribute("FriendlyGame", friendly),
					new XAttribute("Player", player ?? "")));
				Hearthstone_Deck_Tracker.SafeFile.Write(FilePath, stream => doc.Save(stream));
				Log.Session.Info($"saved game: {hero} place {place}, rating {rating} -> {after}");
			}
			catch (Exception ex)
			{
				Log.Session.Error("could not save the game", ex);
			}
		}
	}
}
