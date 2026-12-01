using System;
using System.Windows.Media;

namespace RolcsysBGHelper.App
{
	/// <summary>
	/// Hearthstone-style fonts. When Hearthstone Deck Tracker is installed its Belwe and Chunkfive fonts are used
	/// (loaded from HDT's program file); otherwise a similar system font.
	/// </summary>
	public static class Fonts
	{
		private static FontFamily belwe;

		public static FontFamily Belwe => belwe ??= Make("./#Belwe Bd BT, Georgia");

		private static FontFamily Make(string families)
		{
			try
			{
				if (Game.HdtLibs.Folder != null)
				{
					return new FontFamily(new Uri("pack://application:,,,/HearthstoneDeckTracker;component/Resources/"), families);
				}
			}
			catch
			{
			}
			return new FontFamily("Georgia");
		}
	}
}
