using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

public class SessionPanel
{
	private static readonly Brush Body = Frozen("#2E3235");

	private static readonly Brush HeaderBg = Frozen("#1C2022");

	private static readonly Brush Line = Frozen("#4A5256");

	private static readonly Brush RowBg = Frozen("#AA000000");

	private static readonly Brush RowHover = Theme.RowHover;

	private static readonly Brush Win = Frozen("#6DEB6C");

	private static readonly Brush Loss = Frozen("#EC6969");

	private static readonly Brush DeltaUp = Frozen("#8BD286");

	private static readonly Brush White = Frozen("#FFFFFF");

	private static readonly Brush Gold = Theme.Gold;

	private const int MaxGames = 8;

	private readonly HearthstoneTextBlock startText = Big("0");

	private readonly HearthstoneTextBlock currentText = Big("0");

	private HearthstoneTextBlock titleText;

	private readonly HearthstoneTextBlock deltaText;

	private readonly StackPanel gamesList = new StackPanel();

	private readonly Grid columnHeader;

	private readonly StackPanel emptyState;

	private readonly Grid summary;

	private readonly HearthstoneTextBlock gamesValue = SummaryValue();

	private readonly HearthstoneTextBlock topValue = SummaryValue();

	private readonly HearthstoneTextBlock avgValue = SummaryValue();

	private readonly HearthstoneTextBlock streakValue = SummaryValue();

	private readonly TextBlock topLabel = SummaryLabel("top 4");

	private readonly TextBlock streakLabel = SummaryLabel("streak");

	private readonly ScaleTransform scale = new ScaleTransform(1.0, 1.0);

	private readonly ScaleTransform detailsScale = new ScaleTransform(1.0, 1.0);

	private readonly Border root;

	private readonly Border details;

	private bool closed;

	private FrameworkElement dragHandle;

	private bool dragging;

	private Point dragMouse;

	private Point dragPos;

	private Grid hoveredRow;

	public event Action Closed;

