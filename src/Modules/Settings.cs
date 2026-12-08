using System;
using System.IO;
using Hearthstone_Deck_Tracker;

namespace BGCompanion;

public class Settings
{
	public bool enableMmr = true;

	public bool enableDeity = true;

	public bool enableDarkGift = true;

	public bool enableTribes = true;

	public bool enableSession = true;

	public bool enableTier7 = true;

	public bool debugCore;

	public bool debugMmr;

	public bool debugDeity;

	public bool debugDarkGift;

	public bool debugTribes;

	public bool debugSession;

	public bool debugTier7;

	public bool showMenuButton = true;

	public double menuButtonX = 0.935;

	public double menuButtonY = 0.8;

	public bool editOverlays;

	/// <summary>After "Hide all": the overlays it hid ("|"-separated menu labels), so "Show all" brings back only those.</summary>
	public string hideAllRestore = "";

	public bool showTeamPanel = true;

	public bool showTribes = true;

	/// <summary>The lobby's anomaly next to the tribe strip (card on hover), and its banner at the start of a game.</summary>
	public bool showAnomaly = true;

	/// <summary>The "Scam" panel: Venomous / Poisonous / Leeroy minions in the lobby.</summary>
	public bool showScam = true;

	/// <summary>"Add to tracked" in the Scam panel: the lobby's scam minions join the tracked minions (My minions, a star in Bob's shop). Off by default.</summary>
	public bool trackScam;

	/// <summary>"Add to tracked" on the Scam panel's Spell power tab (as trackScam, for spell power minions).</summary>
	public bool trackSpellPower;

	/// <summary>"Add to tracked" on the Scam panel's Economy tab (as trackScam, for economy minions).</summary>
	public bool trackEconomy;

	/// <summary>The Scam panel's tab: 0 = Scam, 1 = Spell power (minions that make Tavern spells give more), 2 = Economy (gold, refreshes, discounts).</summary>
	public int scamTab;

	/// <summary>The "Tracking" switch (bottom left): tracked minions get a star in Bob's shop. Off = no stars at all.</summary>
	public bool trackMinions = true;

	/// <summary>The "Tracking" switch: shown or not, its spot and size.</summary>
	public bool showTrackButton = true;

	public double trackButtonLeft = -1.0;

	public double trackButtonTop = -1.0;

	public double trackButtonScale = 1.0;

	public double scamLeft = -1.0;

	public double scamTop = -1.0;

	public double scamScale = 1.0;

	public int scamLayout;

	/// <summary>The "Timewarp pool" panel: the Timewarped minions this lobby's Timewarp shop can offer.</summary>
	public bool showTimewarpPool = true;

	/// <summary>1: the Timewarp pool was switched on once for everyone (2.6.51; 2.6.50 had it off by default). 3: its spot reset once (2.6.53: under the comps panel).</summary>
	public int timewarpLayout;

	/// <summary>The Timewarp pool tab: 0 = Minor (tier 3), 1 = Major (tier 5).</summary>
	public int timewarpTab;

	/// <summary>The Timewarp pool is unfolded (clicking its title bar folds it to one line). Every game starts folded.</summary>
	public bool timewarpOpen;

	public double timewarpLeft = -1.0;

	public double timewarpTop = -1.0;

	public double timewarpScale = 1.0;

	/// <summary>Layout version of the Counters panel (1: beside the hero power by default).</summary>
	public int countersLayout;

	/// <summary>The "Counters" panel: Blood Gem, tavern spells, free refreshes, gold next turn...</summary>
	public bool showCounters = true;

	public double countersLeft = -1.0;

	public double countersTop = -1.0;

	public double countersScale = 1.0;

	/// <summary>Size of the menu button (and its menu).</summary>
	public double menuScale = 1.0;

	/// <summary>Shrink the whole overlay with the game when it runs in a window smaller than the screen.</summary>
	public bool fitToGameWindow = true;

	public bool anomalyBanner = true;

	public double anomalyScale = 1.0;

	public bool ifLoad;

	public double scaleRatio = 1.0;

	public double positionLeft;

	public double positionTop;

	public bool showTileLabels = true;

