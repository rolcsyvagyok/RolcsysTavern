// Stand-in for the parts of Hearthstone Deck Tracker's game model the overlay code was written against.
// Everything here is filled by our own Power.log reader (Game/PowerLogReader.cs), not by HDT.
using System;
using System.Collections.Generic;
using System.Linq;
using HearthDb.Enums;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;
using RolcsysBGHelper.Game;

namespace Hearthstone_Deck_Tracker.Hearthstone.Entities
{
	public class Entity
	{
		public Entity(int id)
		{
			Id = id;
		}

		public int Id { get; }

		public string CardId { get; set; }

		/// <summary>The name Hearthstone printed for this entity (player names for player entities).</summary>
		public string LogName { get; set; }

		public Dictionary<GameTag, int> Tags { get; } = new Dictionary<GameTag, int>();

		public int GetTag(GameTag tag) => Tags.TryGetValue(tag, out var v) ? v : 0;

		public bool HasTag(GameTag tag) => GetTag(tag) > 0;

		public void SetTag(GameTag tag, int value) => Tags[tag] = value;

		public Card Card => string.IsNullOrEmpty(CardId) ? null : Database.GetCardFromId(CardId);

		public string Name => Card?.Name ?? LogName ?? CardId ?? "";

		public string LocalizedName => Name;

		public int Attack => GetTag(GameTag.ATK);

		public int Health => GetTag(GameTag.HEALTH) - GetTag(GameTag.DAMAGE);

		public int Cost => GetTag(GameTag.COST);

		public int ZonePosition => GetTag(GameTag.ZONE_POSITION);

		public Zone Zone => (Zone)GetTag(GameTag.ZONE);

		public bool IsMinion => GetTag(GameTag.CARDTYPE) == (int)CardType.MINION;

		public bool IsHero => GetTag(GameTag.CARDTYPE) == (int)CardType.HERO;

		public bool IsPlayer => GetTag(GameTag.CARDTYPE) == (int)CardType.PLAYER;

		public bool IsInPlay => Zone == Zone.PLAY;

		public bool IsInHand => Zone == Zone.HAND;

		public bool IsInSetAside => Zone == Zone.SETASIDE;

		public bool IsInGraveyard => Zone == Zone.GRAVEYARD;

		public bool IsControlledBy(int controllerId) => GetTag(GameTag.CONTROLLER) == controllerId;

		public bool IsCurrentPlayer => HasTag(GameTag.CURRENT_PLAYER);

		public int Controller => GetTag(GameTag.CONTROLLER);

		public override string ToString() => $"[{Id} {Name} {CardId} zone={Zone} pos={ZonePosition} ctrl={Controller}]";
	}
}

namespace Hearthstone_Deck_Tracker.Hearthstone
{
	using Hearthstone_Deck_Tracker.Enums;

	public class Player
	{
		private readonly GameV2 game;

		public Player(GameV2 game, bool local)
		{
			this.game = game;
			IsLocalPlayer = local;
		}

		public int Id { get; set; }

		public string Name { get; set; }

		public bool IsLocalPlayer { get; }

		public IEnumerable<Entity> PlayerEntities => game.Entities.Values.Where(e => e.IsControlledBy(Id));

		/// <summary>Everything this player has in play (hero, hero power, minions...), like HDT's Player.Board.</summary>
		public IEnumerable<Entity> Board => PlayerEntities.Where(e => e.IsInPlay).OrderBy(e => e.ZonePosition).ToList();

		public IEnumerable<Entity> Minions => PlayerEntities.Where(e => e.IsInPlay && e.IsMinion).OrderBy(e => e.ZonePosition).ToList();

		public IEnumerable<Entity> Hand => PlayerEntities.Where(e => e.IsInHand).OrderBy(e => e.ZonePosition);

		public Entity Hero => game.Entities.Values.FirstOrDefault(e => e.IsHero && e.IsInPlay && e.IsControlledBy(Id));
	}

	public class Card
	{
		public string Id { get; set; }

		public int DbfId { get; set; }

		public string Name { get; set; }

		public string LocalizedName => Name;

		public string Text { get; set; }

		public int Attack { get; set; }

		public int Health { get; set; }

		public int Cost { get; set; }

		public int TechLevel { get; set; }

		/// <summary>The golden version of a Battlegrounds minion (its own card, e.g. TB_BaconUps_045 for Brann).</summary>
		public int GoldenDbfId { get; set; }

		public string Type { get; set; }

		public string[] Races { get; set; } = new string[0];

		public string Race => Races.FirstOrDefault();

		public bool IsBaconPoolMinion { get; set; }

		public bool IsBaconPoolSpell { get; set; }

		public bool IsDuosExclusive { get; set; }

		/// <summary>A Timewarp (Chronum) shop card (cards.json battlegroundsTimewarpCard).</summary>
		public bool IsTimewarp { get; set; }

		/// <summary>A hero's buddy (cards.json isBattlegroundsBuddy).</summary>
		public bool IsBuddy { get; set; }

		/// <summary>A Bob's quest (QUEST mechanic).</summary>
		public bool IsQuest { get; set; }

		/// <summary>The normal card of a golden copy (0 on normal cards).</summary>
		public int NormalDbfId { get; set; }

		/// <summary>LESSER_TRINKET / GREATER_TRINKET on trinkets.</summary>
		public string SpellSchool { get; set; }

