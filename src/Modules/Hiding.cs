using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone_Deck_Tracker.API;

namespace BGCompanion;

/// <summary>
/// Every overlay that can be hidden, in one list: the ⚙ menu tiles, the "Hide" chips in Move &amp; resize and
/// "Hide all" all go through it, so they always agree. Hiding = switching the overlay's own show setting off
/// (which stops its module), so a hidden overlay stays hidden across restarts until it is switched back on.
/// </summary>
public static class Hiding
{
	public class Item
	{
		/// <summary>Short name shown in the menu and on the chips (also the key "Hide all" remembers).</summary>
		public string Label;

		/// <summary>The overlay's Move &amp; resize name (null: nothing to outline).</summary>
		public string Overlay;

		public bool InGameSection;

		public bool DuosOnly;

		public Func<bool> Get;

		public Action<bool> Set;
	}

	public static readonly IReadOnlyList<Item> Items = new List<Item>
	{
		// IN GAME (the first item for an overlay name is the one its Hide chip switches off)
		Make("Player MMRs", "Player MMRs", true, () => S.showTileLabels, on => S.showTileLabels = on),
		Make("Player levels", "Player levels", true, () => S.showTierBadges, on => S.showTierBadges = on),
		Make("Tribes", "Tribes", true, () => S.showTribes, on => S.showTribes = on),
		Make("Anomaly", "Tribes", true, () => S.showAnomaly, on => S.showAnomaly = on),
		Make("Dark Gifts", "Dark Gift counter", true, () => S.showDarkGiftCounter, on => S.showDarkGiftCounter = on),
		Make("Enemy boards", "Opponent boards", true, () => S.showOpponentBoards, on => S.showOpponentBoards = on),
		Make("Battle odds", "Battle odds", true, () => S.showBattleSim, on => S.showBattleSim = on),
		Make("Minion list", "Minion tiers", true, () => S.showMinionTiers, on => S.showMinionTiers = on),
		Make("Turn counter", "Minion tiers", true, () => S.showTurnCounter, on => S.showTurnCounter = on),
		// PANELS
		Make("Top comps", "Top compositions", false, () => S.showCompsPanel, on => S.showCompsPanel = on),
		Make("Shop tags", ShopTagsModule.OverlayName, false, () => S.showShopTags, on => S.showShopTags = on),
		Make("Tracking", TrackButtonModule.OverlayName, false, () => S.showTrackButton, on => S.showTrackButton = on),
		Make("Scam", ScamModule.OverlayName, false, () => S.showScam, on => S.showScam = on),
		Make("Timewarp pool", TimewarpPoolModule.OverlayName, false, () => S.showTimewarpPool, on => S.showTimewarpPool = on),
		Make("Counters", CountersModule.OverlayName, false, () => S.showCounters, on => S.showCounters = on),
		Make("Match history", "Match history", false, () => S.sessionWindowOpen, delegate(bool on)
		{
			S.sessionWindowOpen = on;
			if (on)
			{
				SessionModule.OpenRequested = true;
			}
			else
			{
				SessionModule.CloseRequested = true;
			}
		}),
		Make("Team MMR", "Team MMR", false, () => S.showTeamPanel, on => S.showTeamPanel = on, duos: true),
		Make("Partner gifts", PartnerGiftsPanel.OverlayName, false, () => S.showPartnerGifts, on => S.showPartnerGifts = on, duos: true)
	};

	private static Settings S => Settings.Instance;

	private static Item Make(string label, string overlay, bool inGame, Func<bool> get, Action<bool> set, bool duos = false)
	{
		return new Item { Label = label, Overlay = overlay, InGameSection = inGame, Get = get, Set = set, DuosOnly = duos };
	}

	/// <summary>Whether the Duos-only overlays apply now.</summary>
	public static bool Duos
	{
		get
		{
			try
			{
				return Core.Game.IsBattlegroundsDuosMatch || SessionData.CurrentDuos;
			}
			catch
			{
				return false;
			}
		}
	}

