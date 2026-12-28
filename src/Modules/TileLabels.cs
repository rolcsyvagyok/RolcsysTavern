using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone.Entities;

namespace BGCompanion;

public class TileLabels
{
	private const int MaxTiles = 8;

	private const int ZonePlay = 1;

	private const int TagFightsFirst = 2975;

	private string lastDuosOrder;

	private const double LeaderboardTopRatio = 0.15;

	private const double LeaderboardHeightRatio = 0.69;

	private const double DuosTileToSpacingRatio = 0.137;

	private readonly List<Border> badges = new List<Border>();

	private readonly List<TextBlock> texts = new List<TextBlock>();

	private readonly List<Border> tierBadges = new List<Border>();

	private readonly List<TextBlock> tierTexts = new List<TextBlock>();

	private readonly List<Image> tierImages = new List<Image>();

	private static readonly Dictionary<int, BitmapSource> tierIconCache = new Dictionary<int, BitmapSource>();

	private static readonly Brush TierBadgeBg = Frozen(Color.FromArgb(230, 59, 30, 92));

	private static readonly Brush TierBadgeBorder = Frozen(Color.FromRgb(181, 139, 224));

	private static readonly Brush TierBadgeText = Frozen(Color.FromRgb(247, 215, 116));

	private DateTime lastDiagnostic = DateTime.MinValue;

	private int lastShown = -1;

	private string lastHideReason;

	private static MethodInfo getTagMethod;

	private static Type gameTagType;

	private static readonly Dictionary<string, object> tagCache = new Dictionary<string, object>();

	public TileLabels()
	{
		for (int i = 0; i < 8; i++)
		{
			TextBlock textBlock = new TextBlock
			{
				FontFamily = new FontFamily("Segoe UI"),
				FontWeight = FontWeights.Bold,
				FontSize = 13.0,
				TextAlignment = TextAlignment.Center,
				Foreground = Brushes.White
			};
			Border border = new Border
			{
				Background = Theme.SolidDark,
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(4.0),
				Padding = new Thickness(5.0, 0.0, 5.0, 1.0),
				Child = textBlock,
				Visibility = Visibility.Collapsed,
				IsHitTestVisible = false
			};
			badges.Add(border);
			texts.Add(textBlock);
			Draggable(border, tier: false);
			Core.OverlayCanvas.Children.Add(border);
			TextBlock textBlock2 = new TextBlock
			{
				FontFamily = new FontFamily("Segoe UI"),
				FontWeight = FontWeights.Bold,
				FontSize = 12.0,
				TextAlignment = TextAlignment.Center,
				Foreground = TierBadgeText
			};
			Border border2 = new Border
			{
				Background = TierBadgeBg,
				BorderBrush = TierBadgeBorder,
				BorderThickness = new Thickness(1.0),
				CornerRadius = new CornerRadius(4.0),
				Padding = new Thickness(4.0, 0.0, 4.0, 1.0),
				Child = textBlock2,
				Visibility = Visibility.Collapsed,
				IsHitTestVisible = false
			};
			tierBadges.Add(border2);
			tierTexts.Add(textBlock2);
			Draggable(border2, tier: true);
			tierImages.Add(new Image
			{
				Stretch = Stretch.Uniform,
				IsHitTestVisible = false
			});
			RenderOptions.SetBitmapScalingMode(tierImages[i], BitmapScalingMode.HighQuality);
			Core.OverlayCanvas.Children.Add(border2);
		}
		EditMode.Register(badges[0], "Player MMRs");
		EditMode.Register(tierBadges[0], "Player levels");
	}

	// While moving overlays, any MMR label or level badge can be dragged (all of them move together, since they sit
	// on the leaderboard tiles) and scrolled to resize.
	private static double lastTileHeight = 1.0;

	private Border dragged;

	private bool dragTier;

	private Point dragStart;

	private double startX;

	private double startY;

