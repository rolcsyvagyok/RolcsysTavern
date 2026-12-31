using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BGCompanion;

namespace RolcsysBGHelper.App
{
	/// <summary>
	/// "RolcsysTavern.exe --selfcheck": saves games through the app's own save code into a new, empty data folder and
	/// reads them back with its own loaders, so a change that would make saved games or boards disappear fails the
	/// release build (.github/workflows/release.yml) instead of reaching players. Exit code 0 = all good.
	/// </summary>
	internal static class SelfCheck
	{
		public static int Run()
		{
			// Before anything reads the data folder: the check must never touch the real one.
			string dir = Path.Combine(Path.GetTempPath(), "BobsGrotto-selfcheck-" + Guid.NewGuid().ToString("N"));
			Environment.SetEnvironmentVariable("TAVERN_DATA", dir);
			var errors = new List<string>();
			void Check(bool ok, string what)
			{
				if (!ok)
				{
					errors.Add(what);
				}
			}
			try
			{
				if (Hearthstone_Deck_Tracker.Config.AppDataPath != dir)
				{
					errors.Add("data folder is not the test folder: " + Hearthstone_Deck_Tracker.Config.AppDataPath);
					return Report(errors);
				}
				Directory.CreateDirectory(dir);
				CheckBoards(Check);
				CheckHistory(Check);
				CheckPlaces(Check);
				// Moved panels keep their place on another monitor, and return exactly; default spots (-1) stay default.
				var pos = new Settings { compsLeft = 1874, compsTop = 126, scamLeft = -1, scamTop = -1 };
				Check(pos.PositionsFit(2167) && !pos.PositionsFit(2026), "which screen old panel positions are from");
				bool moved = pos.FitPositions(2167, 1219, out _, out _);
				Check(!moved && pos.compsLeft == 1874, "panel positions moved before their screen was known");
				pos.FitPositions(2026, 1266, out _, out _);
				Check(Math.Abs(pos.compsLeft - 1874.0 * 2026 / 2167) < 0.01 && Math.Abs(pos.compsTop - 126.0 * 1266 / 1219) < 0.01 && pos.scamLeft == -1 && pos.scamTop == -1, "panel positions on another monitor: " + pos.compsLeft + "," + pos.compsTop);
				pos.FitPositions(2167, 1219, out _, out _);
				Check(Math.Abs(pos.compsLeft - 1874) < 0.01 && Math.Abs(pos.compsTop - 126) < 0.01, "panel positions did not return to their place");
				// The stats page fetches the right pictures: no skins, no golden ids, trinkets too.
				string art = string.Join(",", StatsPage.ArtIds("{\"heroId\":\"HERO_1_SKIN_A\",\"board\":[{\"id\":\"M1_G\",\"normalId\":\"M1\"},{\"id\":\"M2\",\"normalId\":null}],\"trinkets\":[{\"slot\":1,\"dbf\":5,\"id\":\"T1\"}],\"partner\":{\"heroId\":\"HERO_1\"}}"));
				Check(art == "HERO_1,M1,M2,T1", "stats page pictures: " + art);
				Check(WrappedModule.YearFor(new DateTime(2026, 12, 1)) == 2026 && WrappedModule.YearFor(new DateTime(2027, 1, 31)) == 2026 && WrappedModule.YearFor(new DateTime(2027, 2, 1)) == 0, "which year the Wrapped popup is about");
				Check(WrappedModule.CardScale(1920, 1080, 1) == 1 && WrappedModule.CardScale(1911, 1130, 1) < 1 && WrappedModule.CardScale(1440, 1080, 1) == 0.6, "the Wrapped card fits beside the game's menu");
				// The default comps list (written to the empty folder) reads back with every comp's "how to play".
				var comps = ManualComps.Load() ?? new List<CompGuideInfo>();
				Check(comps.Count >= 10 && comps.All(c => !string.IsNullOrEmpty(c.HowToPlay) && c.HowToPlay.Contains("\nCommit when:")), "default comps: " + comps.Count + " read, how to play missing");
			}
			catch (Exception ex)
			{
				errors.Add("crashed: " + ex);
			}
			finally
			{
				try
				{
					Directory.Delete(dir, true);
				}
				catch
				{
				}
			}
			return Report(errors);
		}

		private static int Report(List<string> errors)
		{
			Console.WriteLine(errors.Count == 0 ? "selfcheck: OK" : "selfcheck: FAILED\n  " + string.Join("\n  ", errors));
			return errors.Count == 0 ? 0 : 1;
		}

