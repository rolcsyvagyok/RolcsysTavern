using System;

namespace BGCompanion;

public abstract class Module
{
	private DateTime lastError = DateTime.MinValue;

	private int errorsSinceLastLog;

	public abstract string Name { get; }

	public abstract ModuleLog Log { get; }

	public abstract bool EnabledInSettings { get; }

	public bool Running { get; private set; }

	protected abstract void OnStart();

	protected abstract void OnStop();

	protected abstract void OnUpdate();

	protected abstract void OnHide();

	public void Start()
	{
		if (Running)
		{
			return;
		}
		try
		{
			OnStart();
			Running = true;
			Log.Info("started");
		}
		catch (Exception ex)
		{
			Log.Error("failed to start", ex);
		}
	}

	public void Stop()
	{
		if (!Running)
		{
			return;
		}
		Running = false;
		try
		{
			OnStop();
			Log.Info("stopped");
		}
		catch (Exception ex)
		{
			Log.Error("failed to stop cleanly", ex);
		}
	}

	public void Tick()
	{
		if (EnabledInSettings && !Running)
		{
			Start();
		}
		else if (!EnabledInSettings && Running)
		{
			Stop();
		}
		if (!Running)
		{
			return;
		}
		try
		{
			OnUpdate();
		}
		catch (Exception ex)
		{
			errorsSinceLastLog++;
			if ((DateTime.Now - lastError).TotalSeconds >= 10.0)
			{
				Log.Error($"update failed ({errorsSinceLastLog} error(s) since last report)", ex);
				lastError = DateTime.Now;
				errorsSinceLastLog = 0;
			}
			try
			{
				OnHide();
			}
			catch
			{
			}
		}
	}
}
