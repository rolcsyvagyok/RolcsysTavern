using System;

namespace BGCompanion;

public sealed class ModuleLog
{
	private readonly string name;

	private readonly Func<bool> debugEnabled;

	public ModuleLog(string name, Func<bool> debugEnabled)
	{
		this.name = name;
		this.debugEnabled = debugEnabled;
	}

	public void Debug(string message)
	{
		if (debugEnabled())
		{
			FileLogger.Instance?.Debug("[" + name + "] " + message);
		}
	}

	public void Info(string message)
	{
		FileLogger.Instance?.Info("[" + name + "] " + message);
	}

	public void Warn(string message)
	{
		FileLogger.Instance?.Warn("[" + name + "] " + message);
	}

	public void Error(string message, Exception ex = null)
	{
		FileLogger.Instance?.Error("[" + name + "] " + message, ex);
	}
}
