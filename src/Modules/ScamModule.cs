using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>
/// "Scam" panel: every minion in this lobby that kills whatever it touches (Venomous / Poisonous, those that
/// give it, Leeroy...), by tavern tier, in its own movable panel.
/// </summary>
public class ScamModule : Module
{
	public const string OverlayName = "Scam";

	private Border root;

	private StackPanel list;

	private FrameworkElement header;

	private readonly ScaleTransform scale = new ScaleTransform(1.0, 1.0);

	private string shownKey;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	public override string Name => "Scam";

	public override ModuleLog Log => BGCompanion.Log.Tribes;

	public override bool EnabledInSettings => Settings.Instance.showScam;

	/// <summary>Scam minions the text rules don't catch, by name.</summary>
	private static readonly HashSet<string> ExtraScam = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Leeroy the Reckless", "Heroic Underdog" };

	/// <summary>Venomous / Poisonous minions, those that give it, "destroy the minion that killed this" (Leeroy), Heroic Underdog.</summary>
	public static bool IsScam(Card card)
	{
		string text = Regex.Replace(card.Text ?? "", "<[^>]+>", "");
		return text.IndexOf("Venomous", StringComparison.OrdinalIgnoreCase) >= 0
			|| text.IndexOf("Poisonous", StringComparison.OrdinalIgnoreCase) >= 0
			|| text.IndexOf("destroy the minion that killed", StringComparison.OrdinalIgnoreCase) >= 0
			// Attack set to the enemy's Health: it always kills what it hits.
			|| Regex.IsMatch(text, @"Attack\b[^.]{0,60}\b(equal to|to)\b[^.]{0,60}\b(enemy|target|defender|it attacks|attacked|attacking)\b[^.]{0,40}Health", RegexOptions.IgnoreCase)
			|| ExtraScam.Contains(card.Name);
	}

