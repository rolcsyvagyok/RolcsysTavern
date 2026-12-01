using System;
using System.Collections.Generic;

namespace BGCompanion;

public static class LobbyInfo
{
	public static int AvgOpponentMmr;

	public static int OpponentsKnown;

	public static int MyMmr;

	public static string PartnerName;

	public static int PartnerMmr;

	public static string PartnerHeroId;

	public static DateTime UpdatedAt = DateTime.MinValue;

	private static readonly Dictionary<int, (string Name, int Mmr)> players = new Dictionary<int, (string, int)>();

	private static readonly object gate = new object();

	public static void SetPlayer(int playerId, string name, int mmr)
	{
		lock (gate)
		{
			players[playerId] = (name, mmr);
		}
	}

	public static (string Name, int Mmr)? Player(int playerId)
	{
		lock (gate)
		{
			(string, int) value;
			return players.TryGetValue(playerId, out value) ? new(string, int)?(value) : (((string, int)?)null);
		}
	}

	public static void Clear()
	{
		AvgOpponentMmr = 0;
		OpponentsKnown = 0;
		MyMmr = 0;
		PartnerName = null;
		PartnerMmr = 0;
		PartnerHeroId = null;
		UpdatedAt = DateTime.MinValue;
		lock (gate)
		{
			players.Clear();
		}
	}
}
