using System;

namespace BGCompanion;

public class DarkGiftModule : Module
{
	private DarkGiftCounter counter;

	private PartnerGiftsPanel partnerGifts;

	private DateTime lastPanelError = DateTime.MinValue;

	public override string Name => "DarkGift";

	public override ModuleLog Log => BGCompanion.Log.DarkGift;

	public override bool EnabledInSettings => Settings.Instance.enableDarkGift;

	protected override void OnStart()
	{
		counter = new DarkGiftCounter();
		partnerGifts = new PartnerGiftsPanel();
	}

	protected override void OnStop()
	{
		counter?.Clean();
		counter = null;
		partnerGifts?.Clean();
		partnerGifts = null;
	}

	protected override void OnUpdate()
	{
		try
		{
			partnerGifts?.Update();
		}
		catch (Exception ex)
		{
			if ((DateTime.Now - lastPanelError).TotalSeconds >= 30.0)
			{
				Log.Error("partner Dark Gifts panel failed", ex);
				lastPanelError = DateTime.Now;
			}
			partnerGifts?.Hide();
		}
		counter.Update();
	}

	protected override void OnHide()
	{
		counter?.Hide();
		partnerGifts?.Hide();
	}
}
