namespace BGCompanion;

public static class Log
{
	public static readonly ModuleLog Core = new ModuleLog("Core", () => Settings.Instance.debugCore);

	public static readonly ModuleLog Mmr = new ModuleLog("MMR", () => Settings.Instance.debugMmr);

	public static readonly ModuleLog Deity = new ModuleLog("Deity", () => Settings.Instance.debugDeity);

	public static readonly ModuleLog DarkGift = new ModuleLog("DarkGift", () => Settings.Instance.debugDarkGift);

	public static readonly ModuleLog Tribes = new ModuleLog("Tribes", () => Settings.Instance.debugTribes);

	public static readonly ModuleLog Session = new ModuleLog("Session", () => Settings.Instance.debugSession);

	public static readonly ModuleLog Tier7 = new ModuleLog("Tier7", () => Settings.Instance.debugTier7);
}
