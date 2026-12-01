using System;

namespace BGCompanion;

public class SessionGame
{
	public DateTime Start;

	public DateTime End;

	public string HeroId;

	public string HeroName;

	public int Rating;

	public int? RatingAfter;

	public int Placement;

	public bool Duos;

	public bool Friendly;

	public string Player;

	public int RatingAfterOrCarriedForward => RatingAfter ?? Rating;

	public bool SeasonReset => SessionData.IsRatingReset(Rating, RatingAfterOrCarriedForward);

	public int? Delta
	{
		get
		{
			int? ratingAfter = RatingAfter;
			if (ratingAfter.HasValue)
			{
				int valueOrDefault = ratingAfter.GetValueOrDefault();
				if (Math.Abs(valueOrDefault - Rating) <= 500 && !Friendly)
				{
					return valueOrDefault - Rating;
				}
			}
			return null;
		}
	}

	public bool Win
	{
		get
		{
			if (!Duos)
			{
				return Placement <= 4;
			}
			return Placement <= 2;
		}
	}
}