	public bool showOwnMmr = true;

	public double leaderboardColumnX = 0.0104;

	public double opponentShiftSolo = 0.023;

	public double opponentShiftDuos = 0.017;

	public double tileLabelOffsetX;

	public double tileLabelOffsetY = 0.8;

	public double tileLabelScale = 1.0;

	public bool showTierBadges = true;

	public double tierBadgeOffsetX = 0.92;

	public double tierBadgeOffsetY = 0.12;

	public double tierIconHeight = 0.42;

	public bool duosSwapTeammates;

	public bool debugTileLabels;

	public bool showDeityIcon = true;

	public double deityIconPlayerY = 0.673;

	public double deityIconOffsetX;

	public double deityIconSize = 0.053;

	public double deityIconZoom = 2.2;

	public double deityIconFocusX = 0.5;

	public double deityIconFocusY = 0.42;

	public bool hideIconOnHover = true;

	public double hoverRowTop = 0.42;

	public double hoverRowBottom = 0.62;

	public double hoverRowLeft = 0.45;

	public double hoverRowRight = 0.12;

	public double hoverLowerHalfWidth = 0.22;

	public string testDeity = "";

	public bool debugMarkers;

	public bool showDarkGiftCounter = true;

	public double darkGiftBadgeX = 0.6;

	public double darkGiftBadgeY = 0.33;

	public double darkGiftLabelScale = 1.0;

	public int darkGiftMaxUses = 3;

	public int darkGiftUsesTag = 3;

	public int darkGiftUnlockTurn = 4;

	public bool showPartnerGifts = true;

	public double partnerGiftsLeft = -1.0;

	public double partnerGiftsTop = -1.0;

	public double partnerGiftsScale = 1.0;

	public double darkGiftHoverX = 0.6;

	public double darkGiftHoverY = 0.28;

	public double darkGiftHoverRadius = 0.06;

	public bool showCompsPanel = true;

	public double compsLeft = -1.0;

	public double compsTop = -1.0;

	public double compsScale = 1.0;

	public bool compsCollapsed;

	public int compsMaxRows = 8;

	/// <summary>The comp pinned as the one we go for (by name), and the game it was pinned in (it lasts that game).</summary>
	public string pinnedComp = "";

	public long pinnedCompGame;

	/// <summary>Tag the pinned comp's minions when they show up in Bob's shop.</summary>
	public bool showShopTags = true;

	/// <summary>Where the shop tags sit: top of the tag (fraction of the height), gap between minions (fraction of the height), size.</summary>
	public double shopTagY = 0.285;

	public double shopTagStep = 0.13;

	/// <summary>Layout version of the shop tags (1: spacing 0.13, measured on the game's cards; 0.12 left them off-centre).</summary>
	public int shopTagLayout;

	public double shopTagScale = 1.0;

	public string favouriteTribes = "";

	public double tribesLeft = -1.0;

	public double tribesTop = -1.0;

	public double tribesScale = 1.0;

	public bool sessionWindowOpen = true;

	public double sessionOverlayLeft = -1.0;

	public double sessionOverlayTop = -1.0;

	public double sessionScale = 1.0;

	public string playerName = "";

	// Standalone app
	public bool showOpponentBoards = true;

	public double opponentBoardScale = 1.0;

	public double opponentBoardX = -1.0;

	public double opponentBoardY = -1.0;

	public int opponentBoardLayout;

	public bool fixMinionDance;

	public string hdtFolder = "";

	public string hearthstoneFolder = "";

	public double reconnectMinSeconds = 8.0;

	public double reconnectMaxSeconds = 10.0;

	public bool startWithWindows;

	public bool autoUpdate = true;

	// Overlay look and layout
	public bool smartOverlays = true;

	public bool dockColumn = false;

	public int dockLayout;

	public double columnX = 0.008;

	public double columnY = 0.16;

	public double overlayScale = 1.0;

	public double panelOpacity = 0.98;

	public string panelStyle = "solid";

	/// <summary>Colours of the panels and the settings window: "classic" (gold), "grotto" (aqua), "midnight" (black and white).</summary>
	public string panelTheme = "classic";

