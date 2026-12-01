using System;
using System.Windows.Media;

namespace RolcsysBGHelper.App
{
	/// <summary>
	/// Fonts shipped with the app: ChunkFive (SIL Open Font License, The League of Moveable Type) for titles,
	/// stats and the Hearthstone-style outlined text.
	/// </summary>
	public static class Fonts
	{
		public const string ChunkFiveResource = "pack://application:,,,/RolcsysTavern;component/Fonts/ChunkFive-Regular.ttf";

		private static FontFamily title;

		public static FontFamily Title => title ??= new FontFamily(new Uri("pack://application:,,,/RolcsysTavern;component/"), "./Fonts/#ChunkFive, Georgia");

		/// <summary>The outlined "Hearthstone" text.</summary>
		public static FontFamily Belwe => Title;
	}
}