		/// <summary>The Darkmoon prize tier (1-4) of a Darkmoon Faire prize, else 0.</summary>
		public int DarkmoonPrizeTurn { get; set; }

		/// <summary>Tribes a neutral minion comes with: it is only in the pool when one of them is in the lobby.</summary>
		public string[] AssociatedRaces { get; set; } = new string[0];

		public int BattlegroundsArmorTier { get; set; }

		public override string ToString() => Name ?? Id;
	}

	public static class Database
	{
		public static Card GetCardFromId(string cardId) => CardDb.ById(cardId);

		public static Card GetCardFromDbfId(int dbfId, bool collectible = true) => CardDb.ByDbf(dbfId);

		public static Card GetCardFromName(string name, bool collectible = true) => CardDb.ByName(name);
	}

	public static class BattlegroundsUtils
	{
		/// <summary>Tribes in this lobby, as HearthDb.Enums.Race values. Read from Hearthstone's memory when possible.</summary>
		public static HashSet<string> GetAvailableRaces() => ClientInfo.AvailableRaces();
	}

	public class GameV2
	{
		public GameV2()
		{
			Player = new Player(this, true);
			Opponent = new Player(this, false);
		}

		public Dictionary<int, Entity> Entities { get; } = new Dictionary<int, Entity>();

		public Player Player { get; private set; }

		public Player Opponent { get; private set; }

		/// <summary>The game entity's id: printed as "GameEntity EntityID=N" when the game starts (not always 1).</summary>
		public int GameEntityId { get; set; } = 1;

		public Entity GameEntity => Entities.TryGetValue(GameEntityId, out var e) ? e : null;

		public Entity PlayerEntity => Entities.Values.FirstOrDefault(e => e.IsPlayer && e.GetTag(GameTag.PLAYER_ID) == Player.Id && Player.Id != 0);

		public Entity OpponentEntity => Entities.Values.FirstOrDefault(e => e.IsPlayer && e.GetTag(GameTag.PLAYER_ID) == Opponent.Id && Opponent.Id != 0);

		/// <summary>True between games (no game started, or the game finished and its end screen is gone).</summary>
		public bool IsInMenu { get; set; } = true;

		public bool IsRunning { get; set; }

		/// <summary>Hearthstone's current screen from LoadingScreen.log: HUB, BACON (Battlegrounds menu), GAMEPLAY...</summary>
		public string CurrentMode { get; set; }

		public GameType CurrentGameType { get; set; }

		public bool IsBattlegroundsMatch => IsBattlegroundsSoloMatch || IsBattlegroundsDuosMatch;

		public bool IsBattlegroundsSoloMatch => CurrentGameType == GameType.GT_BATTLEGROUNDS || CurrentGameType == GameType.GT_BATTLEGROUNDS_FRIENDLY
			|| CurrentGameType == GameType.GT_BATTLEGROUNDS_PLAYER_VS_AI || CurrentGameType == GameType.GT_BATTLEGROUNDS_AI_VS_AI;

		public bool IsBattlegroundsDuosMatch => CurrentGameType == GameType.GT_BATTLEGROUNDS_DUO || CurrentGameType == GameType.GT_BATTLEGROUNDS_DUO_FRIENDLY
			|| CurrentGameType == GameType.GT_BATTLEGROUNDS_DUO_VS_AI || CurrentGameType == GameType.GT_BATTLEGROUNDS_DUO_AI_VS_AI
			|| CurrentGameType == GameType.GT_BATTLEGROUNDS_DUO_1_PLAYER_VS_AI;

		public bool IsFriendlyMatch => CurrentGameType == GameType.GT_BATTLEGROUNDS_FRIENDLY || CurrentGameType == GameType.GT_BATTLEGROUNDS_DUO_FRIENDLY;

		/// <summary>Combat phase: the board shows the fight, not Bob's tavern.</summary>
		public bool IsBattlegroundsCombatPhase => GameEntity != null && GameEntity.GetTag(GameTag.BOARD_VISUAL_STATE) == 2;

		public Region CurrentRegion { get; set; } = Region.UNKNOWN;

		/// <summary>The player's rating, read from Hearthstone's memory when the game starts.</summary>
		public int? CurrentBattlegroundsRating { get; set; }

		public RatingInfo BattlegroundsRatingInfo { get; set; }

		public DateTime? BattlegroundsRatingInfoCachedAt { get; set; }

		public DateTime StartTime { get; set; }

		public int GetTurnNumber()
		{
			int turn = GameEntity?.GetTag(GameTag.TURN) ?? 0;
			if (!IsBattlegroundsMatch)
			{
				return turn;
			}
			return (turn + 1) / 2;
		}

		public Entity GetEntity(int id) => Entities.TryGetValue(id, out var e) ? e : null;

		public void Reset()
		{
			Entities.Clear();
			Player = new Player(this, true);
			Opponent = new Player(this, false);
			CurrentGameType = GameType.GT_UNKNOWN;
			GameEntityId = 1;
			CurrentBattlegroundsRating = null;
		}
	}

	public class RatingInfo
	{
		public int Rating { get; set; }

		public int DuosRating { get; set; }
	}
}

namespace Hearthstone_Deck_Tracker.Enums
{
	public enum Region
	{
		UNKNOWN = 0,
		US = 1,
		EU = 2,
		ASIA = 3,
		CHINA = 5
	}
}
