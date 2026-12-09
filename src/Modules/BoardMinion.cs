using System;
using System.Collections.Generic;
using Hearthstone_Deck_Tracker.Hearthstone;

namespace BGCompanion;

public class BoardMinion
{
	public string CardId;

	public string NormalId;

	public string Name;

	public int Dbf;

	public int Attack;

	public int Health;

	public bool Golden;

	public int Tier;

	public int BaseAttack;

	public int BaseHealth;

	public bool Taunt;

	public bool Reborn;

	public bool Deathrattle;

	public bool Poisonous;

	public bool Venomous;

	public bool Rally;

	public bool Windfury;

	public bool Stealth;

	public bool Resilient;

	public int DivineShield;

	public List<DarkGift> Gifts = new List<DarkGift>();

	internal const int TagPremium = 12;

	internal const int TagTaunt = 190;

	internal const int TagDivineShield = 194;

	internal const int TagDeathrattle = 217;

	internal const int TagPoisonous = 363;

	internal const int TagReborn = 1085;

	internal const int TagVenomous = 2853;

	internal const int TagRally = 4204;

	internal void SetKeywords(Func<int, int> tag)
	{
		Taunt = tag(190) > 0;
		DivineShield = tag(194);
		Reborn = tag(1085) > 0;
		Deathrattle = tag(217) > 0;
		Poisonous = tag(363) > 0;
		Venomous = tag(2853) > 0;
		Rally = tag(4204) > 0;
		Windfury = tag(189) > 0 || tag(1207) > 0;
		Stealth = tag(191) > 0;
		// newer than our tag list: the tracker keeps it under its own id for the log name
		Resilient = tag(RolcsysBGHelper.Game.GameTracker.TagId("KEYWORD_RESILIENT")) > 0;
		if (tag(12) > 0)
		{
			Golden = true;
		}
	}

	internal void SetCard(Card card)
	{
		if (card == null)
		{
			return;
		}
		try
		{
			Tier = card.TechLevel;
			BaseAttack = card.Attack;
			BaseHealth = card.Health;
		}
		catch
		{
		}
	}
}
