namespace BGCompanion;

public class TribesModule : Module
{
	private TribesStrip strip;

	public override string Name => "Tribes";

	public override ModuleLog Log => BGCompanion.Log.Tribes;

	public override bool EnabledInSettings => Settings.Instance.enableTribes;

	protected override void OnStart()
	{
		strip = new TribesStrip();
	}

	protected override void OnStop()
	{
		strip?.Clean();
		strip = null;
	}

	protected override void OnUpdate()
	{
		strip.Update();
	}

	protected override void OnHide()
	{
		strip?.Hide();
	}
}
