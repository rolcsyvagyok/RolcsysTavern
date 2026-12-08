using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>
/// "Timewarp pool" panel: the Timewarped minions this lobby's Timewarp (Chronum) shop can offer, Minor (tier 3) and
/// Major (tier 5) tabs, grouped by tribe like the minion list. Built like the Scam panel.
/// </summary>
public class TimewarpPoolModule : Module
{
	public const string OverlayName = "Timewarp pool";

	private Border root;

	private StackPanel list;

	private ScrollViewer scroller;

	private FrameworkElement header;

	private readonly ScaleTransform scale = new ScaleTransform(1.0, 1.0);

	private string shownKey;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	private readonly List<Action> paintTabs = new List<Action>();

	public override string Name => OverlayName;

	public override ModuleLog Log => BGCompanion.Log.Tribes;

	public override bool EnabledInSettings => Settings.Instance.showTimewarpPool;

	/// <summary>Tab 0 = Minor Timewarp (tier 3 cards), 1 = Major Timewarp (tier 5).</summary>
	private static int CurrentTab => Settings.Instance.timewarpTab == 1 ? 1 : 0;

	/// <summary>
	/// This lobby's Timewarped minions of one Timewarp tier. cards.json marks every Timewarp shop card with
	/// battlegroundsTimewarpCard; the golden copies (no golden id of their own) are left out.
	/// </summary>
	internal static List<Card> Pool(int tier)
	{
		var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
		bool duos = Core.Game?.IsBattlegroundsDuosMatch ?? false;
		return CardDb.All.Where(c => c.IsTimewarp && c.Type == "MINION" && c.GoldenDbfId > 0 && c.TechLevel == tier
			&& (duos || !c.IsDuosExclusive) && MinionTiersModule.InLobby(c, tribes, LobbyTribes.Complete)).ToList();
	}