		/// <summary>GameExtras.json: every keyword, a Dark Gift, odd characters, your/partner/last fight boards.</summary>
		private static void CheckBoards(Action<bool, string> check)
		{
			var full = new BoardMinion
			{
				CardId = "BG23_318_G", NormalId = "BG23_318", Dbf = 90425, Name = "Leeroy \"the\" Reckless \\ ХитрыйЕнот", Golden = true,
				Attack = 4183, Health = 1, Tier = 5, BaseAttack = 6, BaseHealth = 2,
				Taunt = true, DivineShield = 3, Reborn = true, Deathrattle = true, Poisonous = true, Venomous = true, Rally = true,
				Windfury = true, Stealth = true, Resilient = true,
				Gifts = new List<DarkGift> { new DarkGift { Dbf = 7, CardId = "BG_GIFT", Name = "Gift", Text = "line one\nline two" } }
			};
			var plain = new BoardMinion { CardId = "BGS_131", NormalId = "BGS_131", Dbf = 65031, Name = "Deadly Spore", Attack = 1, Health = 1, Tier = 3 };
			string Game(DateTime start, bool duos, List<BoardMinion> board)
			{
				string b = Tier7Data.BoardJson(board);
				return "{\"start\":" + Json.Str(start.ToString("o")) + ",\"end\":" + Json.Str(start.AddMinutes(20).ToString("o"))
					+ ",\"mode\":" + Json.Str(duos ? "duos" : "solo") + ",\"board\":" + b
					+ ",\"partner\":{\"name\":\"Mate\",\"hero\":\"Morchie\",\"board\":" + b + "}"
					+ ",\"lastFight\":{\"name\":\"Opp\",\"hero\":\"Ambassador Faelin\",\"turn\":15,\"known\":true,\"odds\":{\"win\":0.81,\"tie\":0,\"loss\":0.19},\"board\":" + b
					+ Tier7Module.MateJson(("Opp2", 8100), null, new OpponentBoardsModule.Snapshot { Turn = 12, Board = board }) + "}}";
			}
			var t0 = new DateTime(2026, 12, 8, 21, 0, 0, DateTimeKind.Local);
			Tier7Data.AppendExtra(Game(t0, false, new List<BoardMinion> { plain }));
			Tier7Data.AppendExtra(Game(t0.AddHours(1), true, new List<BoardMinion> { full, plain }));
			check(Tier7Data.LoadExtras().Count == 2, $"GameExtras.json: {Tier7Data.LoadExtras().Count} games read back, 2 saved");
			GameExtra g = Tier7Data.FindExtra(t0.AddHours(1), t0.AddHours(1).AddMinutes(20), true);
			if (g == null)
			{
				check(false, "GameExtras.json: the Duos game was not found");
				return;
			}
			check(g.PartnerName == "Mate" && g.LastFightName == "Opp" && g.LastFightTurn == 15 && g.LastFightKnown && Math.Abs(g.LastFightWin - 0.81) < 1e-9
				&& g.LastFightMateName == "Opp2" && g.LastFightMateMmr == 8100 && g.LastFightMateTurn == 12,
				"GameExtras.json: partner or last fight details changed");
			foreach (var (side, board) in new[] { ("your", g.Board), ("partner's", g.PartnerBoard), ("last fight", g.LastFightBoard), ("last fight's second", g.LastFightMateBoard) })
			{
				if (board == null || board.Count != 2)
				{
					check(false, $"GameExtras.json: {side} board has {board?.Count ?? 0} minions, 2 saved");
					continue;
				}
				check(Same(full, board[0]), $"GameExtras.json: {side} board's first minion came back different");
				check(Same(plain, board[1]), $"GameExtras.json: {side} board's second minion came back different");
			}
		}

		private static bool Same(BoardMinion a, BoardMinion b)
		{
			string Gifts(BoardMinion m) => string.Join("|", (m.Gifts ?? new List<DarkGift>()).Select(x => $"{x.Dbf}/{x.CardId}/{x.Name}/{x.Text}"));
			return a.CardId == b.CardId && a.NormalId == b.NormalId && a.Dbf == b.Dbf && a.Name == b.Name && a.Golden == b.Golden
				&& a.Attack == b.Attack && a.Health == b.Health && a.Tier == b.Tier && a.BaseAttack == b.BaseAttack && a.BaseHealth == b.BaseHealth
				&& a.Taunt == b.Taunt && a.DivineShield == b.DivineShield && a.Reborn == b.Reborn && a.Deathrattle == b.Deathrattle
				&& a.Poisonous == b.Poisonous && a.Venomous == b.Venomous && a.Rally == b.Rally && a.Windfury == b.Windfury
				&& a.Stealth == b.Stealth && a.Resilient == b.Resilient && Gifts(a) == Gifts(b);
		}

