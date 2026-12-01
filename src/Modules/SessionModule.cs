using System;
using Hearthstone_Deck_Tracker.API;

namespace BGCompanion;

public class SessionModule : Module
{
	private readonly SessionData data = new SessionData();

	private SessionPanel window;

	private DateTime lastRefresh = DateTime.MinValue;

	private bool wasInGame;

	public static bool OpenRequested;

	public static bool CloseRequested;

	public override string Name => "Session";

	public override ModuleLog Log => BGCompanion.Log.Session;

	public override bool EnabledInSettings => Settings.Instance.enableSession;

	protected override void OnStart()
	{
		data.Refresh();
		if (Settings.Instance.sessionWindowOpen)
		{
			OpenWindow();
		}
	}

	protected override void OnStop()
	{
		window?.Close();
		window = null;
	}

	protected override void OnUpdate()
	{
		if (CloseRequested)
		{
			CloseRequested = false;
			window?.Close();
			window = null;
		}
		window?.Update();
		if (OpenRequested)
		{
			OpenRequested = false;
			Settings.Instance.sessionWindowOpen = true;
			Settings.Save();
			OpenWindow(userAsked: true);
		}
		bool flag = Core.Game.IsBattlegroundsMatch && !Core.Game.IsInMenu;
		bool flag2 = wasInGame && !flag;
		wasInGame = flag;
		if (flag2 || !((DateTime.Now - lastRefresh).TotalSeconds < 3.0))
		{
			lastRefresh = DateTime.Now;
			if (data.Refresh() || flag2)
			{
				window?.Display(data);
			}
		}
	}

	protected override void OnHide()
	{
		window?.Hide();
	}

	private void OpenWindow(bool userAsked = false)
	{
		if (window == null)
		{
			window = new SessionPanel();
			window.Closed += delegate
			{
				window = null;
			};
			window.Display(data);
			Log.Info(userAsked ? "session panel opened from Tools (shows in Battlegrounds)" : "session panel on the overlay");
		}
	}
}