	public SessionPanel()
	{
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Expected O, but got Unknown
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_010d: Expected O, but got Unknown
		//IL_0112: Expected O, but got Unknown
		HearthstoneTextBlock val = new HearthstoneTextBlock
		{
			Text = "",
			FontSize = 14.0
		};
		((FrameworkElement)val).VerticalAlignment = VerticalAlignment.Center;
		((FrameworkElement)val).Margin = new Thickness(6.0, 0.0, 2.0, 0.0);
		deltaText = val;
		StackPanel stackPanel = new StackPanel();
		Grid element = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition(),
				new ColumnDefinition()
			},
			Children = 
			{
				(UIElement)Column("Start", startText, 0, leftLine: false),
				(UIElement)Column("Current", currentText, 1, leftLine: true)
			}
		};
		stackPanel.Children.Add(element);
		summary = new Grid
		{
			Background = RowBg,
			Visibility = Visibility.Collapsed
		};
		for (int i = 0; i < 4; i++)
		{
			summary.ColumnDefinitions.Add(new ColumnDefinition());
		}
		summary.Children.Add(SummaryCell(gamesValue, SummaryLabel("games"), 0));
		summary.Children.Add(SummaryCell(topValue, topLabel, 1));
		summary.Children.Add(SummaryCell(avgValue, SummaryLabel("avg place"), 2));
		summary.Children.Add(SummaryCell(streakValue, streakLabel, 3));
		stackPanel.Children.Add(new Border
		{
			Child = summary,
			BorderBrush = Line,
			BorderThickness = new Thickness(0.0, 1.0, 0.0, 0.0)
		});
		stackPanel.Children.Add(SubHeader("Latest Games"));
		columnHeader = RowColumns();
		columnHeader.Width = 256.0;
		columnHeader.Margin = new Thickness(1.0, 2.0, 1.0, 2.0);
		TextBlock element2 = Small("Hero", double.NaN, HorizontalAlignment.Left, new Thickness(8.0, 0.0, 0.0, 0.0));
		TextBlock element3 = Small("Place", double.NaN, HorizontalAlignment.Center, new Thickness(0.0));
		TextBlock element4 = Small("MMR", double.NaN, HorizontalAlignment.Center, new Thickness(0.0));
		Grid.SetColumn(element3, 1);
		Grid.SetColumn(element4, 2);
		columnHeader.Children.Add(element2);
		columnHeader.Children.Add(element3);
		columnHeader.Children.Add(element4);
		stackPanel.Children.Add(columnHeader);
		stackPanel.Children.Add(gamesList);
		emptyState = new StackPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 10.0)
		};
		emptyState.Children.Add(new TextBlock
		{
			Text = "No games played this session.",
			Foreground = White,
			Opacity = 0.7,
			FontSize = 12.0,
			HorizontalAlignment = HorizontalAlignment.Center
		});
		emptyState.Children.Add(new TextBlock
		{
			Text = $"Latest {8} games will appear here.",
			Foreground = White,
			Opacity = 0.7,
			FontSize = 12.0,
			HorizontalAlignment = HorizontalAlignment.Center
		});
		stackPanel.Children.Add(emptyState);
		stackPanel.Children.Add(new Border
		{
			Height = 4.0
		});
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel2.Children.Add((UIElement)(object)deltaText);
		Border border = Theme.LabelButton(Theme.BarChartIcon(10.0), "Stats", delegate
		{
			try
			{
				StatsPage.Open();
			}
			catch (Exception ex)
			{
				Log.Session.Error("open stats page failed", ex);
			}
		});
		border.ToolTip = "Open the stats page (match history, heroes, lobbies)";
		border.Margin = new Thickness(6.0, 0.0, 5.0, 0.0);
		stackPanel2.Children.Add(border);
		Grid modeSwitch = Theme.RoundButton("\ue8ab", 20.0, delegate
		{
			SessionData.ManualDuos = !SessionData.CurrentDuos;
			Log.Session.Info("panel switched to " + (SessionData.ManualDuos == true ? "Duos" : "Solo"));
		});
		modeSwitch.ToolTip = "Switch between Solo and Duos (your next game switches it by itself)";
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)modeSwitch, true);
		modeSwitch.Margin = new Thickness(0.0, 0.0, 4.0, 0.0);
		stackPanel2.Children.Add(modeSwitch);
		// ✕: hides the panel (sessionWindowOpen off; comes back from the ⚙ menu, "Match history").
		stackPanel2.Children.Add(Hiding.HeaderButton("Match history", Close));
		FrameworkElement header;
		FrameworkElement child = Theme.Frame("MMR", stackPanel, out header, stackPanel2, 260.0);
		titleText = ((header as Border)?.Child as Grid)?.Children.OfType<HearthstoneTextBlock>().FirstOrDefault();
		header.MouseLeftButtonDown += OnDragStart;
		root = new Border
		{
			Background = Brushes.Transparent,
			Child = child,
			LayoutTransform = scale,
			Visibility = Visibility.Collapsed
		};
		root.MouseMove += OnDragMove;
		root.MouseLeftButtonUp += OnDragEnd;
		root.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
		{
			if (Settings.Instance.editOverlays)
			{
				SetScale(EditMode.SnapScale(root, scale.ScaleX, scale.ScaleX + ((e.Delta > 0) ? 0.1 : (-0.1))));
				Settings.Instance.sessionScale = scale.ScaleX;
				Settings.Save();
				e.Handled = true;
			}
		};
		details = new Border
		{
			Background = Brushes.Transparent,
			LayoutTransform = detailsScale,
			Visibility = Visibility.Collapsed,
			IsHitTestVisible = false
		};
		Core.OverlayCanvas.Children.Add(root);
		// last in the column, so the in-game panels keep their place
		OverlayLayout.Register(root, OverlayScene.All, 4);
		Core.OverlayCanvas.Children.Add(details);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		Panel.SetZIndex(root, 1001);
		Panel.SetZIndex(details, 1002);
		SetScale(Settings.Instance.sessionScale);
		ShowGames(null);
		EditMode.Register(root, "Match history");
	}

	public void Update()
	{
		// Size changed in the app window: apply it now.
		if (Math.Abs(scale.ScaleX - Settings.Instance.sessionScale) > 0.001)
		{
			SetScale(Settings.Instance.sessionScale);
		}
		if (closed)
		{
			return;
		}
		if (!InBattlegrounds())
		{
			root.Visibility = Visibility.Collapsed;
			HideDetails();
			return;
		}
		if (!dragging)
		{
			Position();
		}
		root.Visibility = Visibility.Visible;
	}

	public void Hide()
	{
		root.Visibility = Visibility.Collapsed;
		HideDetails();
	}

	public void Close()
	{
		if (!closed)
		{
			closed = true;
			EditMode.Unregister(root);
			Core.OverlayCanvas.Children.Remove(root);
			Core.OverlayCanvas.Children.Remove(details);
			this.Closed?.Invoke();
		}
	}

	private static bool InBattlegrounds()
	{
		try
		{
			GameV2 game = Core.Game;
			if (game.IsBattlegroundsMatch && !game.IsInMenu)
			{
				return true;
			}
			return ((object)game).GetType().GetProperty("CurrentMode")?.GetValue(game)?.ToString() == "BACON";
		}
		catch
		{
			return false;
		}
	}

	private void Position()
	{
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		double num = root.ActualWidth * scale.ScaleX;
		double num2 = root.ActualHeight * scale.ScaleY;
		double val = ((Settings.Instance.sessionOverlayLeft >= 0.0) ? Settings.Instance.sessionOverlayLeft : (height * 0.02));
		double val2 = ((Settings.Instance.sessionOverlayTop >= 0.0) ? Settings.Instance.sessionOverlayTop : (height * 0.3));
		if (num <= 0.0)
		{
			num = 240.0 * scale.ScaleX;
		}
		if (num2 <= 0.0)
		{
			num2 = 200.0 * scale.ScaleY;
		}
		val = Math.Max(0.0, Math.Min(val, Math.Max(0.0, width - num)));
		val2 = Math.Max(0.0, Math.Min(val2, Math.Max(0.0, height - num2)));
		Canvas.SetLeft(root, val);
		Canvas.SetTop(root, val2);
	}

	private void ShowDetails(SessionGame g, Grid row)
	{
		row.Background = RowHover;
		try
		{
			details.Child = Theme.Shell(new Border
			{
				Padding = new Thickness(10.0, 8.0, 10.0, 10.0),
				Child = GameTooltipContent(g)
			}, double.NaN, Theme.Header);
		}
		catch (Exception ex)
		{
			Log.Session.Error("could not show the game's boards", ex);
			return;
		}
		details.Visibility = Visibility.Visible;
		details.UpdateLayout();
		double width = Core.OverlayWindow.ViewWidth;
		double height = Core.OverlayWindow.ViewHeight;
		double left = Canvas.GetLeft(root);
		double top = Canvas.GetTop(root);
		double num = root.ActualWidth * scale.ScaleX;
		double num2 = details.ActualWidth * scale.ScaleX;
		double num3 = details.ActualHeight * scale.ScaleY;
		double num4 = left + num + 6.0;
		if (num4 + num2 > width)
		{
			num4 = Math.Max(0.0, left - num2 - 6.0);
		}
		double num5 = row.TranslatePoint(new Point(0.0, 0.0), root).Y * scale.ScaleY;
		double length = Math.Max(0.0, Math.Min(top + num5 - 10.0, height - num3));
		Canvas.SetLeft(details, num4);
		Canvas.SetTop(details, length);
		hoveredRow = row;
	}

	private void HideDetails()
	{
		details.Visibility = Visibility.Collapsed;
		if (hoveredRow != null)
		{
			hoveredRow.Background = RowBg;
			hoveredRow = null;
		}
	}

	private static FrameworkElement GameTooltipContent(SessionGame g)
	{
		StackPanel stackPanel = new StackPanel
		{
			MinWidth = 200.0
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = g.HeroName + " · " + Ordinal(g.Placement) + " place",
			FontWeight = FontWeights.Bold,
			FontSize = 12.0,
			Foreground = White
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = "Click to open this game on the stats page",
			FontSize = 10.0,
			Foreground = Gold,
			Opacity = 0.8
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = string.Format("{0:g}  ·  MMR {1:N0} → {2}", g.Start.ToLocalTime(), g.Rating, g.RatingAfter.HasValue ? g.RatingAfter.Value.ToString("N0") : "?"),
			FontSize = 10.5,
			Foreground = White,
			Opacity = 0.65,
			Margin = new Thickness(0.0, 1.0, 0.0, 6.0)
		});
		GameExtra gameExtra = null;
		try
		{
			gameExtra = Tier7Data.FindExtra(g.Start, g.End, g.Duos);
		}
		catch (Exception ex)
		{
			Log.Session.Debug($"no board for {g.Start:o}: {ex.Message}");
		}
		if (gameExtra == null)
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = "No board saved for this game.",
				FontSize = 11.0,
				Foreground = White,
				Opacity = 0.6
			});
			return stackPanel;
		}
		if (gameExtra.LobbyAvg > 0)
		{
			int num = ((gameExtra.MyMmr > 0) ? gameExtra.MyMmr : g.Rating) - gameExtra.LobbyAvg;
			stackPanel.Children.Add(new TextBlock
			{
				Text = string.Format("Lobby avg {0:N0}  ·  you {1}{2:N0}", gameExtra.LobbyAvg, (num >= 0) ? "+" : "", num),
				FontSize = 11.0,
				Foreground = White,
				Opacity = 0.85,
				Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
			});
		}
		string name = (string.IsNullOrWhiteSpace(Settings.Instance.playerName) ? "You" : Settings.Instance.playerName);
		int mmr = ((gameExtra.MyMmr > 0) ? gameExtra.MyMmr : g.Rating);
		AddBoard(stackPanel, BoardTitle(name, g.HeroName, mmr), gameExtra.Board);
		if (g.Duos && (gameExtra.PartnerHero != null || gameExtra.PartnerBoard != null))
		{
			string name2 = (string.IsNullOrWhiteSpace(gameExtra.PartnerName) ? "Partner" : gameExtra.PartnerName);
			TextBlock element = new TextBlock
			{
				Text = BoardTitle(name2, gameExtra.PartnerHero, gameExtra.PartnerMmr),
				FontWeight = FontWeights.Bold,
				FontSize = 11.5,
				Foreground = Gold,
				Margin = new Thickness(0.0, 8.0, 0.0, 4.0)
			};
			stackPanel.Children.Add(element);
			if (gameExtra.PartnerBoard != null && gameExtra.PartnerBoard.Count > 0)
			{
				AddBoard(stackPanel, null, gameExtra.PartnerBoard);
			}
			else
			{
				stackPanel.Children.Add(new TextBlock
				{
					Text = "Their board wasn't seen (open it during the game to record it).",
					FontSize = 10.5,
					Foreground = White,
					Opacity = 0.6,
					TextWrapping = TextWrapping.Wrap,
					MaxWidth = 260.0
				});
			}
		}
		if (gameExtra.LastFightBoard != null && gameExtra.LastFightBoard.Count > 0)
		{
			stackPanel.Children.Add(new Border
			{
				Height = 6.0
			});
			string text = BoardTitle((gameExtra.LastFightKnown && !string.IsNullOrWhiteSpace(gameExtra.LastFightName)) ? gameExtra.LastFightName : "Opponent", gameExtra.LastFightHero, gameExtra.LastFightMmr) + ((gameExtra.LastFightKnown && gameExtra.LastFightMmr <= 0) ? " (<8000)" : "");
			string text2 = ((g.Placement == 1 && (gameExtra.LastFightBoard == null || gameExtra.LastFightBoard.Count == 0 || double.IsNaN(gameExtra.LastFightWin))) ? " · 100% win" : (double.IsNaN(gameExtra.LastFightLoss) ? "" : $" · {gameExtra.LastFightWin:0%} win, {gameExtra.LastFightLoss:0%} lose"));
			AddBoard(stackPanel, "Last fight: " + text + ((gameExtra.LastFightTurn > 0) ? $" · turn {gameExtra.LastFightTurn}" : "") + text2, gameExtra.LastFightBoard);
		}
		if (gameExtra.LastFightMateBoard != null && gameExtra.LastFightMateBoard.Count > 0)
		{
			stackPanel.Children.Add(new Border
			{
				Height = 6.0
			});
			AddBoard(stackPanel, BoardTitle(string.IsNullOrWhiteSpace(gameExtra.LastFightMateName) ? "Opponent" : gameExtra.LastFightMateName, gameExtra.LastFightMateHero, gameExtra.LastFightMateMmr) + ((gameExtra.LastFightMateTurn > 0 && gameExtra.LastFightMateTurn < gameExtra.LastFightTurn) ? $" · board from turn {gameExtra.LastFightMateTurn}" : ""), gameExtra.LastFightMateBoard);
		}
		return stackPanel;
	}

	private static string BoardTitle(string name, string hero, int mmr)
	{
		string text = hero ?? "?";
		int num = text.IndexOf(',');
		if (num > 0)
		{
			text = text.Substring(0, num);
		}
		return name + " - " + text + ((mmr > 0) ? $" ({mmr:N0})" : "");
	}

	private static void AddBoard(StackPanel box, string title, List<BoardMinion> board)
	{
		if (title != null)
		{
			box.Children.Add(new TextBlock
			{
				Text = title,
				FontWeight = FontWeights.Bold,
				FontSize = 11.5,
				Foreground = Gold,
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
			});
		}
		if (board == null || board.Count == 0)
		{
			box.Children.Add(new TextBlock
			{
				Text = "No minions saved.",
				FontSize = 10.5,
				Foreground = White,
				Opacity = 0.6
			});
		}
		else
		{
			box.Children.Add(MinionView.Board(board, 60.0));
		}
	}

	public void Display(SessionData data)
	{
		// 0 means unknown: the public leaderboard (the only rating source) starts at 8,000 MMR.
		// 0 is a real rating (a new season starts there), so it shows as 0 once the rating has been read.
		((OutlinedTextBlock)startText).Text = (data.RatingStart > 0 || data.RatingKnown) ? data.RatingStart.ToString("N0") : "–";
		((OutlinedTextBlock)currentText).Text = RolcsysBGHelper.Game.GameRecorder.WaitingForRating ? "…" : (data.RatingCurrent > 0 || data.RatingKnown) ? data.RatingCurrent.ToString("N0") : "–";
		int num = data.RatingKnown || (data.RatingStart > 0 && data.RatingCurrent > 0) ? (data.RatingCurrent - data.RatingStart) : 0;
		if (titleText != null)
		{
			((OutlinedTextBlock)titleText).Text = (data.Duos ? "DUOS" : "SOLO");
		}
		((OutlinedTextBlock)deltaText).Text = ((num == 0) ? "±0" : string.Format("{0}{1:N0}", (num > 0) ? "+" : "", num));
		((OutlinedTextBlock)deltaText).Fill = ((num > 0) ? DeltaUp : ((num < 0) ? Loss : White));
		ShowSummary(data);
		ShowGames(data);
	}

	private void ShowSummary(SessionData data)
	{
		List<SessionGame> list = (from g in data?.SessionGames
			where g.Placement > 0
			orderby g.Start
			select g).ToList();
		if (list == null || list.Count == 0)
		{
			summary.Visibility = Visibility.Collapsed;
			return;
		}
		summary.Visibility = Visibility.Visible;
		int num = list.Count((SessionGame g) => g.Win);
		((OutlinedTextBlock)gamesValue).Text = list.Count.ToString();
		topLabel.Text = (data.Duos ? "top 2" : "top 4");
		int num2 = (int)Math.Round(100.0 * (double)num / (double)list.Count);
		((OutlinedTextBlock)topValue).Text = num2 + "%";
		((OutlinedTextBlock)topValue).Fill = ((num2 >= 50) ? DeltaUp : Loss);
		double num3 = list.Average((SessionGame g) => g.Placement);
		((OutlinedTextBlock)avgValue).Text = num3.ToString("0.0", CultureInfo.InvariantCulture);
		bool win = list[list.Count - 1].Win;
		int num4 = 0;
		int num5 = list.Count - 1;
		while (num5 >= 0 && list[num5].Win == win)
		{
			num4++;
			num5--;
		}
		((OutlinedTextBlock)streakValue).Text = num4 + (win ? " W" : " L");
		((OutlinedTextBlock)streakValue).Fill = (win ? DeltaUp : Loss);
		streakLabel.Text = ((!win) ? ((num4 >= 3) ? "take a break?" : "loss streak") : ((num4 >= 3) ? "hot streak" : "win streak"));
	}

	private static HearthstoneTextBlock SummaryValue()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_001f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Expected O, but got Unknown
		//IL_0027: Expected O, but got Unknown
		HearthstoneTextBlock val = new HearthstoneTextBlock
		{
			Text = "–",
			FontSize = 14.0
		};
		((FrameworkElement)val).HorizontalAlignment = HorizontalAlignment.Center;
		return val;
	}

	private static TextBlock SummaryLabel(string text)
	{
		return new TextBlock
		{
			Text = text,
			Foreground = White,
			Opacity = 0.55,
			FontSize = 10.0,
			HorizontalAlignment = HorizontalAlignment.Center
		};
	}

	private static FrameworkElement SummaryCell(HearthstoneTextBlock value, TextBlock label, int column)
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 4.0, 0.0, 5.0)
		};
		stackPanel.Children.Add((UIElement)(object)value);
		stackPanel.Children.Add(label);
		Border obj = new Border
		{
			Child = stackPanel,
			BorderBrush = Line,
			BorderThickness = new Thickness((column > 0) ? 1 : 0, 0.0, 0.0, 0.0)
		};
		Grid.SetColumn(obj, column);
		return obj;
	}

	private void ShowGames(SessionData data)
	{
		HideDetails();
		gamesList.Children.Clear();
		List<SessionGame> list = data?.SessionGames.OrderByDescending((SessionGame g) => g.Start).Take(8).ToList();
		bool flag = list != null && list.Count > 0;
		columnHeader.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		emptyState.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
		if (!flag)
		{
			return;
		}
		foreach (SessionGame item in list)
		{
			gamesList.Children.Add(GameRow(item));
		}
	}

	private static FrameworkElement SubHeader(string title)
	{
		//IL_0095: Unknown result type (might be due to invalid IL or missing references)
		//IL_009a: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b7: Expected O, but got Unknown
		//IL_00bc: Expected O, but got Unknown
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(9.0, 4.0, 0.0, 2.0)
		};
		FrameworkElement frameworkElement = Theme.Pip(on: true, 8.0);
		frameworkElement.VerticalAlignment = VerticalAlignment.Center;
		frameworkElement.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
		stackPanel.Children.Add(frameworkElement);
		UIElementCollection children = stackPanel.Children;
		HearthstoneTextBlock val = new HearthstoneTextBlock
		{
			Text = title,
			FontSize = 12.5
		};
		((FrameworkElement)val).VerticalAlignment = VerticalAlignment.Center;
		children.Add((UIElement)val);
		return new Border
		{
			Child = stackPanel,
			BorderBrush = Theme.Line,
			BorderThickness = new Thickness(0.0, 1.0, 0.0, 1.0),
			Background = Theme.Header,
			Padding = new Thickness(0.0, 2.0, 0.0, 3.0),
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		};
	}

	private void OnDragStart(object sender, MouseButtonEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			dragging = true;
			dragHandle = sender as FrameworkElement;
			dragMouse = e.GetPosition(Core.OverlayCanvas);
			dragPos = new Point(Canvas.GetLeft(root), Canvas.GetTop(root));
			root.CaptureMouse();
			HideDetails();
			e.Handled = true;
		}
	}

	private void OnDragMove(object sender, MouseEventArgs e)
	{
		if (dragging)
		{
			if (e.LeftButton != MouseButtonState.Pressed)
			{
				OnDragEnd(sender, null);
				return;
			}
			Point position = e.GetPosition(Core.OverlayCanvas);
			Point point = EditMode.Snap(root, Math.Max(0.0, dragPos.X + position.X - dragMouse.X), Math.Max(0.0, dragPos.Y + position.Y - dragMouse.Y), Canvas.GetLeft(root), Canvas.GetTop(root));
			Settings.Instance.sessionOverlayLeft = Math.Max(0.0, point.X);
			Settings.Instance.sessionOverlayTop = Math.Max(0.0, point.Y);
			Position();
		}
	}

	private void OnDragEnd(object sender, MouseButtonEventArgs e)
	{
		if (dragging)
		{
			dragging = false;
			root.ReleaseMouseCapture();
			Position();
			Settings.Instance.sessionOverlayLeft = Canvas.GetLeft(root);
			Settings.Instance.sessionOverlayTop = Canvas.GetTop(root);
			Settings.Save();
			Log.Session.Debug($"session panel moved to {Settings.Instance.sessionOverlayLeft:0},{Settings.Instance.sessionOverlayTop:0}");
			if (e != null)
			{
				e.Handled = true;
			}
		}
	}

	private static FrameworkElement Column(string label, HearthstoneTextBlock value, int column, bool leftLine)
	{
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = label,
			Foreground = White,
			Opacity = 0.55,
			FontSize = 11.0,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 5.0, 0.0, 1.0)
		});
		((FrameworkElement)(object)value).Margin = new Thickness(0.0, 0.0, 0.0, 8.0);
		stackPanel.Children.Add((UIElement)(object)value);
		Border obj = new Border
		{
			Child = stackPanel,
			BorderBrush = Line,
			BorderThickness = new Thickness(leftLine ? 1 : 0, 0.0, 0.0, 0.0)
		};
		Grid.SetColumn(obj, column);
		return obj;
	}

	private static HearthstoneTextBlock Big(string text)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Expected O, but got Unknown
		//IL_0023: Expected O, but got Unknown
		HearthstoneTextBlock val = new HearthstoneTextBlock
		{
			Text = text,
			FontSize = 18.0
		};
		((FrameworkElement)val).HorizontalAlignment = HorizontalAlignment.Center;
		return val;
	}

	private static TextBlock Small(string text, double width, HorizontalAlignment align, Thickness margin)
	{
		return new TextBlock
		{
			Text = text,
			Width = width,
			Foreground = White,
			Opacity = 0.55,
			FontSize = 11.0,
			TextAlignment = ((align != HorizontalAlignment.Left) ? TextAlignment.Center : TextAlignment.Left),
			HorizontalAlignment = ((align != HorizontalAlignment.Left) ? HorizontalAlignment.Stretch : HorizontalAlignment.Left),
			Margin = margin
		};
	}

	private static Grid RowColumns()
	{
		return new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(1.7, GridUnitType.Star)
				},
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				},
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				}
			}
		};
	}

	/// <summary>Gold for 1st, green for the top half (top 4 Solo, top 2 Duos), grey for the rest.</summary>
	private static Brush PlaceAccent(SessionGame g)
	{
		if (g.Placement <= 0)
		{
			return Theme.Frozen(Color.FromArgb(208, 85, 85, 85));
		}
		if (g.Placement == 1)
		{
			return Theme.Frozen(Color.FromRgb(214, 160, 40));
		}
		bool top = g.Duos ? g.Placement <= 2 : g.Placement <= 4;
		return top ? Theme.Frozen(Color.FromRgb(58, 150, 78)) : Theme.Frozen(Color.FromRgb(92, 96, 102));
	}

	private FrameworkElement GameRow(SessionGame g)
	{
		//IL_01c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ee: Expected O, but got Unknown
		//IL_01ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_021d: Expected O, but got Unknown
		//IL_021d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0226: Expected O, but got Unknown
		//IL_02dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0324: Unknown result type (might be due to invalid IL or missing references)
		//IL_0333: Unknown result type (might be due to invalid IL or missing references)
		//IL_0368: Unknown result type (might be due to invalid IL or missing references)
		//IL_036f: Expected O, but got Unknown
		//IL_036f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0376: Expected O, but got Unknown
		//IL_0378: Expected O, but got Unknown
		Grid row = new Grid
		{
			Height = 34.0,
			Width = 256.0,
			Background = RowBg,
			Margin = new Thickness(1.0, 0.0, 1.0, 1.0)
		};
		// Hero portrait strip (the hero's own art, cached on disk), fading out to the right.
		var art = string.IsNullOrEmpty(g.HeroId) ? null : ArtCache.Art(g.HeroId);
		if (art != null)
		{
			var mask = new LinearGradientBrush { StartPoint = new Point(0.0, 0.0), EndPoint = new Point(1.0, 0.0) };
			mask.GradientStops.Add(new GradientStop(Color.FromArgb(230, 0, 0, 0), 0.0));
			mask.GradientStops.Add(new GradientStop(Color.FromArgb(160, 0, 0, 0), 0.45));
			mask.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1.0));
			row.Children.Add(new System.Windows.Shapes.Rectangle
			{
				Width = 150.0,
				HorizontalAlignment = HorizontalAlignment.Left,
				Fill = new ImageBrush(art) { Stretch = Stretch.UniformToFill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = new Rect(0.1, 0.18, 0.8, 0.32) },
				OpacityMask = mask,
				IsHitTestVisible = false
			});
		}
		// Placement colour down the left edge: gold for a win, green for the top half, grey below.
		row.Children.Add(new System.Windows.Shapes.Rectangle
		{
			Width = 4.0,
			HorizontalAlignment = HorizontalAlignment.Left,
			Fill = PlaceAccent(g),
			IsHitTestVisible = false
		});
		Grid grid = RowColumns();
		HearthstoneTextBlock val = new HearthstoneTextBlock
		{
			Text = g.HeroName,
			FontSize = 13.0
		};
		((FrameworkElement)val).VerticalAlignment = VerticalAlignment.Center;
		((FrameworkElement)val).Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		((OutlinedTextBlock)val).TextTrimming = TextTrimming.CharacterEllipsis;
		HearthstoneTextBlock element = val;
		Grid.SetColumn((UIElement)(object)element, 0);
		grid.Children.Add((UIElement)(object)element);
		Brush fill = PlaceAccent(g);
		Grid grid2 = Theme.RoundBadge(Ordinal(g.Placement), fill, 29.0, (g.Placement == 1) ? Gold : null, g.Placement == 1, 10.5);
		grid2.HorizontalAlignment = HorizontalAlignment.Center;
		grid2.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(grid2, 1);
		grid.Children.Add(grid2);
		int? delta = g.Delta;
		HearthstoneTextBlock val2 = new HearthstoneTextBlock
		{
			Text = (delta.HasValue ? string.Format("{0}{1}", (delta.Value >= 0) ? "+" : "", delta.Value) : "-"),
			FontSize = 13.0,
			Fill = ((!delta.HasValue || delta.Value == 0) ? White : ((delta.Value > 0) ? DeltaUp : Loss))
		};
		((FrameworkElement)val2).HorizontalAlignment = HorizontalAlignment.Center;
		((FrameworkElement)val2).VerticalAlignment = VerticalAlignment.Center;
		HearthstoneTextBlock element2 = val2;
		Grid.SetColumn((UIElement)(object)element2, 2);
		grid.Children.Add((UIElement)(object)element2);
		row.Children.Add(grid);
		row.MouseEnter += delegate
		{
			ShowDetails(g, row);
		};
		row.MouseLeave += delegate
		{
			HideDetails();
		};
		row.Cursor = Cursors.Hand;
		row.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
		{
			if (!Settings.Instance.editOverlays)
			{
				HideDetails();
				try
				{
					StatsPage.Open(g.Start, g.Duos);
				}
				catch (Exception ex)
				{
					Log.Session.Error("open stats page failed", ex);
				}
				e.Handled = true;
			}
		};
		return row;
	}

	private static string Ordinal(int n)
	{
		if (n <= 0)
		{
			return "-";
		}
		string text = ((n % 100 < 11 || n % 100 > 13) ? ((n % 10) switch
		{
			1 => "st", 
			2 => "nd", 
			3 => "rd", 
			_ => "th", 
		}) : "th");
		string text2 = text;
		return n + text2;
	}

	private void SetScale(double ratio)
	{
		ratio = Math.Max(0.6, Math.Min(ratio, 2.0));
		scale.ScaleX = ratio;
		scale.ScaleY = ratio;
		detailsScale.ScaleX = ratio;
		detailsScale.ScaleY = ratio;
	}

	private static Brush Frozen(string hex)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
}
