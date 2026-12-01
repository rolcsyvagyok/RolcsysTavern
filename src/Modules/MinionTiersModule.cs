using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;
using RolcsysBGHelper.Game;

namespace BGCompanion;

/// <summary>
/// Tavern tier buttons (1-7) at the top of the screen. Clicking one lists the minions (and tavern spells) of that
/// tier that can show up in this lobby, one column per tribe. Hovering a minion shows its text.
/// </summary>
public class MinionTiersModule : Module
{
	private const string EditName = "Minion tiers";

	private const double ColumnWidth = 150.0;

	private static readonly Regex Markup = new Regex(@"<[^>]+>|\[x\]|[$#](?=\d)|\{\d+\}", RegexOptions.Compiled);

	private Border root;

	private StackPanel bar;

	private Border listHost;

	private TextBlock details;

	private readonly List<Border> tierButtons = new List<Border>();

	private int selectedTier;

	private string shownKey;

	private int shownMyTier = -1;

	private bool mouseDown;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	public override string Name => "Minion tiers";

	public override ModuleLog Log => BGCompanion.Log.Tribes;

	public override bool EnabledInSettings => Settings.Instance.showMinionTiers;

	protected override void OnStart()
	{
		bar = new StackPanel { Orientation = Orientation.Horizontal };
		for (int tier = 1; tier <= 7; tier++)
		{
			bar.Children.Add(TierButton(tier));
		}
		details = new TextBlock
		{
			Foreground = Theme.Muted,
			FontSize = 12.0,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(10.0, 6.0, 10.0, 8.0),
			Text = "Hover a minion to read it."
		};
		listHost = new Border
		{
			Visibility = Visibility.Collapsed,
			Background = new SolidColorBrush(Color.FromArgb(235, 22, 24, 27)),
			BorderBrush = Theme.GoldLine,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(6.0),
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
		};
		var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
		var barPlate = new Border
		{
			Child = bar,
			Background = new SolidColorBrush(Color.FromArgb(200, 18, 20, 22)),
			BorderBrush = Theme.GoldLine,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(16.0),
			Padding = new Thickness(6.0, 2.0, 6.0, 2.0),
			HorizontalAlignment = HorizontalAlignment.Center
		};
		stack.Children.Add(barPlate);
		stack.Children.Add(listHost);
		root = new Border
		{
			Child = stack,
			Background = Brushes.Transparent,
			Visibility = Visibility.Collapsed,
			LayoutTransform = new ScaleTransform(1.0, 1.0)
		};
		root.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		OverlayExtensions.SetIsOverlayHitTestVisible(root, true);
		Core.OverlayCanvas.Children.Add(root);
		Panel.SetZIndex(root, 900);
		EditMode.Register(root, EditName);
	}

	protected override void OnStop()
	{
		if (root != null)
		{
			EditMode.Unregister(root);
			Core.OverlayCanvas.Children.Remove(root);
			root = null;
		}
		tierButtons.Clear();
		shownKey = null;
	}

	protected override void OnHide()
	{
		if (root != null)
		{
			root.Visibility = Visibility.Collapsed;
		}
	}

	protected override void OnUpdate()
	{
		var game = Core.Game;
		bool inGame = game.IsBattlegroundsMatch && !game.IsInMenu;
		if (root == null || !CardDb.Loaded || !(inGame || EditMode.Preview(EditName)))
		{
			OnHide();
			return;
		}
		root.Visibility = Visibility.Visible;
		double scale = Math.Max(0.5, Math.Min(2.0, Settings.Instance.minionTiersScale));
		var transform = (ScaleTransform)root.LayoutTransform;
		if (Math.Abs(transform.ScaleX - scale) > 0.001)
		{
			transform.ScaleX = transform.ScaleY = scale;
		}
		int myTier = inGame ? (game.Player.Hero?.GetTag(HearthDb.Enums.GameTag.PLAYER_TECH_LEVEL) ?? 0) : 0;
		if (myTier != shownMyTier)
		{
			shownMyTier = myTier;
			PaintButtons();
		}
		if (selectedTier > 0)
		{
			string key = selectedTier + "|" + string.Join(",", LobbyTribes.Seen.OrderBy(t => t)) + "|" + game.IsBattlegroundsDuosMatch;
			if (key != shownKey)
			{
				shownKey = key;
				BuildList(selectedTier, game.IsBattlegroundsDuosMatch);
			}
		}
		if (!mouseDown)
		{
			Place();
		}
	}

