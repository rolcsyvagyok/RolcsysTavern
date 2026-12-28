using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;

namespace BGCompanion;

public class DeityIcon
{
	private struct NativePoint
	{
		public int X;

		public int Y;
	}

	private const string SigilCardId = "BG_OldGod";

	private const int TagEvolutionCardId = 2519;

	private const int TagGlobalOldGodDbfId = 4902;

	private const int ZoneRemovedFromGame = 5;

	public const string CThunCardId = "BGFYM_000";

	public const string YShaarjCardId = "BGFYM_011";

	public const string NZothCardId = "BGFYM_009";

	private const bool DrawIcon = false;

	private static readonly Dictionary<string, ImageBrush> artBrushes = new Dictionary<string, ImageBrush>();

	private const string ArtUrl = "https://art.hearthstonejson.com/v1/512x/{0}.jpg";

	private static readonly Brush GoldRim = Frozen(Color.FromRgb(201, 162, 90));

	private static readonly Brush DebugRim = Frozen(Colors.Lime);

	private static readonly Brush DebugFill = Frozen(Color.FromArgb(96, 0, byte.MaxValue, 0));

	private readonly Ellipse playerIcon;

	private readonly Dictionary<string, ImageBrush> brushes = new Dictionary<string, ImageBrush>();

	private readonly Dictionary<int, string> dbfToCardId = new Dictionary<int, string>();

	private readonly Dictionary<string, string> lastState = new Dictionary<string, string>();

	private string lastDeity;

	private static MethodInfo getCardFromDbfId;

	public static string LobbyDeity { get; private set; }

	public static ImageBrush ArtBrush(string cardId)
	{
		if (artBrushes.TryGetValue(cardId, out var value))
		{
			return value;
		}
		ImageBrush imageBrush = null;
		try
		{
			Settings instance = Settings.Instance;
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.UriSource = new Uri($"https://art.hearthstonejson.com/v1/512x/{cardId}.jpg");
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.EndInit();
			double num = Math.Max(1.0, instance.deityIconZoom);
			double num2 = 1.0 / num;
			double x = Math.Max(0.0, Math.Min(1.0 - num2, instance.deityIconFocusX - num2 / 2.0));
			double y = Math.Max(0.0, Math.Min(1.0 - num2, instance.deityIconFocusY - num2 / 2.0));
			imageBrush = new ImageBrush(bitmapImage)
			{
				Stretch = Stretch.UniformToFill,
				ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
				Viewbox = new Rect(x, y, num2, num2)
			};
			RenderOptions.SetBitmapScalingMode(imageBrush, BitmapScalingMode.HighQuality);
		}
		catch (Exception ex)
		{
			Log.Deity.Warn("art for " + cardId + " not available: " + ex.Message);
		}
		artBrushes[cardId] = imageBrush;
		return imageBrush;
	}

	public DeityIcon()
	{
		playerIcon = MakeIcon();
		Core.OverlayCanvas.Children.Add(playerIcon);
	}

	public void Clean()
	{
		Core.OverlayCanvas.Children.Remove(playerIcon);
	}

	public void HideAll()
	{
		playerIcon.Visibility = Visibility.Collapsed;
	}

	public void Update()
	{
		if (!Core.Game.IsBattlegroundsMatch || Core.Game.IsInMenu)
		{
			if (LobbyDeity != null)
			{
				Log.Deity.Debug("left the game, forgetting the Old God");
			}
			LobbyDeity = null;
			HideAll();
		}
		else
		{
			_ = Settings.Instance.showDeityIcon;
			HideAll();
			TrackLobbyDeity();
		}
	}

	private void TrackLobbyDeity()
	{
		try
		{
			int me = Core.Game.Player.Id;
			Entity val = (from e in Core.Game.Entities.Values
				where e.CardId == "BG_OldGod" && Tags.Get(e, "CONTROLLER") == me && Tags.Get(e, "ZONE") != 5
				orderby e.Id descending
				select e).FirstOrDefault();
			int num = ((val != null) ? Tags.Get(val, 2519) : 0);
			if (num <= 0 && Core.Game.GameEntity != null)
			{
				num = Tags.Get(Core.Game.GameEntity, 4902);
			}
			Remember(TestDeity() ?? ((num > 0) ? CardIdFromDbfId(num) : null));
		}
		catch (InvalidOperationException)
		{
		}
	}