	private void Draggable(Border border, bool tier)
	{
		border.MouseLeftButtonDown += (s, e) =>
		{
			if (!Settings.Instance.editOverlays)
			{
				return;
			}
			dragged = border;
			dragTier = tier;
			dragStart = e.GetPosition(Core.OverlayCanvas);
			startX = tier ? Settings.Instance.tierBadgeOffsetX : Settings.Instance.tileLabelOffsetX;
			startY = tier ? Settings.Instance.tierBadgeOffsetY : Settings.Instance.tileLabelOffsetY;
			border.CaptureMouse();
			e.Handled = true;
		};
		border.MouseMove += (s, e) =>
		{
			if (dragged != border)
			{
				return;
			}
			if (e.LeftButton != MouseButtonState.Pressed)
			{
				EndDrag();
				return;
			}
			Point p = e.GetPosition(Core.OverlayCanvas);
			double dx = (p.X - dragStart.X) / lastTileHeight;
			double dy = (p.Y - dragStart.Y) / lastTileHeight;
			if (dragTier)
			{
				Settings.Instance.tierBadgeOffsetX = Math.Round(startX + dx, 3);
				Settings.Instance.tierBadgeOffsetY = Math.Round(startY + dy, 3);
			}
			else
			{
				Settings.Instance.tileLabelOffsetX = Math.Round(startX + dx, 3);
				Settings.Instance.tileLabelOffsetY = Math.Round(startY + dy, 3);
			}
		};
		border.MouseLeftButtonUp += (s, e) => EndDrag();
		border.PreviewMouseWheel += (s, e) =>
		{
			if (!Settings.Instance.editOverlays)
			{
				return;
			}
			double step = e.Delta > 0 ? 1.1 : 1.0 / 1.1;
			if (tier)
			{
				Settings.Instance.tierIconHeight = Math.Round(Math.Max(0.2, Math.Min(1.2, Settings.Instance.tierIconHeight * step)), 3);
			}
			else
			{
				Settings.Instance.tileLabelScale = Math.Round(Math.Max(0.5, Math.Min(2.5, Settings.Instance.tileLabelScale * step)), 3);
			}
			Settings.Save();
			e.Handled = true;
		};
	}

	private void EndDrag()
	{
		if (dragged != null)
		{
			dragged.ReleaseMouseCapture();
			dragged = null;
			Settings.Save();
		}
	}

	/// <summary>Labels only catch the mouse while overlays are being moved.</summary>
	private void SetEditable()
	{
		bool edit = Settings.Instance.editOverlays;
		foreach (Border b in badges.Concat(tierBadges))
		{
			if (b.IsHitTestVisible != edit)
			{
				b.IsHitTestVisible = edit;
				b.Cursor = edit ? Cursors.SizeAll : null;
				Hearthstone_Deck_Tracker.Utility.Extensions.OverlayExtensions.SetIsOverlayHitTestVisible(b, edit);
			}
		}
	}

	private static Brush Frozen(Color c)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(c);
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	public void Clean()
	{
		foreach (Border item in badges.Concat(tierBadges))
		{
			Core.OverlayCanvas.Children.Remove(item);
		}
		badges.Clear();
		texts.Clear();
		tierBadges.Clear();
		tierTexts.Clear();
		tierImages.Clear();
	}

	public void HideAll(string reason = "unspecified")
	{
		foreach (Border item in badges.Concat(tierBadges))
		{
			item.Visibility = Visibility.Collapsed;
		}
		if (lastShown != 0 || lastHideReason != reason)
		{
			Log.Mmr.Info("Tile badges hidden: " + reason);
			lastShown = 0;
			lastHideReason = reason;
		}
	}