	protected override void OnStart()
	{
		list = new StackPanel { Margin = new Thickness(6.0) };
		scroller = new ScrollViewer
		{
			Content = list,
			VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Focusable = false
		};
		paintTabs.Clear();
		var tabs = new UniformGrid { Rows = 1, Margin = new Thickness(4.0, 6.0, 4.0, 0) };
		tabs.Children.Add(Tab("Minor (tier 3)", 0));
		tabs.Children.Add(Tab("Major (tier 5)", 1));
		var body = new StackPanel();
		body.Children.Add(tabs);
		body.Children.Add(scroller);
		FrameworkElement frame = Theme.Frame("Timewarp pool", body, out header, Hiding.HeaderButton(OverlayName, () => OnHide()), 250.0);
		header.ToolTip = "The Timewarped minions this lobby's Timewarp shop can offer. Drag to move, scroll to resize in Move & resize mode.";
		root = new Border { Background = Brushes.Transparent, Child = frame, LayoutTransform = scale, Visibility = Visibility.Collapsed };
		header.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Game);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		Panel.SetZIndex(root, 1000);
		EditMode.Register(root, OverlayName);
	}

	/// <summary>Minor | Major: acts on mouse-down like the Scam tabs.</summary>
	private FrameworkElement Tab(string text, int index)
	{
		var label = new TextBlock { Text = text, FontFamily = Theme.Ui, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
		var tab = new Border { Child = label, CornerRadius = new CornerRadius(4.0), Padding = new Thickness(4.0, 2.0, 4.0, 3.0), Margin = new Thickness(2.0, 0, 2.0, 0), Cursor = Cursors.Hand };
		void Paint()
		{
			bool on = CurrentTab == index;
			tab.Background = on ? Theme.Gold : Theme.Row;
			label.Foreground = on ? Theme.OnAccent : Theme.Text;
		}
		paintTabs.Add(Paint);
		Paint();
		tab.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			e.Handled = true;
			if (CurrentTab == index)
			{
				return;
			}
			Settings.Instance.timewarpTab = index;
			Settings.Save();
			paintTabs.ForEach(p => p());
			shownKey = null;
		};
		return tab;
	}

	protected override void OnStop()
	{
		if (root != null)
		{
			EditMode.Unregister(root);
			Core.OverlayCanvas.Children.Remove(root);
		}
		root = null;
		shownKey = null;
	}

	protected override void OnHide()
	{
		if (root != null)
		{
			root.Visibility = Visibility.Collapsed;
		}
		CardPreview.Hide();
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		if (!EditMode.Preview(OverlayName) && (!game.IsBattlegroundsMatch || game.IsInMenu))
		{
			OnHide();
			return;
		}
		double wanted = Math.Max(0.5, Math.Min(2.5, Settings.Instance.timewarpScale));
		if (Math.Abs(scale.ScaleX - wanted) > 0.001)
		{
			scale.ScaleX = scale.ScaleY = wanted;
		}
		scroller.MaxHeight = Math.Max(200.0, Core.OverlayWindow.ViewHeight * 0.6 / wanted);
		int tier = CurrentTab == 1 ? 5 : 3;
		string key = string.Join(",", LobbyTribes.Seen.OrderBy(t => t)) + "|" + game.IsBattlegroundsDuosMatch + "|" + LobbyTribes.Complete + "|" + CardDb.Count + "|" + tier;
		if (key != shownKey)
		{
			shownKey = key;
			var cards = Pool(tier);
			ArtCache.Prefetch(cards.Select(c => c.Id).ToList());
			Fill(cards);
		}
		Position();
		root.Visibility = Visibility.Visible;
	}

	/// <summary>Grouped as in the minion list: each lobby tribe, then minions of every tribe, then neutral ones.</summary>
	private void Fill(List<Card> cards)
	{
		list.Children.Clear();
		scroller.ScrollToVerticalOffset(0.0);
		if (cards.Count == 0)
		{
			list.Children.Add(new TextBlock { Text = CardDb.Loaded ? "No Timewarped minions found for this lobby yet." : "Card data is still loading.", Foreground = Theme.Muted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4.0) });
			return;
		}
		var groups = LobbyTribes.Seen.OrderBy(MinionTiersModule.TribeLabel)
			.Select(t => (Title: MinionTiersModule.Plural(MinionTiersModule.TribeLabel(t)), Cards: cards.Where(c => c.Races.Contains(t) || (c.Races.Length == 0 && c.AssociatedRaces.Contains(t))).ToList()))
			.Concat(new[]
			{
				(Title: "All tribes", Cards: cards.Where(c => c.Races.Contains("ALL")).ToList()),
				(Title: "Neutral", Cards: cards.Where(c => c.Races.Length == 0 && c.AssociatedRaces.Length == 0).ToList())
			});
		foreach (var (title, rows) in groups)
		{
			if (rows.Count == 0)
			{
				continue;
			}
			list.Children.Add(new TextBlock { Text = title, FontFamily = Theme.TitleFont, FontSize = 13.0, Foreground = Theme.Gold, Margin = new Thickness(2.0, 6.0, 0, 3.0) });
			foreach (var card in rows.OrderBy(c => c.Name))
			{
				list.Children.Add(Row(card));
			}
		}
	}

	private static FrameworkElement Row(Card card)
	{
		var grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.Children.Add(new Border
		{
			Width = 42.0,
			Height = 24.0,
			Margin = new Thickness(0, 0, 6.0, 0),
			CornerRadius = new CornerRadius(3.0),
			Background = ArtCache.Art(card.Id) is ImageSource img ? new ImageBrush(img) { Stretch = Stretch.UniformToFill } : (Brush)Theme.Row,
			VerticalAlignment = VerticalAlignment.Center
		});
		var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		// "Timewarped" is on every name here: drop it so the real name fits.
		string name = card.Name.StartsWith("Timewarped ", StringComparison.Ordinal) ? card.Name.Substring(11) : card.Name;
		text.Children.Add(new TextBlock { Text = name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, TextTrimming = TextTrimming.CharacterEllipsis });
		text.Children.Add(new TextBlock { Text = AnomalyModule.Clean(card.Text), FontSize = 10.5, Foreground = Theme.Muted, TextTrimming = TextTrimming.CharacterEllipsis });
		Grid.SetColumn(text, 1);
		grid.Children.Add(text);
		var row = new Border { Child = grid, Background = Theme.Row, CornerRadius = new CornerRadius(4.0), Padding = new Thickness(4.0, 3.0, 4.0, 3.0), Margin = new Thickness(0, 0, 0, 2) };
		row.MouseEnter += delegate { row.Background = Theme.RowHover; };
		row.MouseLeave += delegate { row.Background = Theme.Row; };
		CardPreview.Attach(row, card.Id);
		return row;
	}

	/// <summary>Its own spot: the left edge, a third of the way down, unless moved.</summary>
	private void Position()
	{
		var s = Settings.Instance;
		double height = Core.OverlayWindow.ViewHeight;
		Canvas.SetLeft(root, s.timewarpLeft >= 0.0 ? s.timewarpLeft : height * 0.03);
		Canvas.SetTop(root, s.timewarpTop >= 0.0 ? s.timewarpTop : height * 0.3);
	}

	private void OnDown(object sender, MouseButtonEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			dragging = true;
			downMouse = e.GetPosition(Core.OverlayCanvas);
			downPos = new Point(Canvas.GetLeft(root), Canvas.GetTop(root));
			root.CaptureMouse();
			e.Handled = true;
		}
	}

	private void OnMove(object sender, MouseEventArgs e)
	{
		if (!dragging)
		{
			return;
		}
		if (e.LeftButton != MouseButtonState.Pressed)
		{
			OnUp(sender, null);
			return;
		}
		Point p = e.GetPosition(Core.OverlayCanvas);
		Point snapped = EditMode.Snap(root, downPos.X + p.X - downMouse.X, downPos.Y + p.Y - downMouse.Y, Canvas.GetLeft(root), Canvas.GetTop(root));
		Settings.Instance.timewarpLeft = Math.Max(0.0, snapped.X);
		Settings.Instance.timewarpTop = Math.Max(0.0, snapped.Y);
		Position();
	}

	private void OnUp(object sender, MouseButtonEventArgs e)
	{
		if (dragging)
		{
			dragging = false;
			root.ReleaseMouseCapture();
			Settings.Save();
			if (e != null)
			{
				e.Handled = true;
			}
		}
	}

	private void OnWheel(object sender, MouseWheelEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			double next = EditMode.SnapScale(root, scale.ScaleX, scale.ScaleX + (e.Delta > 0 ? 0.1 : -0.1));
			Settings.Instance.timewarpScale = Math.Max(0.5, Math.Min(2.5, next));
			Settings.Save();
			e.Handled = true;
		}
	}
}