	private static string TestDeity()
	{
		switch ((Settings.Instance.testDeity ?? "").Trim().ToLowerInvariant())
		{
		default:
			return null;
		case "yshaarj":
		case "y'shaarj":
			return "BGFYM_011";
		case "nzoth":
		case "n'zoth":
			return NZothCardId;
		case "cthun":
		case "c'thun":
			return "BGFYM_000";
		}
	}

	private static void Remember(string cardId)
	{
		string text = ((cardId == "BGFYM_000") ? "CTHUN" : ((cardId == "BGFYM_011") ? "YSHAARJ" : ((cardId == NZothCardId) ? "NZOTH" : null)));
		if (text != null && !(text == LobbyDeity))
		{
			LobbyDeity = text;
			Log.Deity.Info("this game's Old God: " + DeityName(cardId));
		}
	}

	private void Place(string who, Ellipse icon, List<Entity> sigils, int controllerId, int globalDbf, double yRatio)
	{
		Entity val = (from s in sigils
			where Tags.Get(s, "CONTROLLER") == controllerId && Tags.Get(s, "ZONE") != 5
			orderby s.Id descending
			select s).FirstOrDefault();
		string text = null;
		string text2 = (Settings.Instance.testDeity ?? "").Trim().ToLowerInvariant();
		switch (text2)
		{
		case "cthun":
		case "c'thun":
			text = "BGFYM_000";
			break;
		case "yshaarj":
		case "y'shaarj":
			text = "BGFYM_011";
			break;
		case "nzoth":
		case "n'zoth":
			text = NZothCardId;
			break;
		default:
			if (val != null)
			{
				int num = Tags.Get(val, 2519);
				if (num <= 0)
				{
					num = globalDbf;
				}
				text = ((num > 0) ? CardIdFromDbfId(num) : null);
			}
			break;
		}
		Remember(text);
		LogChange(who, (text2.Length > 0) ? ("test mode -> " + (text ?? "unknown testDeity value")) : ((val == null) ? "no sigil" : string.Format("sigil {0} -> {1}", val.Id, text ?? "unknown deity")));
		bool debugMarkers = Settings.Instance.debugMarkers;
		if (text == null && !debugMarkers)
		{
			icon.Visibility = Visibility.Collapsed;
			return;
		}
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		double num2 = (icon.Height = (icon.Width = height * Settings.Instance.deityIconSize));
		icon.StrokeThickness = Math.Max(1.0, num2 * 0.05);
		icon.Stroke = (debugMarkers ? DebugRim : GoldRim);
		icon.Fill = ((text != null) ? GetBrush(text) : DebugFill);
		Canvas.SetLeft(icon, width / 2.0 + height * Settings.Instance.deityIconOffsetX - num2 / 2.0);
		Canvas.SetTop(icon, height * yRatio - num2 / 2.0);
		Panel.SetZIndex(icon, 1000);
		icon.Visibility = Visibility.Visible;
		if (CursorOverOwnSide(width, height))
		{
			icon.Opacity = 0.0;
		}
		else if (icon.Opacity < 1.0)
		{
			icon.Opacity = Math.Min(1.0, icon.Opacity + 0.2);
		}
	}

	[DllImport("user32.dll")]
	private static extern bool GetCursorPos(out NativePoint point);

	private static bool CursorOverOwnSide(double width, double height)
	{
		if (!Settings.Instance.hideIconOnHover)
		{
			return false;
		}
		if (!GetCursorPos(out var point))
		{
			return false;
		}
		Point point2;
		try
		{
			point2 = Core.OverlayCanvas.PointFromScreen(new Point(point.X, point.Y));
		}
		catch (InvalidOperationException)
		{
			return false;
		}
		Settings instance = Settings.Instance;
		double num = (point2.X - width / 2.0) / height;
		double num2 = point2.Y / height;
		bool num3 = num2 >= instance.hoverRowTop && num2 < instance.hoverRowBottom && num >= 0.0 - instance.hoverRowLeft && num <= instance.hoverRowRight;
		bool flag = num2 >= instance.hoverRowBottom && num2 <= 1.0 && Math.Abs(num) <= instance.hoverLowerHalfWidth;
		return num3 || flag;
	}

