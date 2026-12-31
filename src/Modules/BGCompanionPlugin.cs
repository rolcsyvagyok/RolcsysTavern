using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone_Deck_Tracker.API;

namespace BGCompanion;

/// <summary>Runs the overlay modules. In the standalone app this is driven by the app's timer instead of HDT.</summary>
public class BGCompanionPlugin
{
	/// <summary>Set by the build (from the release tag on GitHub, or Version in the .csproj).</summary>
	public static readonly Version PluginVersion = CurrentVersion();

	private static Version CurrentVersion()
	{
		Version v = typeof(BGCompanionPlugin).Assembly.GetName().Version;
		return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
	}

	private readonly List<Module> modules = new List<Module>();

	private bool active;

	private static int loads;

	private OverlayMenu menu;

	private bool menuFailed;

	public string Name => "Bob's Grotto";

	public string ButtonText => "Tools";

	public void OnButtonPress()
	{
		ToolsWindow.ShowWindow();
	}

	public void OnLoad()
	{
		FileLogger.Initialize();
		Settings.Load();
		WriteHeader();
		loads++;
		if (loads > 1)
		{
			Log.Core.Info($"plugin started again ({loads} times since HDT started): old overlays removed first");
		}
		StopAll();
		modules.Clear();
		modules.Add(new MmrModule());
		modules.Add(new DeityModule());
		modules.Add(new DarkGiftModule());
		modules.Add(new TribesModule());
		modules.Add(new AnomalyModule());
		modules.Add(new ScamModule());
		modules.Add(new DiscoveriesModule());
		modules.Add(new CountersModule());
		modules.Add(new SessionModule());
		modules.Add(new Tier7Module());
		modules.Add(new ShopTagsModule());
		modules.Add(new TrackButtonModule());
		modules.Add(new OpponentBoardsModule());
		modules.Add(new MinionTiersModule());
		modules.Add(new BattleSimModule());
		modules.Add(new WrappedModule());
		active = true;
	}

	public void OnUnload()
	{
		StopAll();
		modules.Clear();
		Settings.Save();
		Log.Core.Info("unloaded");
		FileLogger.Instance.Clean();
	}

	public void OnUpdate()
	{
		if (!active)
		{
			return;
		}
		foreach (Module module in modules)
		{
			module.Tick();
		}
		try
		{
			if (menu == null)
			{
				menu = new OverlayMenu();
			}
			menu.Update();
		}
		catch (Exception ex)
		{
			if (!menuFailed)
			{
				Log.Core.Error("overlay menu failed", ex);
			}
			menuFailed = true;
		}
	}

	private void StopAll()
	{
		foreach (Module module in modules)
		{
			module.Stop();
		}
		try
		{
			menu?.Clean();
		}
		catch
		{
		}
		menu = null;
	}

	private static void WriteHeader()
	{
		Settings instance = Settings.Instance;
		Log.Core.Info(new string('=', 60));
		Log.Core.Info($"Bob's Grotto {PluginVersion} started");
		Log.Core.Info("Modules: MMR=" + (instance.enableMmr ? "on" : "off") + ", Deity=" + (instance.enableDeity ? "on" : "off") + ", DarkGift=" + (instance.enableDarkGift ? "on" : "off") + ", Tribes=" + (instance.enableTribes ? "on" : "off") + ", Session=" + (instance.enableSession ? "on" : "off") + ", Tier7=" + (instance.enableTier7 ? "on" : "off"));
		List<string> list = (from d in new(string, bool)[7]
			{
				("Core", instance.debugCore),
				("MMR", instance.debugMmr),
				("Deity", instance.debugDeity),
				("DarkGift", instance.debugDarkGift),
				("Tribes", instance.debugTribes),
				("Session", instance.debugSession),
				("Tier7", instance.debugTier7)
			}
			where d.Item2
			select d.Item1).ToList();
		Log.Core.Info("Debug logging: " + ((list.Count > 0) ? string.Join(", ", list) : "off"));
		Log.Core.Info("Settings folder: " + Settings.Folder);
	}
}