	public void Update(IReadOnlyDictionary<int, string> idToName, IReadOnlyDictionary<string, int> nameToMmr, string region, int myRating)
	{
		if (!Settings.Instance.showTileLabels)
		{
			HideAll("showTileLabels is false");
			return;
		}
		List<Entity> list;
		int id;
		int num;
		try
		{
			list = LeaderboardHeroes();
			id = Core.Game.Player.Id;
			Entity playerEntity = Core.Game.PlayerEntity;
			num = ((playerEntity != null) ? Tag(playerEntity, "NEXT_OPPONENT_PLAYER_ID") : 0);
			int opponentId = Core.Game.Opponent.Id;
			HashSet<int> leaderboardPids = new HashSet<int>(list.Select((Entity h) => Tag(h, "PLAYER_ID")));
			Entity val = ((IEnumerable<Entity>)Core.Game.Entities.Values).FirstOrDefault((Func<Entity, bool>)((Entity e) => e.IsHero && Tag(e, "ZONE") == 1 && Tag(e, "CONTROLLER") == opponentId && leaderboardPids.Contains(Tag(e, "PLAYER_ID"))));
			if (val != null)
			{
				num = Tag(val, "PLAYER_ID");
			}
		}
		catch (InvalidOperationException)
		{
			return;
		}
		bool duos = Core.Game.IsBattlegroundsDuosMatch;
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		double screenRatio = 1.3333333333333333 / (width / height);
		double num2 = (duos ? (height * 0.69 * 0.863 / 8.0) : (height * 0.69 / 8.0));
		double duosSpacing = height * 0.69 * 0.137 / 3.0;
		double fontSize = Math.Max(9.0, num2 * 0.16 * Settings.Instance.tileLabelScale);
		lastTileHeight = Math.Max(1.0, num2);
		SetEditable();
		string text = ((region == "CN") ? "–" : "<8000");
		bool[] used = new bool[8];
		int nextOpponentPlace = 0;
		foreach (Entity item3 in list)
		{
			if (Tag(item3, "PLAYER_ID") == num)
			{
				nextOpponentPlace = RolcsysBGHelper.Game.GameTracker.ScreenPlace(item3);
			}
		}
		Dictionary<int, int> slotOf = new Dictionary<int, int>();
		int num3 = ((!duos) ? 1 : 2);
		foreach (IGrouping<int, Entity> item4 in from h in list
			group h by RolcsysBGHelper.Game.GameTracker.ScreenPlace(h))
		{
			List<Entity> list2 = (from h in item4
				orderby duos ? TagById(h, 2975) : 0 descending, Tag(h, "PLAYER_ID")
				select h).ToList();
			if (Settings.Instance.duosSwapTeammates)
			{
				list2.Reverse();
			}
			if (list2.Count <= num3)
			{
				for (int num4 = 0; num4 < list2.Count; num4++)
				{
					slotOf[list2[num4].Id] = (item4.Key - 1) * num3 + num4;
				}
			}
		}
		if (duos)
		{
			string text2 = string.Join(" | ", from h in list
				where slotOf.ContainsKey(h.Id)
				orderby slotOf[h.Id]
				select string.Format("slot {0}: pid {1} fightsFirst={2}", slotOf[h.Id] + 1, Tag(h, "PLAYER_ID"), TagById(h, 2975)));
			if (text2 != lastDuosOrder)
			{
				lastDuosOrder = text2;
				Log.Mmr.Info("Duos order: " + text2);
			}
		}
		if (Settings.Instance.debugTileLabels)
		{
			for (int num5 = 0; num5 < 8; num5++)
			{
				PlaceBadge(num5, $"T{num5 + 1}", Brushes.Lime, duos, width, height, screenRatio, num2, duosSpacing, fontSize, nextOpponentPlace);
				used[num5] = true;
			}
		}
		bool[] array = new bool[8];
		foreach (Entity item5 in Settings.Instance.debugTileLabels ? new List<Entity>() : list)
		{
			if (!slotOf.TryGetValue(item5.Id, out var value))
			{
				continue;
			}
			int num6 = Tag(item5, "PLAYER_ID");
			if (value < 0 || value >= 8 || used[value] || num6 == 0)
			{
				continue;
			}
			(double tileLeft, double top) tuple = TileGeometry(value, duos, width, height, screenRatio, num2, duosSpacing, nextOpponentPlace);
			double item = tuple.tileLeft;
			double item2 = tuple.top;
			int num7 = Tag(item5, "PLAYER_TECH_LEVEL");
			if (Settings.Instance.showTierBadges && num7 > 0)
			{
				PlaceTierBadge(value, num7, item, item2, num2, fontSize);
				array[value] = true;
			}
			int value2;
			string value3;
			if (num6 == id)
			{
				if (!Settings.Instance.showOwnMmr || myRating <= 0)
				{
					continue;
				}
				value2 = myRating;
			}
			else if (!idToName.TryGetValue(num6, out value3) || string.IsNullOrEmpty(value3) || !nameToMmr.TryGetValue(value3, out value2))
			{
				// Name not found yet (it can load late, or only shows once you fight them): "?" instead of no label,
				// so a missing label never looks like a bug. Nothing before the lobby's ratings are in.
				if (nameToMmr.Count > 0)
				{
					PlaceBadge(value, "?", Theme.Muted, duos, width, height, screenRatio, num2, duosSpacing, fontSize, nextOpponentPlace);
					used[value] = true;
				}
				continue;
			}
			PlaceBadge(value, (value2 > 0) ? value2.ToString("N0") : text, MmrTracker.OldSeason ? Theme.Muted : LeaderBoardPanel.TierFor(value2), duos, width, height, screenRatio, num2, duosSpacing, fontSize, nextOpponentPlace);
			used[value] = true;
		}
		for (int num8 = 0; num8 < 8; num8++)
		{
			if (!used[num8])
			{
				badges[num8].Visibility = Visibility.Collapsed;
			}
			if (!array[num8])
			{
				tierBadges[num8].Visibility = Visibility.Collapsed;
			}
		}
		int num9 = used.Count((bool u) => u);
		bool flag = num9 != lastShown;
		if (flag)
		{
			lastShown = num9;
			lastHideReason = null;
		}
		if (flag || (DateTime.Now - lastDiagnostic).TotalSeconds >= 30.0)
		{
			lastDiagnostic = DateTime.Now;
			string text3 = string.Join(", ", list.Select((Entity h) => string.Format("[place {0} pid {1} id {2}]", Tag(h, "PLAYER_LEADERBOARD_PLACE"), Tag(h, "PLAYER_ID"), h.Id)));
			Border border = badges.FirstOrDefault((Border b) => b.Visibility == Visibility.Visible);
			(flag ? new Action<string>(Log.Mmr.Info) : new Action<string>(Log.Mmr.Debug))(string.Format("Tile badges: showing {0}{1}, duos={2}, canvasVisible={3}, ", num9, flag ? " (changed)" : "", duos, Core.OverlayCanvas.IsVisible) + $"inCanvas={border != null && Core.OverlayCanvas.Children.Contains(border)}, badgeIsVisible={border?.IsVisible}, badgeSize={border?.ActualWidth:0}x{border?.ActualHeight:0}. me={id}, overlay={width:0}x{height:0}, " + "ids=[" + string.Join(", ", idToName.Select((KeyValuePair<int, string> kv) => $"{kv.Key}:{kv.Value}")) + "], heroes=" + text3 + ", badges=[" + string.Join(", ", from i in Enumerable.Range(0, 8)
				where used[i]
				select $"{i + 1}@{Canvas.GetLeft(badges[i]):0},{Canvas.GetTop(badges[i]):0}") + "]");
		}
	}

