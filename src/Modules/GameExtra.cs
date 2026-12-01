using System;
using System.Collections.Generic;

namespace BGCompanion;

public class GameExtra
{
	public DateTime StartUtc;

	public DateTime EndUtc;

	public bool Duos;

	public string Comp;

	public string CompTier;

	public List<BoardMinion> Board = new List<BoardMinion>();

	public int LobbyAvg;

	public int MyMmr;

	public string PartnerName;

	public string PartnerHero;

	public int PartnerMmr;

	public List<BoardMinion> PartnerBoard;

	public string LastFightName;

	public string LastFightHero;

	public int LastFightTurn;

	public int LastFightMmr;

	public bool LastFightKnown;

	public double LastFightWin = double.NaN;

	public double LastFightTie = double.NaN;

	public double LastFightLoss = double.NaN;

	public List<BoardMinion> LastFightBoard;
}
