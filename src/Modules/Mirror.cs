using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace BGCompanion;

/// <summary>
/// Hearthstone memory access, which the app no longer has (it came from HDT's libraries).
/// Kept so the lobby-MMR code stays in one piece; Root is always null.
/// </summary>
public class Mirror
{
	private object _root;

	private string _myName;

	private static Type scryType;

	private static Type monoScryType;

	private static bool loadFailed;

	private static bool Load()
	{
		if (monoScryType != null)
		{
			return true;
		}
		if (loadFailed)
		{
			return false;
		}
		// The app does not read Hearthstone's memory (that came from HDT's libraries).
		loadFailed = true;
		return false;
	}

	public dynamic Root
	{
		get
		{
			if (_root != null)
			{
				return _root;
			}
			if (!Load())
			{
				return null;
			}
			using Process process = Process.GetProcessesByName("Hearthstone").FirstOrDefault();
			if (process == null)
			{
				return null;
			}
			object connection = scryType.GetMethod("connect", BindingFlags.Static | BindingFlags.Public).Invoke(null, new object[] { process.Id });
			dynamic monoScry = Activator.CreateInstance(monoScryType, connection);
			try
			{
				_root = monoScry.getImage(new System.Collections.Generic.List<string> { "Blizzard.T5.ServiceLocator" }, "2021.3.25.61228");
				return _root;
			}
			finally
			{
				(monoScry as IDisposable)?.Dispose();
			}
		}
	}

	public string MyName
	{
		get
		{
			if (_myName != null)
			{
				return _myName;
			}
			dynamic root = Root;
			if (root == null)
			{
				return null;
			}
			dynamic cls = root["BnetPresenceMgr"];
			dynamic obj = cls?["s_instance"];
			_myName = obj?["m_myPlayer"]?["m_account"]?["m_battleTag"]?["m_name"];
			return _myName;
		}
	}

	public void Clean()
	{
		(_root as IDisposable)?.Dispose();
		_root = null;
		_myName = null;
	}
}
