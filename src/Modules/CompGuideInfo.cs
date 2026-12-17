using System.Collections.Generic;

namespace BGCompanion;

public class CompGuideInfo
{
	public string Name;

	public int Tier;

	public string Letter;

	public HashSet<int> Core = new HashSet<int>();

	public HashSet<int> Addon = new HashSet<int>();

	public string RepId;

	public int PrimaryTribe;

	public int Difficulty;

	public string Json;

	public List<GuideCard> CoreCards = new List<GuideCard>();

	public List<GuideCard> AddonCards = new List<GuideCard>();

	/// <summary>Minions the player added by hand ("My minions", comps.txt column 6): tagged in the shop like the others.</summary>
	public HashSet<int> Mine = new HashSet<int>();

	public List<GuideCard> MineCards = new List<GuideCard>();

	/// <summary>How to play it (comps.txt lines starting with "&gt;" under the comp), or null.</summary>
	public string HowToPlay;
}