		/// <summary>Leaderboard places: a swap in the shop moves no portrait until the shop ends; a knocked-out hero's copy is ignored.</summary>
		private static void CheckPlaces(Action<bool, string> check)
		{
			var tracker = new Game.GameTracker(null, null);
			void Feed(string body) => tracker.Handle("D " + DateTime.Now.ToString("HH:mm:ss.fffffff") + " PowerTaskList.DebugPrintPower() - " + body);
			void Hero(int id, int pid, int place)
			{
				Feed($"    FULL_ENTITY - Updating [entityName=Hero id={id} zone=PLAY] CardID=HERO_{pid}");
				Feed("        tag=CARDTYPE value=HERO");
				Feed($"        tag=PLAYER_ID value={pid}");
				Feed($"        tag=PLAYER_LEADERBOARD_PLACE value={place}");
			}
			string Places(bool screen) => string.Join(",", BGCompanion.TileLabels.LeaderboardHeroes().OrderBy(h => h.Id)
				.Select(h => h.Id + ":" + (screen ? Game.GameTracker.ScreenPlace(h) : h.GetTag(HearthDb.Enums.GameTag.PLAYER_LEADERBOARD_PLACE))));
			Feed("CREATE_GAME");
			Feed("    GameEntity EntityID=26");
			Hero(84, 2, 3);
			Hero(202, 5, 2);
			Feed("TAG_CHANGE Entity=GameEntity tag=BOARD_VISUAL_STATE value=1");
			Feed("TAG_CHANGE Entity=GameEntity tag=STEP value=MAIN_ACTION");
			Feed("TAG_CHANGE Entity=[entityName=Hero id=84 zone=PLAY] tag=PLAYER_LEADERBOARD_PLACE value=2");
			Feed("TAG_CHANGE Entity=[entityName=Hero id=202 zone=PLAY] tag=PLAYER_LEADERBOARD_PLACE value=3");
			check(Places(true) == "84:3,202:2", "portrait places after a swap in the shop: " + Places(true));
			Feed("TAG_CHANGE Entity=GameEntity tag=STEP value=MAIN_END");
			check(Places(true) == "84:2,202:3", "portrait places after the shop: " + Places(true));
			Hero(30836, 2, 2);
			Feed("TAG_CHANGE Entity=[entityName=Hero id=30836 zone=SETASIDE] tag=COPIED_FROM_ENTITY_ID value=84");
			Feed("TAG_CHANGE Entity=[entityName=Hero id=84 zone=GRAVEYARD] tag=PLAYER_LEADERBOARD_PLACE value=3");
			check(Places(false) == "84:3,202:3", "final place read from the knocked-out hero's copy: " + Places(false));
			Hearthstone_Deck_Tracker.API.Core.Game.Reset();
		}

		/// <summary>MatchHistory.json: games saved, a late rating filled in, all read back.</summary>
		private static void CheckHistory(Action<bool, string> check)
		{
			var t0 = new DateTime(2026, 12, 8, 21, 0, 0, DateTimeKind.Local);
			var solo = new SessionGame { Start = t0, End = t0.AddMinutes(20), HeroId = "BG34_HERO_004", HeroName = "Morchie", Rating = 5000, RatingAfter = 5050, Placement = 2 };
			var duos = new SessionGame { Start = t0.AddHours(1), End = t0.AddHours(1).AddMinutes(30), HeroId = "BG22_HERO_201", HeroName = "Murozond, Unbounded", Rating = 5287, Placement = 1, Duos = true };
			SessionData.SaveHistory(new List<SessionGame> { solo, duos });
			duos.RatingAfter = 5544; // the new rating comes in minutes later
			SessionData.SaveHistory(new List<SessionGame> { solo, duos });
			var saved = SessionData.LoadSavedGames();
			check(saved.Count == 2, $"MatchHistory.json: {saved.Count} games read back, 2 saved");
			var d = saved.FirstOrDefault(x => x.Duos);
			check(d != null && d.Hero == "Murozond, Unbounded" && d.Placement == 1 && d.RatingAfter == 5544,
				"MatchHistory.json: the Duos game came back different (or its late rating was lost)");
			var s = saved.FirstOrDefault(x => !x.Duos);
			check(s != null && s.Hero == "Morchie" && s.Placement == 2 && s.RatingAfter == 5050, "MatchHistory.json: the Solo game came back different");
			SessionData.SaveHistory(new List<SessionGame> { new SessionGame { Start = t0.AddSeconds(1), End = t0.AddMinutes(20), HeroId = "BG34_HERO_004", HeroName = "Morchie", Rating = 5000, Placement = 2 } });
			check(SessionData.LoadSavedGames().Count == 2, "MatchHistory.json: a game saved twice, one second apart");

			// Ratings that never came in: "no change", the rating of a game earlier, none at all; a real one, a gap and the last game stay.
			SessionGame Rated(int before, int? after, bool duo = true) => new SessionGame { Rating = before, RatingAfter = after, Duos = duo };
			var rated = new List<SessionGame> { Rated(5000, 5000), Rated(5200, 5000), Rated(700, 700, false), Rated(5100, null), Rated(5150, 5170), Rated(5180, 5180), Rated(7000, 7000), Rated(942, 11705), Rated(950, 960) };
			SessionData.FillRatings(rated);
			string got = string.Join(",", rated.Select(g => g.RatingAfter));
			check(got == "5200,5100,700,5150,5170,5180,7000,950,960", "missing ratings filled in wrong: " + got);
		}
	}
}