	protected override void OnStart()
	{
		list = new StackPanel { Margin = new Thickness(6.0) };
		FrameworkElement frame = Theme.Frame("Scam", list, out header, null, 250.0);
		header.ToolTip = "Minions in this lobby that destroy what they hit (Venomous, Poisonous, Leeroy...). Drag to move, scroll to resize in Move & resize mode.";
		root = new Border { Background = Brushes.Transparent, Child = frame, LayoutTransform = scale, Visibility = Visibility.Collapsed };
		header.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.MouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Game);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		Panel.SetZIndex(root, 1000);
		EditMode.Register(root, OverlayName);
	}

	protected override void OnStop()
	{
		if (root != null)
		{
			EditMode.Unregister(root);
			Core.OverlayCanvas.Children.Remove(root);
		}
		if (cardPopup != null)
		{
			Core.OverlayCanvas.Children.Remove(cardPopup);
			cardPopup = null;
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
		HideCard();
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		bool preview = EditMode.Preview(OverlayName);
		if (!preview && (!game.IsBattlegroundsMatch || game.IsInMenu))
		{
			OnHide();
			return;
		}
		double wanted = Math.Max(0.5, Math.Min(2.5, Settings.Instance.scamScale));
		if (Math.Abs(scale.ScaleX - wanted) > 0.001)
		{
			scale.ScaleX = scale.ScaleY = wanted;
		}
		var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
		bool duos = game.IsBattlegroundsDuosMatch;
		string key = string.Join(",", tribes.OrderBy(t => t)) + "|" + duos + "|" + LobbyTribes.Complete + "|" + CardDb.Count;
		if (key != shownKey)
		{
			shownKey = key;
			Fill(CardDb.All.Where(c => c.IsBaconPoolMinion && c.TechLevel > 0 && (duos || !c.IsDuosExclusive)
				&& MinionTiersModule.InLobby(c, tribes, LobbyTribes.Complete) && IsScam(c))
				.OrderBy(c => c.TechLevel).ThenBy(c => c.Name).ToList());
		}
		Position();
		root.Visibility = Visibility.Visible;
	}

	private void Fill(List<Card> cards)
	{
		list.Children.Clear();
		if (cards.Count == 0)
		{
			list.Children.Add(new TextBlock { Text = "No scam minions in this lobby.", Foreground = Theme.Muted, FontSize = 11.5, Margin = new Thickness(4.0) });
			return;
		}
		foreach (var card in cards)
		{
			list.Children.Add(Row(card));
		}
	}

	private FrameworkElement Row(Card card)
	{
		var grid = new Grid { Margin = new Thickness(0, 0, 0, 2) };
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		var tier = new Border
		{
			Width = 20.0,
			Height = 20.0,
			CornerRadius = new CornerRadius(10.0),
			Background = Theme.AccentMid,
			BorderBrush = Theme.GoldLine,
			BorderThickness = new Thickness(1.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = new TextBlock { Text = card.TechLevel.ToString(), FontFamily = Theme.TitleFont, FontSize = 12.0, Foreground = Theme.Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
		};
		grid.Children.Add(tier);
		var art = new Border
		{
			Width = 42.0,
			Height = 24.0,
			Margin = new Thickness(6.0, 0, 6.0, 0),
			CornerRadius = new CornerRadius(3.0),
			Background = ArtCache.Art(card.Id) is ImageSource img ? new ImageBrush(img) { Stretch = Stretch.UniformToFill } : (Brush)Theme.Row,
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid.SetColumn(art, 1);
		grid.Children.Add(art);
		var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		text.Children.Add(new TextBlock { Text = card.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Text, TextTrimming = TextTrimming.CharacterEllipsis });
		text.Children.Add(new TextBlock { Text = AnomalyModule.Clean(card.Text), FontSize = 10.5, Foreground = Theme.Muted, TextTrimming = TextTrimming.CharacterEllipsis });
		Grid.SetColumn(text, 2);
		grid.Children.Add(text);
		var row = new Border
		{
			Child = grid,
			Background = Theme.Row,
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(4.0, 3.0, 4.0, 3.0)
		};
		row.MouseEnter += delegate
		{
			row.Background = Theme.RowHover;
			ShowCard(card, row);
		};
		row.MouseLeave += delegate
		{
			row.Background = Theme.Row;
			HideCard();
		};
		return row;
	}

	/// <summary>Its own spot: the right-hand column, below the comps, unless moved.</summary>
	private void Position()
	{
		var s = Settings.Instance;
		double height = Core.OverlayWindow.Height;
		double width = Core.OverlayWindow.Width;
		double left = s.scamLeft >= 0.0 ? s.scamLeft : width - 250.0 * scale.ScaleX - height * 0.03;
		double top = s.scamTop >= 0.0 ? s.scamTop : height * 0.56;
		Canvas.SetLeft(root, left);
		Canvas.SetTop(root, top);
		// The card opens on the side with more room.
		cardOnLeft = left + 125.0 * scale.ScaleX > width / 2.0;
	}

	private bool cardOnLeft = true;

	private Border cardPopup;

	private Image cardImage;

	/// <summary>The whole card, next to the panel, while a row is hovered.</summary>
	private void ShowCard(Card card, FrameworkElement row)
	{
		if (cardPopup == null)
		{
			cardImage = new Image { Width = 210.0 };
			cardPopup = new Border { Child = cardImage, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
			Core.OverlayCanvas.Children.Add(cardPopup);
			Panel.SetZIndex(cardPopup, 1300);
		}
		cardImage.Source = ArtCache.Card(card.Id);
		if (cardImage.Source == null)
		{
			return;
		}
		Point at = row.TransformToAncestor(Core.OverlayCanvas).Transform(new Point(0, 0));
		double panelLeft = Canvas.GetLeft(root);
		double panelWidth = root.ActualWidth * scale.ScaleX;
		double x = cardOnLeft ? panelLeft - 216.0 : panelLeft + panelWidth + 6.0;
		double y = Math.Max(0.0, Math.Min(Core.OverlayWindow.Height - 300.0, at.Y - 110.0));
		Canvas.SetLeft(cardPopup, x);
		Canvas.SetTop(cardPopup, y);
		cardPopup.Visibility = Visibility.Visible;
	}

	private void HideCard()
	{
		if (cardPopup != null)
		{
			cardPopup.Visibility = Visibility.Collapsed;
		}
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
		Settings.Instance.scamLeft = Math.Max(0.0, snapped.X);
		Settings.Instance.scamTop = Math.Max(0.0, snapped.Y);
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
			Settings.Instance.scamScale = Math.Max(0.5, Math.Min(2.5, next));
			Settings.Save();
			e.Handled = true;
		}
	}
}
