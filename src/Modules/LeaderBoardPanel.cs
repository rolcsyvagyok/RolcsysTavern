using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

public partial class LeaderBoardPanel : UserControl
{
	private const double MinScale = 0.5;

	private const double MaxScale = 2.0;

	private static readonly Brush TierUnknown = Frozen("#FF6B7385");

	private static readonly Brush TierBlue = Frozen("#FF5AA9FF");

	private static readonly Brush TierPurple = Frozen("#FFB57CFF");

	private static readonly Brush TierOrange = Frozen("#FFFF9F43");

	private static readonly Brush TierRed = Frozen("#FFFF5C6C");

	private static readonly Brush NameNormal = Frozen("#FFEDEFF4");

	private static readonly Brush NameMine = Frozen("#FF8A93A6");

	private string lastSignature;

	private bool isFirst = true;

	private bool isChange;

	private bool isDragging;

	private bool isCollapsed;

	private bool isResizing;

	private double resizeStartScale;

	private double resizeStartWidth;

	private Point resizeStartMouse;

	private Point originalGridPosition;

	private Point originalMousePosition;

	private bool previewing;

	public LeaderBoardPanel()
	{
		InitializeComponent();
		UseTheme();
		base.Visibility = Visibility.Hidden;
		Card.SizeChanged += delegate
		{
			if (Card.ActualWidth > 0.0 && Card.ActualHeight > 0.0)
			{
				Card.Clip = Theme.RoundedCorners(Card.ActualWidth, Card.ActualHeight, 7.0);
			}
		};
		if (Settings.Instance.ifLoad)
		{
			SetScale(Settings.Instance.scaleRatio);
			LeaderGrid.Margin = new Thickness(Settings.Instance.positionLeft, Settings.Instance.positionTop, 0.0, 0.0);
			isFirst = false;
		}
		foreach (LeaderBoardPanel item in Core.OverlayCanvas.Children.OfType<LeaderBoardPanel>().ToList())
		{
			Core.OverlayCanvas.Children.Remove(item);
			EditMode.Unregister(item.LeaderGrid);
		}
		Core.OverlayCanvas.Children.Add(this);
		OverlayLayout.Register(this, OverlayScene.Game, 1);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)Card, true);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)Header, true);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)DeleteButton, true);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)HiddenButton, true);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)ResizeGrip, true);
		EditMode.Register(LeaderGrid, "Team MMR");
	}

	/// <summary>The theme's shared colours (they change live with the theme) instead of the fixed gold ones.</summary>
	private void UseTheme()
	{
		Card.Background = Theme.Body;
		Card.BorderBrush = Theme.Outline;
		Header.Background = Theme.Header;
		Header.BorderBrush = Theme.GoldLine;
		TitleText.Foreground = Theme.Text;
		RegionText.Foreground = Theme.Muted;
		AverageText.Foreground = Theme.Muted;
		MessageText.Foreground = Theme.Muted;
		TitleRing.Stroke = Theme.Gold;
		TitleRing.Fill = Theme.AccentFaint;
		RefreshGlow();
	}

	private void RefreshGlow()
	{
		// a copy: the button template locks whatever brush it is given, and a locked shared brush can't change theme
		if ((Resources["Line"] as SolidColorBrush)?.Color != Theme.GoldLine.Color)
		{
			Resources["Line"] = new SolidColorBrush(Theme.GoldLine.Color);
		}
		if ((TitleRing?.Parent as UIElement)?.Effect is System.Windows.Media.Effects.DropShadowEffect glow && glow.Color != Theme.GoldColor && !glow.IsFrozen)
		{
			glow.Color = Theme.GoldColor;
		}
	}

	public void EditPreview(bool on)
	{
		if (on && !previewing)
		{
			previewing = true;
			TitleText.Text = "TEAM MMR";
			DisplayMessage("Team MMR shows here in Duos games.");
		}
		else if (!on && previewing)
		{
			previewing = false;
			ResetContent();
			base.Visibility = Visibility.Hidden;
		}
	}

	public void DisplayEntries(IList<PanelEntry> entries, string region, bool teams)
	{
		RefreshGlow();
		string below = ((region == "CN") ? "–" : "<8000");
		List<PanelEntry> source = (from e in entries
			orderby e.Mmr descending, e.Name
			select e).ToList();
		bool old = MmrTracker.OldSeason;
		string text = (teams ? "T|" : "P|") + region + "|" + old + "|" + string.Join(";", source.Select((PanelEntry e) => string.Format("{0}={1}{2}", e.Name, e.Mmr, e.IsMine ? "*" : "")));
		if (!(text == lastSignature))
		{
			lastSignature = text;
			PlayerList.ItemsSource = source.Select((PanelEntry e) => new PlayerRow
			{
				Name = e.Name,
				MmrText = ((e.Mmr > 0) ? e.Mmr.ToString("N0") : below),
				TierBrush = old ? Theme.Muted : TierFor(e.Mmr),
				NameBrush = (e.IsMine ? NameMine : NameNormal)
			}).ToList();
			List<int> list = (from e in source
				where e.Mmr > 0 && !e.IsMine
				select e.Mmr).ToList();
			TitleText.Text = (teams ? "TEAM MMR" : "MMR");
			RegionText.Text = old ? region + " · last season" : region;
			RegionText.ToolTip = old ? "A new season has just started: Blizzard's leaderboard has hardly anyone on it yet, so these are last season's ratings." : null;
			AverageText.Text = ((list.Count > 0) ? $"avg {list.Average():N0}" : string.Empty);
			AverageText.ToolTip = ((list.Count > 0) ? string.Format("Average of {0} opponent {1} found on the leaderboard", list.Count, teams ? "team(s)" : "player(s)") : null);
			MessageText.Visibility = Visibility.Collapsed;
			PlayerList.Visibility = Visibility.Visible;
			Show();
		}
	}

	public void ResetContent()
	{
		lastSignature = null;
	}

	public void DisplayMessage(string message)
	{
		lastSignature = null;
		AverageText.Text = string.Empty;
		RegionText.Text = string.Empty;
		PlayerList.ItemsSource = null;
		PlayerList.Visibility = Visibility.Collapsed;
		MessageText.Text = message;
		MessageText.Visibility = Visibility.Visible;
		Show();
	}

	private void Show()
	{
		if (!Settings.Instance.showTeamPanel)
		{
			base.Visibility = Visibility.Hidden;
			return;
		}
		if (isFirst)
		{
			SetScale(Math.Max(0.5, Math.Min(Settings.Instance.sessionScale, 2.0)));
			isFirst = false;
		}
		base.Visibility = Visibility.Visible;
		UpdateLayout();
		SetPosition(LeaderGrid.Margin.Left, LeaderGrid.Margin.Top);
	}

	public void Clean(bool save)
	{
		if (save)
		{
			if (isChange)
			{
				Settings.Instance.scaleRatio = GridTransform.ScaleX;
				Settings.Instance.positionLeft = LeaderGrid.Margin.Left;
				Settings.Instance.positionTop = LeaderGrid.Margin.Top;
				Settings.Instance.ifLoad = true;
			}
			Settings.Save();
		}
		EditMode.Unregister(LeaderGrid);
		Core.OverlayCanvas.Children.Remove(this);
	}

	private void DeleteButton_Click(object sender, RoutedEventArgs e)
	{
		base.Visibility = Visibility.Hidden;
	}

	private void HiddenButton_Click(object sender, RoutedEventArgs e)
	{
		isCollapsed = !isCollapsed;
		Body.Visibility = (isCollapsed ? Visibility.Collapsed : Visibility.Visible);
		Header.CornerRadius = (isCollapsed ? new CornerRadius(4.0) : new CornerRadius(4.0, 4.0, 0.0, 0.0));
		HiddenButton.Content = (isCollapsed ? "▸" : "▾");
	}

	private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if ((!(e.OriginalSource is DependencyObject child) || FindParent<Button>(child) == null) && Settings.Instance.editOverlays)
		{
			isDragging = true;
			originalMousePosition = e.GetPosition(this);
			originalGridPosition = new Point(LeaderGrid.Margin.Left, LeaderGrid.Margin.Top);
			Header.CaptureMouse();
			e.Handled = true;
		}
	}

	private void Header_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
	{
		if (isDragging)
		{
			isDragging = false;
			Header.ReleaseMouseCapture();
		}
	}

	private void Header_MouseMove(object sender, MouseEventArgs e)
	{
		if (isDragging)
		{
			if (e.LeftButton != MouseButtonState.Pressed)
			{
				isDragging = false;
				Header.ReleaseMouseCapture();
				return;
			}
			Point position = e.GetPosition(this);
			Point point = EditMode.Snap(LeaderGrid, originalGridPosition.X + position.X - originalMousePosition.X, originalGridPosition.Y + position.Y - originalMousePosition.Y, LeaderGrid.Margin.Left, LeaderGrid.Margin.Top);
			SetPosition(point.X, point.Y);
			isChange = true;
		}
	}

	private void ResizeGrip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			isResizing = true;
			resizeStartScale = GridTransform.ScaleX;
			resizeStartWidth = Card.ActualWidth * resizeStartScale;
			resizeStartMouse = e.GetPosition(Core.OverlayCanvas);
			ResizeGrip.CaptureMouse();
			e.Handled = true;
		}
	}

	private void ResizeGrip_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
	{
		if (isResizing)
		{
			isResizing = false;
			ResizeGrip.ReleaseMouseCapture();
		}
	}

	private void ResizeGrip_MouseMove(object sender, MouseEventArgs e)
	{
		if (isResizing)
		{
			if (e.LeftButton != MouseButtonState.Pressed)
			{
				isResizing = false;
				ResizeGrip.ReleaseMouseCapture();
				return;
			}
			double num = e.GetPosition(Core.OverlayCanvas).X - resizeStartMouse.X;
			double proposed = resizeStartScale * (resizeStartWidth + num) / resizeStartWidth;
			SetScale(Math.Max(0.5, Math.Min(EditMode.SnapScale(LeaderGrid, GridTransform.ScaleX, proposed), 2.0)));
			isChange = true;
		}
	}

	private void Card_MouseWheel(object sender, MouseWheelEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			double val = EditMode.SnapScale(LeaderGrid, GridTransform.ScaleX, GridTransform.ScaleX + ((e.Delta > 0) ? 0.1 : (-0.1)));
			SetScale(Math.Max(0.5, Math.Min(val, 2.0)));
			UpdateLayout();
			SetPosition(LeaderGrid.Margin.Left, LeaderGrid.Margin.Top);
			isChange = true;
			e.Handled = true;
		}
	}

	private void SetScale(double ratio)
	{
		GridTransform.ScaleX = ratio;
		GridTransform.ScaleY = ratio;
	}

	/// <summary>The overlay changed size: keeps its place in proportion (it holds its own position, not the settings').</summary>
	internal void MoveBy(double kx, double ky)
	{
		SetPosition(LeaderGrid.Margin.Left * kx, LeaderGrid.Margin.Top * ky);
	}

	private void SetPosition(double left, double top)
	{
		double num = LeaderGrid.ActualWidth * GridTransform.ScaleX;
		double num2 = LeaderGrid.ActualHeight * GridTransform.ScaleY;
		double left2 = Math.Max(0.0, Math.Min(left, Core.OverlayWindow.ViewWidth - num));
		double top2 = Math.Max(0.0, Math.Min(top, Core.OverlayWindow.ViewHeight - num2));
		LeaderGrid.Margin = new Thickness(left2, top2, 0.0, 0.0);
	}

	internal static Brush TierFor(int mmr)
	{
		if (mmr <= 0)
		{
			return TierUnknown;
		}
		if (mmr < 10000)
		{
			return TierBlue;
		}
		if (mmr < 12000)
		{
			return TierPurple;
		}
		if (mmr < 14000)
		{
			return TierOrange;
		}
		return TierRed;
	}

	private static Brush Frozen(string hex)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	private static T FindParent<T>(DependencyObject child) where T : DependencyObject
	{
		while (child != null)
		{
			if (child is T result)
			{
				return result;
			}
			child = ((child is Visual || child is Visual3D) ? VisualTreeHelper.GetParent(child) : LogicalTreeHelper.GetParent(child));
		}
		return null;
	}
}