	private void Place()
	{
		var window = Core.OverlayWindow;
		double width = window.Width;
		double height = window.Height;
		root.UpdateLayout();
		double barWidth = bar.ActualWidth * ((ScaleTransform)root.LayoutTransform).ScaleX + 14.0;
		double left = Settings.Instance.minionTiersX < 0.0 ? (width - barWidth) / 2.0 : Settings.Instance.minionTiersX * width;
		double rootWidth = root.ActualWidth;
		// The bar stays where it was put; the list opens centred under it.
		Canvas.SetLeft(root, Math.Max(0.0, Math.Min(width - rootWidth, left + barWidth / 2.0 - rootWidth / 2.0)));
		Canvas.SetTop(root, Math.Max(0.0, Settings.Instance.minionTiersY * height));
	}

	private Border TierButton(int tier)
	{
		var image = new Image
		{
			Source = RolcsysBGHelper.App.Art.Get($"tier-{tier}.png"),
			Width = 30.0,
			Height = 30.0
		};
		var button = new Border
		{
			Child = image,
			Padding = new Thickness(3.0),
			Margin = new Thickness(1.0, 0.0, 1.0, 0.0),
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(0.0, 0.0, 0.0, 2.0),
			Cursor = Cursors.Hand,
			Background = Brushes.Transparent,
			Tag = tier
		};
		button.MouseLeftButtonUp += (s, e) =>
		{
			if (dragging)
			{
				return;
			}
			selectedTier = (selectedTier == tier) ? 0 : tier;
			shownKey = null;
			listHost.Visibility = (selectedTier > 0) ? Visibility.Visible : Visibility.Collapsed;
			PaintButtons();
			e.Handled = true;
		};
		tierButtons.Add(button);
		return button;
	}

	private void PaintButtons()
	{
		foreach (var b in tierButtons)
		{
			int tier = (int)b.Tag;
			b.Background = (tier == selectedTier) ? new SolidColorBrush(Color.FromArgb(90, 242, 179, 61)) : Brushes.Transparent;
			// Your current tavern tier is underlined.
			b.BorderBrush = (tier == shownMyTier) ? Theme.Gold : Brushes.Transparent;
			b.Opacity = (shownMyTier > 0 && tier > shownMyTier + 1 && tier != selectedTier) ? 0.65 : 1.0;
		}
	}

	/// <summary>Whether a card can show up in a lobby with these tribes.</summary>
	private static bool InLobby(Card card, HashSet<string> tribes, bool complete)
	{
		var races = card.Races.Where(r => !string.IsNullOrEmpty(r)).ToArray();
		if (races.Contains("ALL"))
		{
			return true;
		}
		if (races.Length > 0)
		{
			return races.Any(tribes.Contains);
		}
		// Neutral: some only come with certain tribes.
		return card.AssociatedRaces.Length == 0 || card.AssociatedRaces.Any(tribes.Contains);
	}