	/// <summary>
	/// What a Move &amp; resize outline's "Hide" chip switches off: every item drawn in that overlay (the minion list
	/// and the turn counter share one, Tribes and Anomaly too). Empty: it can't be hidden (the ⚙ button).
	/// </summary>
	public static List<Item> ForOverlay(string overlay)
	{
		return Items.Where(i => i.Overlay != null && i.Overlay == overlay).ToList();
	}

	public static void HideOverlay(string overlay)
	{
		foreach (var item in ForOverlay(overlay))
		{
			Set(item, false, "Hide chip on " + overlay);
		}
	}

	/// <summary>Switches one overlay on or off and saves.</summary>
	public static void Set(Item item, bool on, string from)
	{
		if (item == null)
		{
			return;
		}
		try
		{
			item.Set(on);
			Settings.Save();
			Log.Core.Info($"{item.Label} {(on ? "shown" : "hidden")} ({from})");
		}
		catch (Exception ex)
		{
			Log.Core.Error("hiding: '" + item.Label + "' failed", ex);
		}
	}

	/// <summary>
	/// The ✕ for a panel's title bar: hides that overlay (same as its ⚙ menu tile), on mouse-down (mouse-up was
	/// sometimes lost over the game). <paramref name="hideNow"/> takes the panel off the screen at once (its module
	/// would only notice the setting on the next tick).
	/// </summary>
	public static System.Windows.Controls.Grid HeaderButton(string overlay, Action hideNow)
	{
		var button = Theme.HexButton("", 20.0, delegate { });
		button.ToolTip = "Hide (bring it back from the ⚙ menu)";
		button.VerticalAlignment = System.Windows.VerticalAlignment.Center;
		// HexButton marks mouse-down handled (so the title bar doesn't start a drag): listen with handledEventsToo.
		button.AddHandler(System.Windows.UIElement.MouseLeftButtonDownEvent, new System.Windows.Input.MouseButtonEventHandler(delegate(object s, System.Windows.Input.MouseButtonEventArgs e)
		{
			e.Handled = true;
			if ((DateTime.Now - lastHeaderClick).TotalMilliseconds < 400.0)
			{
				return;
			}
			lastHeaderClick = DateTime.Now;
			try
			{
				hideNow?.Invoke();
			}
			catch (Exception ex)
			{
				Log.Core.Error("hiding: " + overlay + " failed to hide", ex);
			}
			foreach (var item in ForOverlay(overlay))
			{
				Set(item, false, "✕ in the " + overlay + " title bar");
			}
		}), handledEventsToo: true);
		return button;
	}

	private static DateTime lastHeaderClick = DateTime.MinValue;

	/// <summary>The overlays that are switched off now (Duos-only ones only in Duos).</summary>
	public static List<Item> Hidden()
	{
		bool duos = Duos;
		return Items.Where(i => !i.Get() && (duos || !i.DuosOnly)).ToList();
	}

	/// <summary>True after "Hide all", until "Show all" (or every overlay is switched back on by hand).</summary>
	public static bool AllHidden => !string.IsNullOrEmpty(S.hideAllRestore);

	/// <summary>
	/// Hides every overlay at once (for a clean screen: screenshots, streaming, a tense turn) and remembers
	/// which were on, so "Show all" brings back exactly those and not the ones that were already off.
	/// </summary>
	public static void HideAll()
	{
		var on = Items.Where(i => i.Get()).ToList();
		if (on.Count == 0)
		{
			return;
		}
		S.hideAllRestore = string.Join("|", on.Select(i => i.Label));
		foreach (var item in on)
		{
			item.Set(false);
		}
		Settings.Save();
		Log.Core.Info("hide all: " + on.Count + " overlays hidden (" + S.hideAllRestore + ")");
	}

	/// <summary>Brings back what "Hide all" hid (or everything, if nothing was remembered).</summary>
	public static void ShowAll()
	{
		var labels = new HashSet<string>((S.hideAllRestore ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
		foreach (var item in Items)
		{
			if (labels.Count == 0 || labels.Contains(item.Label))
			{
				item.Set(true);
			}
		}
		S.hideAllRestore = "";
		Settings.Save();
		Log.Core.Info("show all: " + (labels.Count == 0 ? "every overlay" : labels.Count + " overlays") + " back");
	}
}
