using System;

namespace BGCompanion;

/// <summary>Access to Hearthstone's memory for the lobby and partner readers (see RolcsysBGHelper.Game.Memory).</summary>
public class Mirror
{
	private string _myName;

	public dynamic Root => RolcsysBGHelper.Game.Memory.Root;

	public string MyName
	{
		get
		{
			if (_myName != null)
			{
				return _myName;
			}
			_myName = RolcsysBGHelper.Game.Memory.BattleTag()?.Split('#')[0];
			return _myName;
		}
	}

	public void Clean()
	{
		_myName = null;
	}
}
