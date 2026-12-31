using System;
using System.IO;
using System.Linq;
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

	/// <summary>The Discoveries menu's tab: 0 Timewarps, 1 Quests, 2 Buddies, 3 Trinkets, 4 Darkmoon prizes.</summary>
	public int discoveriesTab;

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

	/// <summary>The last year whose Wrapped was opened from its popup (the popup shows until then).</summary>
	public int wrappedOpened;

	// Standalone app
	public bool showOpponentBoards = true;

	public double opponentBoardScale = 1.0;

	public double opponentBoardX = -1.0;

	public double opponentBoardY = -1.0;

	public int opponentBoardLayout;

	public bool fixMinionDance;

	public string hdtFolder = "";

	public string hearthstoneFolder = "";

	/// <summary>The game retries 0, 5, 10... s after the cut: a block under 5 s rejoins at 5 s, 8-10 s only at 10 s.</summary>
	public double reconnectMinSeconds = 3.0;

	public double reconnectMaxSeconds = 4.0;

	/// <summary>1: the untouched 8-10 s block became 3-4 s.</summary>
	public int reconnectLayout;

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

	/// <summary>Colours of the panels and the settings window: "classic" (gold), "grotto" (aqua), "midnight" (black and white), "crystal" (rose crystals in a dark cave).</summary>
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

	/// <summary>Version of <see cref="favouriteTribes"/> (1: with N'Zoth aberrations).</summary>
	public int favouriteLayout;

	/// <summary>The overlay size the saved panel positions (xLeft/xTop) belong to (0: not known yet).</summary>
	public double positionsWidth;

	public double positionsHeight;

	/// <summary>Whether the saved positions can be from an overlay this wide (a panel is some 250 wide; 200 leaves room for small ones).</summary>
	public bool PositionsFit(double width)
	{
		return new[] { trackButtonLeft, scamLeft, countersLeft, positionLeft, partnerGiftsLeft, compsLeft, tribesLeft, sessionOverlayLeft }.Max() + 200.0 <= width;
	}

	/// <summary>
	/// Panel positions are saved in overlay units, so on a screen of another shape or size (the game moved to another
	/// monitor) they would be off: moves them along in proportion. True when they moved, by <paramref name="kx"/>, <paramref name="ky"/>.
	/// </summary>
	public bool FitPositions(double width, double height, out double kx, out double ky)
	{
		kx = ky = 1.0;
		if (!(width > 0.0) || !(height > 0.0) || (Math.Abs(width - positionsWidth) < 0.01 && Math.Abs(height - positionsHeight) < 0.01))
		{
			return false;
		}
		bool known = positionsWidth > 0.0 && positionsHeight > 0.0;
		if (known)
		{
			kx = width / positionsWidth;
			ky = height / positionsHeight;
			// (-1 = the default spot, which follows the screen by itself.)
			void Fit(ref double left, ref double top, double x, double y)
			{
				left = left >= 0.0 ? left * x : left;
				top = top >= 0.0 ? top * y : top;
			}
			Fit(ref trackButtonLeft, ref trackButtonTop, kx, ky);
			Fit(ref scamLeft, ref scamTop, kx, ky);
			Fit(ref countersLeft, ref countersTop, kx, ky);
			Fit(ref positionLeft, ref positionTop, kx, ky);
			Fit(ref partnerGiftsLeft, ref partnerGiftsTop, kx, ky);
			Fit(ref compsLeft, ref compsTop, kx, ky);
			Fit(ref tribesLeft, ref tribesTop, kx, ky);
			Fit(ref sessionOverlayLeft, ref sessionOverlayTop, kx, ky);
		}
		positionsWidth = width;
		positionsHeight = height;
		return known;
	}

	private static Settings _settings;

	public static Settings Instance => _settings ?? (_settings = new Settings());

	public static string Folder => Config.AppDataPath;

	private static string FilePath => Path.Combine(Folder, "BGCompanionSettings.xml");

	public static void Load()
	{
		if (!File.Exists(FilePath))
		{
			Log.Core.Info("No settings file yet, using defaults");
			Instance.favouriteLayout = 1;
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
			// 2.6.65: N'Zoth aberrations are a kind of their own; whoever had both other kinds as favourites keeps them all.
			if (_settings.favouriteLayout < 1)
			{
				_settings.favouriteLayout = 1;
				string favourites = _settings.favouriteTribes ?? "";
				if (favourites.Contains(TribesStrip.CThunAberration) && favourites.Contains(TribesStrip.YShaarjAberration) && !favourites.Contains(TribesStrip.NZothAberration))
				{
					_settings.favouriteTribes = favourites + "," + TribesStrip.NZothAberration;
				}
			}
			if (_settings.battleSimLayout < 1)
			{
				_settings.battleSimLayout = 1;
				_settings.battleSimY = 0.0;
			}
			if (_settings.reconnectLayout < 1)
			{
				_settings.reconnectLayout = 1;
				if (_settings.reconnectMinSeconds == 8.0 && _settings.reconnectMaxSeconds == 10.0)
				{
					_settings.reconnectMinSeconds = 3.0;
					_settings.reconnectMaxSeconds = 4.0;
				}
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
