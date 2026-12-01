using Hearthstone_Deck_Tracker.Hearthstone;

namespace BGCompanion;

public class DarkGift
{
	public int Dbf;

	public string CardId;

	public string Name;

	public string Text;

	internal static DarkGift FromDbf(int dbf)
	{
		if (dbf <= 0)
		{
			return null;
		}
		try
		{
			Card cardFromDbfId = Database.GetCardFromDbfId(dbf, false);
			return (cardFromDbfId == null) ? null : new DarkGift
			{
				Dbf = dbf,
				CardId = cardFromDbfId.Id,
				Name = cardFromDbfId.Name,
				Text = cardFromDbfId.Text
			};
		}
		catch
		{
			return null;
		}
	}
}