	private static (double tileLeft, double top) TileGeometry(int index, bool duos, double width, double height, double screenRatio, double tileHeight, double duosSpacing, int nextOpponentPlace)
	{
		double item = (duos ? (height * 0.15 + tileHeight * (double)index + duosSpacing * (double)(index / 2)) : (height * 0.15 + tileHeight * (double)index));
		double num = Settings.Instance.leaderboardColumnX;
		int num2 = (duos ? (index / 2 + 1) : (index + 1));
		if (nextOpponentPlace > 0 && num2 == nextOpponentPlace)
		{
			num += (duos ? Settings.Instance.opponentShiftDuos : Settings.Instance.opponentShiftSolo);
		}
		return (tileLeft: width * screenRatio * num + width * (1.0 - screenRatio) / 2.0, top: item);
	}

	private void PlaceBadge(int index, string label, Brush color, bool duos, double width, double height, double screenRatio, double tileHeight, double duosSpacing, double fontSize, int nextOpponentPlace)
	{
		(double tileLeft, double top) tuple = TileGeometry(index, duos, width, height, screenRatio, tileHeight, duosSpacing, nextOpponentPlace);
		double item = tuple.tileLeft;
		double item2 = tuple.top;
		Border border = badges[index];
		TextBlock textBlock = texts[index];
		textBlock.Text = label;
		textBlock.FontSize = fontSize;
		textBlock.MinWidth = fontSize * 3.3;
		textBlock.Foreground = color;
		border.BorderBrush = color;
		border.Visibility = Visibility.Visible;
		Panel.SetZIndex(border, 1000);
		border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		double num = item + tileHeight / 2.0 + tileHeight * Settings.Instance.tileLabelOffsetX;
		double length = item2 + tileHeight * Settings.Instance.tileLabelOffsetY;
		Canvas.SetLeft(border, num - border.DesiredSize.Width / 2.0);
		Canvas.SetTop(border, length);
	}