	private void BuildList(int tier, bool duos)
	{
		var tribes = new HashSet<string>(LobbyTribes.Seen, StringComparer.OrdinalIgnoreCase);
		bool complete = LobbyTribes.Complete;
		var cards = CardDb.All.Where(c => c.TechLevel == tier && (c.IsBaconPoolMinion || c.IsBaconPoolSpell) && (duos || !c.IsDuosExclusive) && InLobby(c, tribes, complete)).ToList();
		var columns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6.0, 6.0, 6.0, 0.0) };
		foreach (string tribe in tribes.OrderBy(TribeLabel))
		{
			AddColumn(columns, TribeLabel(tribe), cards.Where(c => c.IsBaconPoolMinion && (c.Races.Contains(tribe) || (c.Races.Length == 0 && c.AssociatedRaces.Contains(tribe)))).OrderBy(c => c.Name));
		}
		AddColumn(columns, "All tribes", cards.Where(c => c.IsBaconPoolMinion && c.Races.Contains("ALL")).OrderBy(c => c.Name));
		AddColumn(columns, "Neutral", cards.Where(c => c.IsBaconPoolMinion && c.Races.Length == 0 && c.AssociatedRaces.Length == 0).OrderBy(c => c.Name));
		AddColumn(columns, "Spells", cards.Where(c => c.IsBaconPoolSpell).OrderBy(c => c.Name));
		var content = new StackPanel();
		var title = new TextBlock
		{
			Text = $"Tavern tier {tier}" + (complete ? "" : tribes.Count == 0 ? "  ·  lobby tribes not found yet: showing neutral minions and spells" : $"  ·  showing the {tribes.Count} tribe(s) found so far"),
			FontFamily = Theme.TitleFont,
			FontSize = 14.0,
			Foreground = Theme.Gold,
			Margin = new Thickness(10.0, 8.0, 10.0, 0.0)
		};
		content.Children.Add(title);
		content.Children.Add(columns);
		details.Text = "Hover a minion to read it.";
		content.Children.Add(details);
		listHost.Child = content;
		Log.Debug($"minion tiers: tier {tier}, {cards.Count} cards, tribes {string.Join(",", tribes)}");
	}

	private void AddColumn(Panel columns, string header, IEnumerable<Card> cards)
	{
		var list = cards.ToList();
		if (list.Count == 0)
		{
			return;
		}
		var column = new StackPanel { Width = ColumnWidth, Margin = new Thickness(4.0, 0.0, 4.0, 0.0) };
		column.Children.Add(new TextBlock
		{
			Text = header.ToUpperInvariant() + $"  {list.Count}",
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold,
			Foreground = Theme.Muted,
			Margin = new Thickness(2.0, 4.0, 0.0, 4.0)
		});
		foreach (var card in list)
		{
			column.Children.Add(Row(card));
		}
		columns.Children.Add(column);
	}

	private FrameworkElement Row(Card card)
	{
		var grid = new Grid { Margin = new Thickness(0.0, 1.0, 0.0, 1.0), Background = Brushes.Transparent };
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28.0) });
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		var art = new Ellipse
		{
			Width = 24.0,
			Height = 24.0,
			Fill = DeityIcon.ArtBrush(card.Id) ?? (Brush)Theme.Muted,
			Stroke = Theme.GoldLine,
			StrokeThickness = 1.0
		};
		grid.Children.Add(art);
		var name = new TextBlock
		{
			Text = card.Name,
			FontSize = 12.0,
			Foreground = Brushes.White,
			TextTrimming = TextTrimming.CharacterEllipsis,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(4.0, 0.0, 4.0, 0.0)
		};
		Grid.SetColumn(name, 1);
		grid.Children.Add(name);
		if (card.IsBaconPoolMinion)
		{
			var stats = new TextBlock
			{
				Text = $"{card.Attack}/{card.Health}",
				FontSize = 11.0,
				Foreground = Theme.Muted,
				VerticalAlignment = VerticalAlignment.Center
			};
			Grid.SetColumn(stats, 2);
			grid.Children.Add(stats);
		}
		grid.MouseEnter += delegate
		{
			grid.Background = new SolidColorBrush(Color.FromArgb(40, 242, 179, 61));
			string text = Markup.Replace(card.Text ?? "", "").Replace("\n", " ").Replace("  ", " ").Trim();
			details.Text = card.Name + (card.IsBaconPoolMinion ? $"  {card.Attack}/{card.Health}" : "") + (text.Length > 0 ? "  —  " + text : "");
			details.Foreground = Brushes.White;
		};
		grid.MouseLeave += delegate
		{
			grid.Background = Brushes.Transparent;
		};
		return grid;
	}

	private static string TribeLabel(string tribe)
	{
		if (TribesStrip.Tribes.TryGetValue(tribe, out var info))
		{
			return info.Label;
		}
		string lower = tribe.ToLowerInvariant();
		return char.ToUpperInvariant(lower[0]) + lower.Substring(1);
	}

	private void OnDown(object sender, MouseButtonEventArgs e)
	{
		if (Settings.Instance.editOverlays)
		{
			mouseDown = true;
			dragging = false;
			downMouse = e.GetPosition(Core.OverlayCanvas);
			downPos = new Point(Canvas.GetLeft(root), Canvas.GetTop(root));
			root.CaptureMouse();
			e.Handled = true;
		}
	}

	private void OnMove(object sender, MouseEventArgs e)
	{
		if (!mouseDown)
		{
			return;
		}
		if (e.LeftButton != MouseButtonState.Pressed)
		{
			OnUp(sender, null);
			return;
		}
		Point p = e.GetPosition(Core.OverlayCanvas);
		if (dragging || Math.Abs(p.X - downMouse.X) + Math.Abs(p.Y - downMouse.Y) >= 4.0)
		{
			dragging = true;
			double width = Core.OverlayWindow.Width;
			double height = Core.OverlayWindow.Height;
			Point snapped = EditMode.Snap(root, downPos.X + p.X - downMouse.X, downPos.Y + p.Y - downMouse.Y, Canvas.GetLeft(root), Canvas.GetTop(root));
			double left = Math.Max(0.0, Math.Min(width - root.ActualWidth, snapped.X));
			double top = Math.Max(0.0, Math.Min(height - root.ActualHeight, snapped.Y));
			Canvas.SetLeft(root, left);
			Canvas.SetTop(root, top);
			double barWidth = bar.ActualWidth * ((ScaleTransform)root.LayoutTransform).ScaleX + 14.0;
			Settings.Instance.minionTiersX = (left + root.ActualWidth / 2.0 - barWidth / 2.0) / width;
			Settings.Instance.minionTiersY = top / height;
		}
	}

	private void OnUp(object sender, MouseButtonEventArgs e)
	{
		if (!mouseDown)
		{
			return;
		}
		mouseDown = false;
		root.ReleaseMouseCapture();
		if (dragging)
		{
			Settings.Save();
		}
		dragging = false;
		if (e != null)
		{
			e.Handled = true;
		}
	}
}
