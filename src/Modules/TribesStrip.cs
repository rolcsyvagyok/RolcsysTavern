using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

public class TribesStrip
{
	public static readonly Dictionary<string, (string Label, string Icon)> Tribes = new Dictionary<string, (string, string)>
	{
		{
			"BEAST",
			("Beast", "pet")
		},
		{
			"DEMON",
			("Demon", "demon")
		},
		{
			"DRAGON",
			("Dragon", "dragon")
		},
		{
			"ELEMENTAL",
			("Elemental", "elemental")
		},
		{
			"MECHANICAL",
			("Mech", "mech")
		},
		{
			"MURLOC",
			("Murloc", "murloc")
		},
		{
			"NAGA",
			("Naga", "naga")
		},
		{
			"PIRATE",
			("Pirate", "pirate")
		},
		{
			"QUILBOAR",
			("Quilboar", "quilboar")
		},
		{
			"UNDEAD",
			("Undead", "undead")
		},
		{
			"ABERRATION",
			("Aberration", "aberration")
		},
		{
			"ABERRATION_CTHUN",
			("C'Thun Aberration", "aberration")
		},
		{
			"ABERRATION_YSHAARJ",
			("Y'Shaarj Aberration", "aberration")
		}
	};

	public const string CThunAberration = "ABERRATION_CTHUN";

	public const string YShaarjAberration = "ABERRATION_YSHAARJ";

	private const double StripPadding = 6.0;

	private const double TileSize = 46.0;

	private static readonly double TileHeight = 92.0 / Math.Sqrt(3.0);

	private const double Gap = 4.0;

	private const double BannedSize = 25.0;

	private const double BannedGap = 3.0;

	// The theme's colours: favourites in the accent (gold / turquoise / grey), the others with a light rim and a soft accent glow.
	private static Color GoldColor => Theme.GoldColor;

	private static readonly Brush Gold = Theme.Gold;

	private static readonly Brush PlainRim = Theme.Text;

	private static readonly Brush Shade = Frozen(Color.FromArgb(112, 0, 0, 0));

	private static readonly Brush BannedRed = Frozen(Color.FromArgb(208, 236, 105, 105));

	private readonly Border root;

	/// <summary>Where the strip is on the overlay (empty when hidden): the anomaly icon sits after it.</summary>
	public static Rect Bounds { get; private set; } = Rect.Empty;

	private readonly Canvas board;

	private readonly TextBlock caption;

	private readonly StackPanel stack;

	private readonly ScaleTransform scale = new ScaleTransform(1.0, 1.0);

	private List<string> lobby;

	private string shownKey;

	private DateTime lastRead = DateTime.MinValue;

	private bool loggedLobby;

	private bool mouseDown;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	private string downTribe;

	private string downConfirm;

	private Border confirmBar;

	private TextBlock confirmText;

	private string pendingTribe;

	private bool pendingFavourite;

	private DateTime pendingSince;

	private const double ConfirmSeconds = 6.0;

	private static readonly Dictionary<string, ImageBrush> brushes = new Dictionary<string, ImageBrush>();

	private static MethodInfo getAvailableRaces;

	public static string IconFolder => System.IO.Path.Combine(Settings.Folder, "TribeIcons");

	private static bool IsAberration(string race)
	{
		if (!(race == "ABERRATION") && !(race == "ABERRATION_CTHUN"))
		{
			return race == "ABERRATION_YSHAARJ";
		}
		return true;
	}

	private static List<string> Displayed(List<string> races)
	{
		string lobbyDeity = DeityIcon.LobbyDeity;
		string kind = ((lobbyDeity == "CTHUN") ? "ABERRATION_CTHUN" : ((lobbyDeity == "YSHAARJ") ? "ABERRATION_YSHAARJ" : null));
		return races.Select((string r) => (!(r == "ABERRATION") || kind == null) ? r : kind).ToList();
	}

