using System;

namespace BGCompanion;

public class MmrModule : Module
{
	private MmrTracker tracker;

	private DateTime lastSlowUpdate = DateTime.MinValue;

	public override string Name => "MMR";

	public override ModuleLog Log => BGCompanion.Log.Mmr;

	public override bool EnabledInSettings => Settings.Instance.enableMmr;

	protected override void OnStart()
	{
		tracker = new MmrTracker();
	}

	protected override void OnStop()
	{
		tracker?.Clean(save: true);
		tracker = null;
	}

	protected override void OnUpdate()
	{
		tracker.OnFastUpdate();
		if ((DateTime.Now - lastSlowUpdate).TotalSeconds >= 1.0)
		{
			lastSlowUpdate = DateTime.Now;
			tracker.OnUpdate();
		}
	}

	protected override void OnHide()
	{
	}
}