	private void LogChange(string who, string state)
	{
		if (!lastState.TryGetValue(who, out var value) || !(value == state))
		{
			lastState[who] = state;
			Log.Deity.Debug("icon (" + who + "): " + state);
			int num = state.IndexOf("-> ", StringComparison.Ordinal);
			string text = ((num >= 0) ? state.Substring(num + 3) : "none");
			if (text != lastDeity)
			{
				lastDeity = text;
				Log.Deity.Info("showing " + DeityName(text) + (state.StartsWith("test mode") ? " (test mode)" : ""));
			}
		}
	}

	private static string DeityName(string cardId)
	{
		if (!(cardId == "BGFYM_000"))
		{
			if (!(cardId == "BGFYM_011"))
			{
				return (cardId == NZothCardId) ? "N'Zoth" : cardId;
			}
			return "Y'Shaarj";
		}
		return "C'Thun";
	}

	private static Ellipse MakeIcon()
	{
		Ellipse obj = new Ellipse
		{
			Stroke = GoldRim,
			IsHitTestVisible = false,
			Visibility = Visibility.Collapsed
		};
		RenderOptions.SetBitmapScalingMode(obj, BitmapScalingMode.HighQuality);
		return obj;
	}

	private static Brush Frozen(Color c)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(c);
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	private ImageBrush GetBrush(string cardId)
	{
		Settings instance = Settings.Instance;
		string key = $"{cardId}|{instance.deityIconZoom}|{instance.deityIconFocusX}|{instance.deityIconFocusY}";
		if (brushes.TryGetValue(key, out var value))
		{
			return value;
		}
		BitmapImage bitmapImage = new BitmapImage();
		bitmapImage.BeginInit();
		bitmapImage.UriSource = new Uri($"https://art.hearthstonejson.com/v1/512x/{cardId}.jpg");
		bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
		bitmapImage.EndInit();
		double num = Math.Max(1.0, instance.deityIconZoom);
		double num2 = 1.0 / num;
		double x = Math.Max(0.0, Math.Min(1.0 - num2, instance.deityIconFocusX - num2 / 2.0));
		double y = Math.Max(0.0, Math.Min(1.0 - num2, instance.deityIconFocusY - num2 / 2.0));
		value = new ImageBrush(bitmapImage)
		{
			Stretch = Stretch.UniformToFill,
			ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
			Viewbox = new Rect(x, y, num2, num2)
		};
		RenderOptions.SetBitmapScalingMode(value, BitmapScalingMode.HighQuality);
		brushes[key] = value;
		return value;
	}

	private string CardIdFromDbfId(int dbfId)
	{
		if (dbfToCardId.TryGetValue(dbfId, out var value))
		{
			return value;
		}
		if (getCardFromDbfId == null)
		{
			getCardFromDbfId = typeof(Core).Assembly.GetType("Hearthstone_Deck_Tracker.Hearthstone.Database")?.GetMethods(BindingFlags.Static | BindingFlags.Public).FirstOrDefault((MethodInfo m) => m.Name == "GetCardFromDbfId" && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(int));
			if (getCardFromDbfId == null)
			{
				Log.Deity.Warn("HDT's Database.GetCardFromDbfId not found, cannot resolve deity cards");
				return null;
			}
		}
		ParameterInfo[] parameters = getCardFromDbfId.GetParameters();
		object[] array = new object[parameters.Length];
		array[0] = dbfId;
		for (int num = 1; num < array.Length; num++)
		{
			array[num] = ((parameters[num].ParameterType == typeof(bool)) ? ((object)false) : (parameters[num].HasDefaultValue ? parameters[num].DefaultValue : null));
		}
		object obj = getCardFromDbfId.Invoke(null, array);
		string text = obj?.GetType().GetProperty("Id")?.GetValue(obj) as string;
		if (text != null)
		{
			dbfToCardId[dbfId] = text;
		}
		return text;
	}
}