	public TribesStrip()
	{
		board = new Canvas();
		caption = new TextBlock
		{
			FontFamily = new FontFamily("Segoe UI"),
			FontWeight = FontWeights.SemiBold,
			FontSize = 11.0,
			Foreground = PlainRim,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 3.0, 0.0, 0.0),
			Text = " ",
			Opacity = 0.0,
			Effect = new DropShadowEffect
			{
				Color = Colors.Black,
				BlurRadius = 4.0,
				ShadowDepth = 0.0,
				Opacity = 1.0
			}
		};
		stack = new StackPanel();
		stack.Children.Add(board);
		stack.Children.Add(caption);
		stack.Children.Add(BuildConfirmBar());
		root = new Border
		{
			Background = Brushes.Transparent,
			Padding = new Thickness(6.0),
			Child = stack,
			LayoutTransform = scale,
			Visibility = Visibility.Collapsed,
			Cursor = Cursors.Hand
		};
		root.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Game);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		SetScale(Settings.Instance.tribesScale);
		EditMode.Register(root, "Tribes");
	}

	public void Clean()
	{
		EditMode.Unregister(root);
		Core.OverlayCanvas.Children.Remove(root);
	}

	public void Hide()
	{
		root.Visibility = Visibility.Collapsed;
		Bounds = Rect.Empty;
		CloseConfirm();
	}

	private Border BuildConfirmBar()
	{
		confirmText = new TextBlock
		{
			FontFamily = new FontFamily("Segoe UI"),
			FontWeight = FontWeights.SemiBold,
			FontSize = 11.0,
			Foreground = PlainRim,
			TextWrapping = TextWrapping.Wrap,
			TextAlignment = TextAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		stackPanel.Children.Add(ConfirmButton("Yes", "confirm:yes", primary: true));
		stackPanel.Children.Add(ConfirmButton("No", "confirm:no", primary: false));
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(confirmText);
		stackPanel2.Children.Add(stackPanel);
		confirmBar = new Border
		{
			Child = Theme.Shell(new Border
			{
				Child = stackPanel2,
				Padding = new Thickness(8.0, 6.0, 8.0, 7.0)
			}, double.NaN, Theme.Header),
			Background = Brushes.Transparent,
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0),
			Visibility = Visibility.Collapsed
		};
		return confirmBar;
	}

	private static Border ConfirmButton(string text, string tag, bool primary)
	{
		return new Border
		{
			Tag = tag,
			Cursor = Cursors.Hand,
			Background = (primary ? Gold : Frozen(Color.FromArgb(96, byte.MaxValue, byte.MaxValue, byte.MaxValue))),
			CornerRadius = new CornerRadius(2.0),
			Padding = new Thickness(12.0, 2.0, 12.0, 3.0),
			Margin = new Thickness(3.0, 0.0, 3.0, 0.0),
			Child = new TextBlock
			{
				Text = text,
				FontFamily = new FontFamily("Segoe UI"),
				FontWeight = FontWeights.Bold,
				FontSize = 11.0,
				Foreground = (primary ? Theme.OnAccent : Theme.Text)
			}
		};
	}

	private void AskFavourite(string race)
	{
		pendingTribe = race;
		pendingFavourite = !Favourites().Contains(race);
		pendingSince = DateTime.Now;
		confirmText.Text = (pendingFavourite ? ("Favourite " + Label(race) + "?") : ("Remove " + Label(race) + " from favourites?"));
		confirmBar.Visibility = Visibility.Visible;
		caption.Opacity = 0.0;
	}

	private void CloseConfirm()
	{
		pendingTribe = null;
		if (confirmBar != null)
		{
			confirmBar.Visibility = Visibility.Collapsed;
		}
	}

	public void Update()
	{
		// Size changed in the app window: apply it now.
		if (Math.Abs(scale.ScaleX - Settings.Instance.tribesScale) > 0.001)
		{
			SetScale(Settings.Instance.tribesScale);
		}
		if (!Settings.Instance.showTribes)
		{
			Hide();
			return;
		}
		if (!Core.Game.IsBattlegroundsMatch || Core.Game.IsInMenu)
		{
			if (lobby != null)
			{
				Log.Tribes.Debug("left the game, clearing tribes");
				shownKey = null;
			}
			lobby = null;
			loggedLobby = false;
			if (EditMode.Preview("Tribes"))
			{
				ShowSample();
				return;
			}
			shownKey = null;
			Hide();
			return;
		}
		// Tribes are found one by one during the game: keep reading until all 5 are known.
		if ((lobby == null || !RolcsysBGHelper.Game.LobbyTribes.Complete) && (DateTime.Now - lastRead).TotalSeconds >= 1.0)
		{
			lastRead = DateTime.Now;
			lobby = ReadLobbyTribes();
		}
		if (lobby == null || lobby.Count == 0)
		{
			if (EditMode.Preview("Tribes"))
			{
				ShowSample();
			}
			else
			{
				Hide();
			}
			return;
		}
		List<string> list = Displayed(lobby);
		HashSet<string> hashSet = Favourites();
		if (!loggedLobby && RolcsysBGHelper.Game.LobbyTribes.Complete)
		{
			loggedLobby = true;
			List<string> list2 = lobby.Where(hashSet.Contains).Select(Label).ToList();
			Log.Tribes.Info("lobby tribes: " + string.Join(", ", lobby.Select(Label)) + "; favourites in the game: " + ((list2.Count > 0) ? string.Join(", ", list2) : "none"));
		}
		// (The theme's accent is part of the key: the tiles' glow is redrawn when the theme changes.)
		string text = string.Join(",", list) + "|" + string.Join(",", hashSet.OrderBy((string f) => f)) + "|" + Theme.GoldColor;
		if (text != shownKey)
		{
			if (list.Any((string r) => r == "ABERRATION_CTHUN" || r == "ABERRATION_YSHAARJ") && shownKey != null && !shownKey.Contains("ABERRATION_"))
			{
				Log.Tribes.Info("aberrations in this lobby are " + Label(list.First((string r) => r.StartsWith("ABERRATION_"))) + "s");
			}
			shownKey = text;
			Draw(hashSet, list);
		}
		Position();
		try
		{
			Bounds = root.IsVisible ? root.TransformToAncestor(Core.OverlayCanvas).TransformBounds(new Rect(0, 0, root.ActualWidth, root.ActualHeight)) : Rect.Empty;
		}
		catch
		{
			Bounds = Rect.Empty;
		}
		if (pendingTribe != null && (DateTime.Now - pendingSince).TotalSeconds > 6.0)
		{
			CloseConfirm();
		}
		root.Visibility = Visibility.Visible;
	}

	private void ShowSample()
	{
		HashSet<string> hashSet = Favourites();
		List<string> list = Tribes.Keys.Where((string r) => r != "ABERRATION").Take(5).ToList();
		string text = "sample|" + string.Join(",", hashSet.OrderBy((string f) => f)) + "|" + Theme.GoldColor;
		if (text != shownKey)
		{
			shownKey = text;
			Draw(hashSet, list);
		}
		Position();
		root.Visibility = Visibility.Visible;
	}

	private void Draw(HashSet<string> favourites, List<string> lobby)
	{
		board.Children.Clear();
		caption.Opacity = 0.0;
		List<string> list = lobby.Where(favourites.Contains).OrderBy(Label).ToList();
		List<string> list2 = lobby.Where((string r) => !favourites.Contains(r)).OrderBy(Label).ToList();
		int num = Math.Max(list.Count, (lobby.Count + 1) / 2);
		List<string> list3 = list.Concat(list2).Take(num).ToList();
		List<string> list4 = list2.Skip(num - list.Count).ToList();
		double step = 50.0;
		double num2 = TileHeight * 0.75 + 3.48;
		double topWidth = (double)list3.Count * step - 4.0;
		double bottomWidth = (double)list4.Count * step - 4.0;
		bool flag = list4.Count > 0 && (list3.Count - list4.Count) % 2 == 0;
		double num3 = Math.Max(topWidth, bottomWidth) + ((flag && list4.Count == list3.Count) ? (step / 2.0) : 0.0);
		bool dim = list.Count > 0;
		PlaceRow(list3, 0.0, topWidth, 0.0);
		if (list4.Count > 0)
		{
			PlaceRow(list4, num2, bottomWidth, flag ? (step / 2.0) : 0.0);
		}
		double num4 = ((list4.Count > 0) ? (num2 + TileHeight) : TileHeight);
		// Which tribes are out of the lobby is only known once all of its tribes are found.
		bool complete = RolcsysBGHelper.Game.LobbyTribes.Complete || shownKey == null || shownKey.StartsWith("sample", StringComparison.Ordinal);
		List<string> list5 = (from r in (complete ? BannedCandidates(lobby) : Enumerable.Empty<string>())
			orderby (!favourites.Contains(r)) ? 1 : 0
			select r).ThenBy(Label).ToList();
		if (list5.Count > 0)
		{
			double num5 = (double)list5.Count * 28.0 - 3.0;
			num3 = Math.Max(num3, num5);
			double num6 = (num3 - num5) / 2.0;
			double num7 = num4 + 8.0;
			foreach (string item in list5)
			{
				FrameworkElement element = MakeBannedTile(item, favourites.Contains(item));
				Canvas.SetLeft(element, num6);
				Canvas.SetTop(element, num7);
				board.Children.Add(element);
				num6 += 28.0;
			}
			num4 = num7 + 25.0;
			double num8 = (num3 - Math.Max(topWidth, bottomWidth) - ((flag && list4.Count == list3.Count) ? (step / 2.0) : 0.0)) / 2.0;
			if (num8 > 0.0)
			{
				foreach (UIElement child in board.Children)
				{
					if (child is FrameworkElement { Width: 46.0 } frameworkElement)
					{
						Canvas.SetLeft(frameworkElement, Canvas.GetLeft(frameworkElement) + num8);
					}
				}
			}
		}
		board.Width = num3;
		board.Height = num4;
		stack.Width = Math.Max(num3, 248.0);
		board.HorizontalAlignment = HorizontalAlignment.Center;
		void PlaceRow(List<string> races, double y, double rowWidth, double shift)
		{
			double num9 = (Math.Max(topWidth, bottomWidth) - rowWidth) / 2.0 + shift;
			foreach (string race in races)
			{
				FrameworkElement element2 = MakeTile(race, favourites.Contains(race), dim);
				Canvas.SetLeft(element2, num9);
				Canvas.SetTop(element2, y);
				board.Children.Add(element2);
				num9 += step;
			}
		}
	}

	private static PointCollection HexPoints(double w, double h, double inset)
	{
		return new PointCollection
		{
			new Point(w / 2.0, inset),
			new Point(w - inset, h / 4.0 + inset / 2.0),
			new Point(w - inset, h * 3.0 / 4.0 - inset / 2.0),
			new Point(w / 2.0, h - inset),
			new Point(inset, h * 3.0 / 4.0 - inset / 2.0),
			new Point(inset, h / 4.0 + inset / 2.0)
		};
	}

	private FrameworkElement MakeBannedTile(string race, bool favourite)
	{
		Grid grid = new Grid
		{
			Width = 25.0,
			Height = 25.0,
			Tag = race,
			Opacity = 0.85
		};
		grid.Children.Add(new Ellipse
		{
			Fill = Shade
		});
		grid.Children.Add(new Ellipse
		{
			Fill = IconBrush(race),
			Margin = new Thickness(1.5)
		});
		grid.Children.Add(new Ellipse
		{
			Margin = new Thickness(0.6),
			Stroke = (favourite ? Gold : PlainRim),
			StrokeThickness = 1.0,
			Opacity = (favourite ? 0.9 : 0.6)
		});
		grid.Children.Add(new Line
		{
			X1 = 4.0,
			Y1 = 21.0,
			X2 = 21.0,
			Y2 = 4.0,
			Stroke = BannedRed,
			StrokeThickness = 1.6,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round
		});
		HoverCaption(grid, Label(race));
		return grid;
	}

	private void HoverCaption(FrameworkElement tile, string text)
	{
		tile.MouseEnter += delegate
		{
			caption.Text = text;
			caption.Opacity = 1.0;
		};
		tile.MouseLeave += delegate
		{
			caption.Opacity = 0.0;
		};
	}

	private FrameworkElement MakeTile(string race, bool favourite, bool dim)
	{
		Grid grid = new Grid
		{
			Width = 46.0,
			Height = TileHeight,
			Tag = race
		};
		HoverCaption(grid, Label(race));
		grid.Children.Add(new Polygon
		{
			Points = HexPoints(46.0, TileHeight, 0.0),
			Fill = Shade
		});
		grid.Children.Add(new Polygon
		{
			Points = HexPoints(46.0, TileHeight, 2.5),
			Fill = IconBrush(race)
		});
		Polygon element = new Polygon
		{
			Points = HexPoints(46.0, TileHeight, 1.2),
			Stroke = (favourite ? Gold : PlainRim),
			StrokeThickness = (favourite ? 2.4 : 1.6),
			StrokeLineJoin = PenLineJoin.Round,
			Effect = new DropShadowEffect
			{
				Color = GoldColor,
				BlurRadius = (favourite ? 14 : 8),
				ShadowDepth = 0.0,
				Opacity = (favourite ? 1.0 : 0.35)
			}
		};
		grid.Children.Add(element);
		grid.Opacity = ((favourite || !dim) ? 1.0 : 0.72);
		return grid;
	}

	internal static ImageBrush IconBrush(string race)
	{
		if (brushes.TryGetValue(race, out var value))
		{
			return value;
		}
		if (race == "ABERRATION_CTHUN" || race == "ABERRATION_YSHAARJ")
		{
			ImageBrush imageBrush = DeityIcon.ArtBrush((race == "ABERRATION_CTHUN") ? "BGFYM_000" : "BGFYM_011");
			if (imageBrush != null)
			{
				brushes[race] = imageBrush;
				return imageBrush;
			}
		}
		string text = Label(race).ToLowerInvariant();
		ImageBrush imageBrush2 = null;
		try
		{
			string text2 = System.IO.Path.Combine(IconFolder, text + ".png");
			BitmapImage bitmapImage = null;
			if (File.Exists(text2))
			{
				bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.UriSource = new Uri(text2);
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.EndInit();
				Log.Tribes.Debug(text + ": icon from " + text2);
			}
			else
			{
				Stream manifestResourceStream = typeof(TribesStrip).Assembly.GetManifestResourceStream("BGCompanion.TribeIcons." + text + ".png");
				if (manifestResourceStream != null)
				{
					bitmapImage = new BitmapImage();
					bitmapImage.BeginInit();
					bitmapImage.StreamSource = manifestResourceStream;
					bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
					bitmapImage.EndInit();
					manifestResourceStream.Dispose();
				}
			}
			if (bitmapImage != null)
			{
				bitmapImage.Freeze();
				imageBrush2 = new ImageBrush(bitmapImage)
				{
					Stretch = Stretch.UniformToFill
				};
				imageBrush2.Freeze();
				brushes[race] = imageBrush2;
				return imageBrush2;
			}
		}
		catch (Exception ex)
		{
			Log.Tribes.Warn(text + ": icon could not be loaded, using card art: " + ex.Message);
		}
		// No bundled icon for this tribe (Mech, Aberration...): use the art of one of its tier 1 minions.
		try
		{
			string tribe = race.StartsWith("ABERRATION", StringComparison.Ordinal) ? "ABERRATION" : race;
			var card = RolcsysBGHelper.Game.CardDb.All.Where((Hearthstone_Deck_Tracker.Hearthstone.Card c) => c.IsBaconPoolMinion && c.Races.Length == 1 && c.Races[0] == tribe)
				.OrderBy((Hearthstone_Deck_Tracker.Hearthstone.Card c) => c.TechLevel).ThenBy((Hearthstone_Deck_Tracker.Hearthstone.Card c) => c.DbfId).FirstOrDefault();
			imageBrush2 = (card == null) ? null : DeityIcon.ArtBrush(card.Id);
			if (imageBrush2 == null)
			{
				// card data not loaded yet: try again later
				return null;
			}
		}
		catch (Exception ex2)
		{
			Log.Tribes.Warn("icon for " + race + " not available: " + ex2.Message);
			imageBrush2 = null;
		}
		brushes[race] = imageBrush2;
		return imageBrush2;
	}

	private void Position()
	{
		Settings instance = Settings.Instance;
		double height = ((FrameworkElement)(object)Core.OverlayWindow).Height;
		double width = ((FrameworkElement)(object)Core.OverlayWindow).Width;
		double length = ((instance.tribesLeft >= 0.0) ? instance.tribesLeft : (width / 2.0 - height * 0.55));
		double length2 = ((instance.tribesTop >= 0.0) ? instance.tribesTop : (height * 0.02));
		Canvas.SetLeft(root, length);
		Canvas.SetTop(root, length2);
		Panel.SetZIndex(root, 1000);
	}

	private void SetScale(double ratio)
	{
		ratio = Math.Max(0.5, Math.Min(ratio, 2.5));
		scale.ScaleX = ratio;
		scale.ScaleY = ratio;
	}

	private void OnDown(object sender, MouseButtonEventArgs e)
	{
		mouseDown = true;
		dragging = false;
		downMouse = e.GetPosition(Core.OverlayCanvas);
		downPos = new Point(Canvas.GetLeft(root), Canvas.GetTop(root));
		downTribe = TribeUnder(e.OriginalSource as DependencyObject);
		downConfirm = ConfirmUnder(e.OriginalSource as DependencyObject);
		root.CaptureMouse();
		e.Handled = true;
	}

	private void OnMove(object sender, MouseEventArgs e)
	{
		if (!mouseDown)
		{
			return;
		}
		if (e.LeftButton != MouseButtonState.Pressed)
		{
			EndMouse();
			return;
		}
		Point position = e.GetPosition(Core.OverlayCanvas);
		if (!dragging && Settings.Instance.editOverlays && (Math.Abs(position.X - downMouse.X) > 4.0 || Math.Abs(position.Y - downMouse.Y) > 4.0))
		{
			dragging = true;
		}
		if (dragging)
		{
			Point point = EditMode.Snap(root, Math.Max(0.0, downPos.X + position.X - downMouse.X), Math.Max(0.0, downPos.Y + position.Y - downMouse.Y), Canvas.GetLeft(root), Canvas.GetTop(root));
			Settings.Instance.tribesLeft = Math.Max(0.0, point.X);
			Settings.Instance.tribesTop = Math.Max(0.0, point.Y);
			Position();
		}
	}

	private void OnUp(object sender, MouseButtonEventArgs e)
	{
		if (mouseDown)
		{
			bool num = dragging;
			EndMouse();
			if (num)
			{
				Settings.Save();
				Log.Tribes.Debug($"moved to {Settings.Instance.tribesLeft:0},{Settings.Instance.tribesTop:0}");
			}
			else if (downConfirm == "yes" && pendingTribe != null)
			{
				SetFavourite(pendingTribe, pendingFavourite);
				CloseConfirm();
				shownKey = null;
			}
			else if (downConfirm == "no")
			{
				Log.Tribes.Debug("kept " + Label(pendingTribe ?? "") + " as it was");
				CloseConfirm();
			}
			else if (downTribe != null)
			{
				AskFavourite(downTribe);
			}
			e.Handled = true;
		}
	}

	private void EndMouse()
	{
		mouseDown = false;
		dragging = false;
		root.ReleaseMouseCapture();
	}

	private void OnWheel(object sender, MouseWheelEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			SetScale(EditMode.SnapScale(root, scale.ScaleX, scale.ScaleX + ((e.Delta > 0) ? 0.1 : (-0.1))));
			Settings.Instance.tribesScale = scale.ScaleX;
			Settings.Save();
			e.Handled = true;
		}
	}

	private static string ConfirmUnder(DependencyObject source)
	{
		while (source != null)
		{
			if (source is FrameworkElement { Tag: string tag } && tag.StartsWith("confirm:"))
			{
				return tag.Substring(8);
			}
			source = ((source is Visual) ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source));
		}
		return null;
	}

	private static string TribeUnder(DependencyObject source)
	{
		while (source != null)
		{
			if (source is FrameworkElement { Tag: string tag } && Tribes.ContainsKey(tag))
			{
				return tag;
			}
			source = ((source is Visual) ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source));
		}
		return null;
	}

	public static HashSet<string> Favourites()
	{
		HashSet<string> hashSet = new HashSet<string>((from t in (Settings.Instance.favouriteTribes ?? "").Split(new char[3] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
			select Normalize(t.Trim().ToUpperInvariant())).Where(Tribes.ContainsKey));
		if (hashSet.Contains("ABERRATION"))
		{
			hashSet.Add("ABERRATION_CTHUN");
			hashSet.Add("ABERRATION_YSHAARJ");
		}
		if (hashSet.Contains("ABERRATION_CTHUN") || hashSet.Contains("ABERRATION_YSHAARJ"))
		{
			hashSet.Add("ABERRATION");
		}
		return hashSet;
	}

	private static IEnumerable<string> BannedCandidates(List<string> lobby)
	{
		bool hasAny = lobby.Any(IsAberration);
		return Tribes.Keys.Where((string r) => !lobby.Contains(r) && (!IsAberration(r) || (r == "ABERRATION" && !hasAny)));
	}

	private static string Normalize(string race)
	{
		if (!(race == "PET"))
		{
			return race;
		}
		return "BEAST";
	}

	public static void SetFavourite(string race, bool favourite)
	{
		HashSet<string> hashSet = Favourites();
		string[] array = ((!(race == "ABERRATION")) ? new string[1] { race } : new string[2] { "ABERRATION_CTHUN", "ABERRATION_YSHAARJ" });
		foreach (string item in array)
		{
			if (favourite)
			{
				hashSet.Add(item);
			}
			else
			{
				hashSet.Remove(item);
			}
		}
		hashSet.Remove("ABERRATION");
		Settings.Instance.favouriteTribes = string.Join(",", hashSet.OrderBy((string f) => f));
		Settings.Save();
		Log.Tribes.Info((favourite ? "favourited" : "unfavourited") + " " + Label(race) + "; favourites: " + ((hashSet.Count > 0) ? string.Join(", ", hashSet.Select(Label)) : "none"));
	}

	public static string Label(string race)
	{
		if (!Tribes.TryGetValue(race, out (string, string) value))
		{
			return race;
		}
		return value.Item1;
	}

	private static List<string> ReadLobbyTribes()
	{
		try
		{
			if (getAvailableRaces == null)
			{
				getAvailableRaces = typeof(Core).Assembly.GetType("Hearthstone_Deck_Tracker.Hearthstone.BattlegroundsUtils")?.GetMethods(BindingFlags.Static | BindingFlags.Public).FirstOrDefault((MethodInfo m) => m.Name == "GetAvailableRaces" && m.GetParameters().Length == 0);
				if (getAvailableRaces == null)
				{
					Log.Tribes.Warn("HDT's BattlegroundsUtils.GetAvailableRaces not found");
					return null;
				}
			}
			if (!(getAvailableRaces.Invoke(null, null) is IEnumerable source))
			{
				return null;
			}
			List<string?> source2 = (from object r in source
				select r.ToString()).ToList();
			List<string> list = source2.Select(Normalize).Where(Tribes.ContainsKey).Distinct()
				.ToList();
			List<string> list2 = source2.Where((string r) => !Tribes.ContainsKey(Normalize(r))).ToList();
			if (list2.Count > 0)
			{
				Log.Tribes.Warn("unknown tribe(s) from HDT, not shown: " + string.Join(", ", list2));
			}
			return (list.Count > 0) ? list : null;
		}
		catch (Exception ex)
		{
			Log.Tribes.Debug("tribes not readable yet: " + ex.GetBaseException().Message);
			return null;
		}
	}

	private static Brush Frozen(Color c)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(c);
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
}