	public bool autoUpdateInGame;

	public bool showBattleSim = true;

	public double battleSimX = 0.5;

	public double battleSimY = 0.0;

	/// <summary>Battle odds: false = a thin bar that opens on hover (after a fight, hover the top of the screen); true = always open.</summary>
	public bool battleSimAlwaysOpen;

	public int battleSimLayout;

	public double battleSimScale = 1.0;

	public int battleSimCount = 5000;

	public bool showMinionTiers = true;

	public bool showTurnCounter = true;

	public double minionTiersX = -1.0;

	public double minionTiersY = 0.004;

	public double minionTiersScale = 1.0;

	private static Settings _settings;

	public static Settings Instance => _settings ?? (_settings = new Settings());

	public static string Folder => Config.AppDataPath;

	private static string FilePath => Path.Combine(Folder, "BGCompanionSettings.xml");

	public static void Load()
	{
		if (!File.Exists(FilePath))
		{
			Log.Core.Info("No settings file yet, using defaults");
			// Already on by default: the one-time switch-on below must not undo a new user's "off" later.
			Instance.timewarpLayout = 3;
			return;
		}
		try
		{
			_settings = XmlManager<Settings>.Load(FilePath);
			// 2.6.3: the opponent board moved to a band at the top; drop the old saved spot once.
			if (_settings.opponentBoardLayout < 3)
			{
				_settings.opponentBoardLayout = 3;
				_settings.opponentBoardX = -1.0;
				_settings.opponentBoardY = -1.0;
			}
			// 2.6.5: the battle odds moved to the very top of the screen.
			// 2.6.11: panels are free again by default (the column put everything on the left and kept it there).
			// 2.6.16: the Scam panel's default spot moved to the right-hand column.
			if (_settings.countersLayout < 1)
			{
				_settings.countersLeft = _settings.countersTop = -1.0;
				_settings.countersLayout = 1;
			}
			if (_settings.timewarpLayout < 1)
			{
				_settings.timewarpLayout = 1;
				_settings.showTimewarpPool = true;
			}
			// 2.6.52 put the Timewarp pool under the minion tier buttons; 2.6.53 under the comps panel.
			if (_settings.timewarpLayout < 3)
			{
				_settings.timewarpLayout = 3;
				_settings.timewarpLeft = _settings.timewarpTop = -1.0;
			}
			if (_settings.scamLayout < 1)
			{
				_settings.scamLayout = 1;
				_settings.scamLeft = _settings.scamTop = -1.0;
			}
			if (_settings.dockLayout < 2)
			{
				// Back to the default spots: comps (and partner's Dark Discovery) on the right, match history on the left.
				_settings.dockLayout = 2;
				_settings.dockColumn = false;
				_settings.compsLeft = _settings.compsTop = -1.0;
				_settings.partnerGiftsLeft = _settings.partnerGiftsTop = -1.0;
				_settings.sessionOverlayLeft = _settings.sessionOverlayTop = -1.0;
			}
			// 2.6.32: the shop tags' default spacing was too small (tags drifted off the cards' centres); fix it once
			// for anyone still on the old default.
			if (_settings.shopTagLayout < 1)
			{
				_settings.shopTagLayout = 1;
				if (Math.Abs(_settings.shopTagStep - 0.12) < 0.0005)
				{
					_settings.shopTagStep = 0.13;
				}
			}
			if (_settings.battleSimLayout < 1)
			{
				_settings.battleSimLayout = 1;
				_settings.battleSimY = 0.0;
			}
			Log.Core.Info("Settings loaded from " + FilePath);
		}
		catch (Exception ex)
		{
			Log.Core.Error("Failed to load settings, using defaults", ex);
		}
	}

	public static void Save()
	{
		try
		{
			Directory.CreateDirectory(Folder);
			XmlManager<Settings>.Save(FilePath, (object)Instance);
			Log.Core.Debug("Settings saved");
		}
		catch (Exception ex)
		{
			Log.Core.Error("Failed to save settings", ex);
		}
	}

	public static void Reset()
	{
		_settings = new Settings();
		Save();
		Log.Core.Info("Settings reset to defaults");
	}
}
