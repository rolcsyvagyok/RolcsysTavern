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
		},
		{
			"ABERRATION_NZOTH",
			("N'Zoth Aberration", "aberration")
		}
	};

	public const string CThunAberration = "ABERRATION_CTHUN";

	public const string YShaarjAberration = "ABERRATION_YSHAARJ";

	public const string NZothAberration = "ABERRATION_NZOTH";

	/// <summary>Aberrations by the lobby's Old God, with the card whose art is the logo.</summary>
	private static readonly Dictionary<string, string> GodCards = new Dictionary<string, string>
	{
		{ CThunAberration, DeityIcon.CThunCardId },
		{ YShaarjAberration, DeityIcon.YShaarjCardId },
		{ NZothAberration, DeityIcon.NZothCardId }
	};

	private const double TileSize = 46.0;

	private const double Gap = 4.0;

	private const double BannedSize = 25.0;

	private const double BannedGap = 3.0;

	// The theme's colours: favourites in the accent (gold / turquoise / grey), the others with a light rim and a soft accent glow.
	private static Color GoldColor => Theme.GoldColor;

	private static readonly Brush Gold = Theme.Gold;

	private static readonly Brush PlainRim = Theme.Text;

	private static readonly Brush Shade = Frozen(Color.FromArgb(112, 0, 0, 0));

	private static readonly Brush RingEdge = Frozen(Color.FromRgb(32, 24, 22));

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

	/// <summary>The app's tribe list when <see cref="lobby"/> was read from it.</summary>
	private string readTribes;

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

	public static string IconFolder => System.IO.Path.Combine(Settings.Folder, "TribeIcons");

	private static bool IsAberration(string race)
	{
		return race == "ABERRATION" || GodCards.ContainsKey(race);
	}

	private static List<string> Displayed(List<string> races)
	{
		string lobbyDeity = DeityIcon.LobbyDeity;
		string kind = (lobbyDeity == null) ? null : "ABERRATION_" + lobbyDeity;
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
		// Tribes are found one by one during the game: follow the list whenever it changes. (Stopping once it was
		// complete kept a short list all game when the last tribes came in between two reads.)
		string seen = string.Join(",", RolcsysBGHelper.Game.LobbyTribes.Seen);
		if (lobby == null || seen != readTribes)
		{
			readTribes = seen;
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
			if (list.Any(GodCards.ContainsKey) && shownKey != null && !shownKey.Contains("ABERRATION_"))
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

	/// <summary>One row of medallions (favourites first), the banned tribes small below it.</summary>
	private void Draw(HashSet<string> favourites, List<string> lobby)
	{
		board.Children.Clear();
		caption.Opacity = 0.0;
		bool dim = lobby.Any(favourites.Contains);
		// Which tribes are out of the lobby is only known once all of its tribes are found.
		bool complete = RolcsysBGHelper.Game.LobbyTribes.Complete || shownKey == null || shownKey.StartsWith("sample", StringComparison.Ordinal);
		List<FrameworkElement> tiles = Sorted(lobby).Select(r => MakeTile(r, favourites.Contains(r), dim)).ToList();
		List<FrameworkElement> banned = Sorted(complete ? BannedCandidates(lobby) : Enumerable.Empty<string>()).Select(r => MakeBannedTile(r, favourites.Contains(r))).ToList();
		double width = Math.Max(RowWidth(tiles.Count, TileSize, Gap), RowWidth(banned.Count, BannedSize, BannedGap));
		PlaceRow(tiles, 0.0, TileSize, Gap);
		PlaceRow(banned, TileSize + 8.0, BannedSize, BannedGap);
		board.Width = width;
		board.Height = banned.Count > 0 ? TileSize + 8.0 + BannedSize : TileSize;
		stack.Width = Math.Max(width, 248.0);
		board.HorizontalAlignment = HorizontalAlignment.Center;

		IEnumerable<string> Sorted(IEnumerable<string> races) => races.OrderBy(r => favourites.Contains(r) ? 0 : 1).ThenBy(Label);

		double RowWidth(int count, double size, double gap) => Math.Max(0.0, count * (size + gap) - gap);

		void PlaceRow(List<FrameworkElement> row, double y, double size, double gap)
		{
			double x = (width - RowWidth(row.Count, size, gap)) / 2.0;
			foreach (FrameworkElement tile in row)
			{
				Canvas.SetLeft(tile, x);
				Canvas.SetTop(tile, y);
				board.Children.Add(tile);
				x += size + gap;
			}
		}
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

	/// <summary>A round medallion like the game's own type buttons: the logo in a metal ring; a favourite's ring is in the accent and glows.</summary>
	private FrameworkElement MakeTile(string race, bool favourite, bool dim)
	{
		Grid grid = new Grid
		{
			Width = TileSize,
			Height = TileSize,
			Tag = race
		};
		HoverCaption(grid, Label(race));
		grid.Children.Add(new Ellipse
		{
			Fill = favourite ? Gold : Theme.Metal,
			Stroke = RingEdge,
			StrokeThickness = 1.0,
			Effect = new DropShadowEffect
			{
				Color = favourite ? GoldColor : Colors.Black,
				BlurRadius = (favourite ? 14 : 6),
				ShadowDepth = 0.0,
				Opacity = (favourite ? 1.0 : 0.7)
			}
		});
		grid.Children.Add(new Ellipse
		{
			Fill = IconBrush(race),
			Margin = new Thickness(4.0),
			Stroke = RingEdge,
			StrokeThickness = 1.2
		});
		grid.Opacity = ((favourite || !dim) ? 1.0 : 0.8);
		return grid;
	}

	internal static ImageBrush IconBrush(string race)
	{
		if (brushes.TryGetValue(race, out var value))
		{
			return value;
		}
		if (GodCards.TryGetValue(race, out string godCard))
		{
			ImageBrush imageBrush = DeityIcon.ArtBrush(godCard);
			if (imageBrush != null)
			{
				brushes[race] = imageBrush;
				return imageBrush;
			}
		}
		string text = IsAberration(race) ? "aberration" : Label(race).ToLowerInvariant();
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
		// No bundled icon for this tribe (one added by a new patch): use the art of one of its tier 1 minions.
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
		double height = Core.OverlayWindow.ViewHeight;
		double width = Core.OverlayWindow.ViewWidth;
		double length = ((instance.tribesLeft >= 0.0) ? instance.tribesLeft : (width / 2.0 - height * 0.55));
		double length2 = ((instance.tribesTop >= 0.0) ? instance.tribesTop : (height * 0.02));
		Canvas.SetLeft(root, OverlayLayout.KeepIn(root, length));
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
			hashSet.UnionWith(GodCards.Keys);
		}
		if (hashSet.Overlaps(GodCards.Keys))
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
		string[] array = ((!(race == "ABERRATION")) ? new string[1] { race } : GodCards.Keys.ToArray());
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
		// Our own list (memory, else minions seen), the same one Update watches for changes.
		try
		{
			List<string> source2 = RolcsysBGHelper.Game.LobbyTribes.Seen.ToList();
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
