namespace BGCompanion;

public class DeityModule : Module
{
	private DeityIcon icon;

	public override string Name => "Deity";

	public override ModuleLog Log => BGCompanion.Log.Deity;

	public override bool EnabledInSettings => Settings.Instance.enableDeity;

	protected override void OnStart()
	{
		icon = new DeityIcon();
	}

	protected override void OnStop()
	{
		icon?.Clean();
		icon = null;
	}

	protected override void OnUpdate()
	{
		icon.Update();
	}

	protected override void OnHide()
	{
		icon?.HideAll();
	}
}