	private void PlaceTierBadge(int index, int tier, double tileLeft, double top, double tileHeight, double fontSize)
	{
		Border border = tierBadges[index];
		BitmapSource tierIcon = GetTierIcon(tier);
		if (tierIcon != null)
		{
			Image image = tierImages[index];
			image.Source = tierIcon;
			image.Height = tileHeight * Settings.Instance.tierIconHeight;
			border.Child = image;
			border.Background = Brushes.Transparent;
			border.BorderThickness = new Thickness(0.0);
			border.Padding = new Thickness(0.0);
		}
		else
		{
			tierTexts[index].Text = "★" + tier;
			tierTexts[index].FontSize = fontSize * 0.95;
			border.Child = tierTexts[index];
			border.Background = TierBadgeBg;
			border.BorderThickness = new Thickness(1.0);
			border.Padding = new Thickness(4.0, 0.0, 4.0, 1.0);
		}
		border.Visibility = Visibility.Visible;
		Panel.SetZIndex(border, 1000);
		Canvas.SetLeft(border, tileLeft + tileHeight * Settings.Instance.tierBadgeOffsetX);
		Canvas.SetTop(border, top + tileHeight * Settings.Instance.tierBadgeOffsetY);
	}

	private static BitmapSource GetTierIcon(int tier)
	{
		if (tierIconCache.TryGetValue(tier, out var value))
		{
			return value;
		}
		BitmapSource bitmapImage = RolcsysBGHelper.App.Art.Get($"tier-{tier}.png");
		tierIconCache[tier] = bitmapImage;
		return bitmapImage;
	}

	/// <summary>One hero per player. A knocked-out hero gets a copy that keeps its old place: the real one goes first.</summary>
	internal static List<Entity> LeaderboardHeroes()
	{
		return (from e in Core.Game.Entities.Values
			where e.IsHero && Tag(e, "PLAYER_LEADERBOARD_PLACE") > 0 && Tag(e, "PLAYER_ID") > 0
			group e by Tag(e, "PLAYER_ID") into g
			select g.OrderBy((Entity e) => Tag(e, "COPIED_FROM_ENTITY_ID") > 0).ThenByDescending((Entity e) => e.Id).First()).ToList();
	}

	internal static int TagById(Entity entity, int tagId)
	{
		Tag(entity, "PLAYER_ID");
		return (int)getTagMethod.Invoke(entity, new object[1] { Enum.ToObject(gameTagType, tagId) });
	}

	internal static int Tag(Entity entity, string tagName)
	{
		if (getTagMethod == null)
		{
			getTagMethod = typeof(Entity).GetMethods().First((MethodInfo m) => m.Name == "GetTag" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsEnum);
			gameTagType = getTagMethod.GetParameters()[0].ParameterType;
		}
		if (!tagCache.TryGetValue(tagName, out var value))
		{
			value = (Enum.IsDefined(gameTagType, tagName) ? Enum.Parse(gameTagType, tagName) : null);
			tagCache[tagName] = value;
		}
		if (value == null)
		{
			return 0;
		}
		return (int)getTagMethod.Invoke(entity, new object[1] { value });
	}
}
