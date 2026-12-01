using System.Collections.Generic;

namespace BGCompanion;

public class GuideCard
{
	public int Dbf;

	public int Tier;

	public int Attack;

	public int Health;

	public string Id;

	public string Name;

	public int Race1;

	public int Race2;

	public bool InLobby(HashSet<int> lobby)
	{
		if (lobby == null || (Race1 == 0 && Race2 == 0) || Race1 == 26 || Race2 == 26)
		{
			return true;
		}
		if (Race1 == 0 || !lobby.Contains(Race1))
		{
			if (Race2 != 0)
			{
				return lobby.Contains(Race2);
			}
			return false;
		}
		return true;
	}
}
