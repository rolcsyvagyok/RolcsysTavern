using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Hearthstone_Deck_Tracker.API;
using Hearthstone_Deck_Tracker.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace BGCompanion;

public class PartnerGiftsPanel
{
	public const string OverlayName = "Partner's Dark Discovery";

	private static readonly Brush GiftName = Theme.Frozen(Color.FromRgb(217, 166, byte.MaxValue));

	private readonly Border root;

	private readonly StackPanel list;

	private readonly ScaleTransform scale = new ScaleTransform(1.0, 1.0);

	private FrameworkElement header;

	private string shownKey;

	private DateTime lastRead = DateTime.MinValue;

	private List<Tier7Data.GiftOffer> offers;

	private bool dragging;

	private Point downMouse;

	private Point downPos;

	private readonly PartnerButtonReader memory = new PartnerButtonReader();

	private bool memoryUsed;

	private DateTime lastMemoryRead = DateTime.MinValue;

	private List<Tier7Data.GiftOffer> memoryOffers;

	public PartnerGiftsPanel()
	{
		list = new StackPanel
		{
			Margin = new Thickness(6.0, 6.0, 6.0, 6.0)
		};
		// ✕ hides the panel (comes back from the ⚙ menu, "Partner gifts").
		Grid hide = Hiding.HeaderButton(OverlayName, delegate
		{
			if (root != null)
			{
				root.Visibility = Visibility.Collapsed;
			}
		});
		FrameworkElement child = Theme.Frame("Partner's Dark Discovery", list, out header, hide, 260.0);
		header.ToolTip = "What your partner is choosing from in Dark Discovery (Hearthstone hides it while you watch). Drag to move, scroll to resize in Move & resize mode.";
		root = new Border
		{
			Background = Brushes.Transparent,
			Child = child,
			LayoutTransform = scale,
			Visibility = Visibility.Collapsed
		};
		header.MouseLeftButtonDown += OnDown;
		root.MouseMove += OnMove;
		root.MouseLeftButtonUp += OnUp;
		root.PreviewMouseWheel += OnWheel;
		Core.OverlayCanvas.Children.Add(root);
		OverlayLayout.Register(root, OverlayScene.Shop, 3);
		OverlayExtensions.SetIsOverlayHitTestVisible((DependencyObject)root, true);
		Panel.SetZIndex(root, 1000);
		SetScale(Settings.Instance.partnerGiftsScale);
		EditMode.Register(root, "Partner's Dark Discovery");
	}

	public void Clean()
	{
		EditMode.Unregister(root);
		Core.OverlayCanvas.Children.Remove(root);
	}

	public void Hide()
	{
		root.Visibility = Visibility.Collapsed;
	}

	private List<Tier7Data.GiftOffer> FromMemory()
	{
		memoryUsed = true;
		List<PartnerButtonReader.DiscoverChoice> source = memory.ReadDiscoverChoices();
		List<Tier7Data.GiftOffer> list = new List<Tier7Data.GiftOffer>();
		foreach (PartnerButtonReader.DiscoverChoice item in source.Where((PartnerButtonReader.DiscoverChoice c) => !string.IsNullOrEmpty(c.CardId)))
		{
			Card val = null;
			try
			{
				val = Database.GetCardFromId(item.CardId);
			}
			catch
			{
			}
			BoardMinion boardMinion = new BoardMinion
			{
				CardId = item.CardId,
				NormalId = item.CardId,
				Name = (((val != null) ? val.Name : null) ?? item.CardId)
			};
			if (item.Tags.TryGetValue(3567, out var value) && value > 0 && (!item.Tags.TryGetValue(202, out var value2) || value2 != 4))
			{
				boardMinion.Gifts.Add(new DarkGift
				{
					CardId = item.CardId,
					Name = (((val != null) ? val.Name : null) ?? item.CardId),
					Text = ((val != null) ? val.Text : null)
				});
				boardMinion.Name = "Dark Gift";
			}
			list.Add(new Tier7Data.GiftOffer
			{
				Minion = boardMinion,
				EntityId = (item.Tags.TryGetValue(53, out var value3) ? value3 : 0)
			});
		}
		if (list.Count <= 0)
		{
			return null;
		}
		return list;
	}

	public void Update()
	{
		// Size changed in the app window: apply it now.
		if (Math.Abs(scale.ScaleX - Settings.Instance.partnerGiftsScale) > 0.001)
		{
			SetScale(Settings.Instance.partnerGiftsScale);
		}
		if (!Settings.Instance.showPartnerGifts)
		{
			Hide();
			return;
		}
		if (!Core.Game.IsBattlegroundsMatch || Core.Game.IsInMenu || !Teammate.IsViewingTeammate())
		{
			if (EditMode.Preview("Partner's Dark Discovery"))
			{
				ShowSample();
				return;
			}
			offers = (memoryOffers = null);
			if (memoryUsed && (!Core.Game.IsBattlegroundsMatch || Core.Game.IsInMenu))
			{
				memory.Reset();
				memoryUsed = false;
			}
			Hide();
			return;
		}
		if ((DateTime.Now - lastRead).TotalSeconds >= 0.5)
		{
			lastRead = DateTime.Now;
			offers = Tier7Data.ReadPartnerGiftOffers();
			if (offers == null && (DateTime.Now - lastMemoryRead).TotalSeconds >= 1.5)
			{
				lastMemoryRead = DateTime.Now;
				try
				{
					memoryOffers = FromMemory();
				}
				catch (Exception ex)
				{
					memoryOffers = null;
					Log.DarkGift.Debug("partner discover screen not readable: " + ex.Message);
				}
			}
			offers = offers ?? memoryOffers;
		}
		if (offers == null || offers.Count == 0)
		{
			Hide();
			return;
		}
		Draw(offers);
		if (!dragging)
		{
			Position();
		}
		root.Visibility = Visibility.Visible;
	}

	private void ShowSample()
	{
		List<Tier7Data.GiftOffer> offer = new List<Tier7Data.GiftOffer>
		{
			new Tier7Data.GiftOffer
			{
				EntityId = -1,
				Minion = new BoardMinion
				{
					Name = "An offered minion",
					Gifts = 
					{
						new DarkGift
						{
							Name = "Dark Gift name",
							Text = "What the gift does shows here."
						}
					}
				}
			},
			new Tier7Data.GiftOffer
			{
				EntityId = -2,
				Minion = new BoardMinion
				{
					Name = "Another option",
					Gifts = 
					{
						new DarkGift
						{
							Name = "Dark Gift name",
							Text = "Its text."
						}
					}
				}
			}
		};
		Draw(offer, "sample");
		if (!dragging)
		{
			Position();
		}
		root.Visibility = Visibility.Visible;
	}

	private void Draw(List<Tier7Data.GiftOffer> offer, string tag = "")
	{
		string text = tag + "|" + string.Join(";", offer.Select((Tier7Data.GiftOffer o) => o.EntityId + (o.Picked ? "*" : "")));
		if (text == shownKey)
		{
			return;
		}
		shownKey = text;
		list.Children.Clear();
		bool flag = !offer.Any((Tier7Data.GiftOffer o) => o.Picked);
		list.Children.Add(Section(flag ? "CHOOSING FROM" : "LAST DARK DISCOVERY"));
		foreach (Tier7Data.GiftOffer item in offer)
		{
			list.Children.Add(Row(item.Minion, item.Picked));
		}
	}

	private static TextBlock Note(string text)
	{
		return new TextBlock
		{
			Text = text,
			FontFamily = Theme.Ui,
			FontSize = 11.5,
			Foreground = Theme.Muted,
			Margin = new Thickness(6.0, 6.0, 6.0, 6.0),
			TextWrapping = TextWrapping.Wrap
		};
	}

	private static TextBlock Section(string text)
	{
		return new TextBlock
		{
			Text = text,
			FontFamily = Theme.Ui,
			FontSize = 10.0,
			FontWeight = FontWeights.Bold,
			Foreground = Theme.Muted,
			Margin = new Thickness(2.0, 4.0, 0.0, 3.0)
		};
	}

	private static FrameworkElement Row(BoardMinion m, bool picked = false)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(54.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		Border border = new Border
		{
			Height = 26.0,
			CornerRadius = new CornerRadius(3.0),
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 2.0, 6.0, 0.0),
			Background = CompsPanel.ArtBrush(m.NormalId ?? m.CardId)
		};
		border.OpacityMask = new LinearGradientBrush(Colors.Black, Color.FromArgb(48, 0, 0, 0), 0.0);
		grid.Children.Add(border);
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = m.Name + (m.Golden ? " (golden)" : "") + (picked ? "  ✓ taken" : ""),
			FontFamily = Theme.Ui,
			FontSize = 11.0,
			Foreground = (picked ? Theme.Gold : Theme.Muted),
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		if (m.Gifts.Count == 0)
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = "Its Dark Gift couldn't be read",
				FontFamily = Theme.Ui,
				FontSize = 10.5,
				Foreground = Theme.Muted,
				FontStyle = FontStyles.Italic
			});
		}
		foreach (DarkGift gift in m.Gifts)
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = (gift.Name ?? "Dark Gift"),
				FontFamily = Theme.Ui,
				FontSize = 12.5,
				FontWeight = FontWeights.SemiBold,
				Foreground = GiftName,
				TextWrapping = TextWrapping.Wrap
			});
			if (!string.IsNullOrWhiteSpace(gift.Text))
			{
				stackPanel.Children.Add(new TextBlock
				{
					Text = gift.Text,
					FontFamily = Theme.Ui,
					FontSize = 10.5,
					Foreground = Theme.Text,
					Opacity = 0.85,
					TextWrapping = TextWrapping.Wrap,
					Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
				});
			}
		}
		Grid.SetColumn(stackPanel, 1);
		grid.Children.Add(stackPanel);
		return new Border
		{
			Child = grid,
			Background = Theme.Row,
			Padding = new Thickness(4.0, 3.0, 4.0, 3.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
		};
	}

	private void Position()
	{
		Settings instance = Settings.Instance;
		double height = Core.OverlayWindow.ViewHeight;
		double width = Core.OverlayWindow.ViewWidth;
		double length = ((instance.partnerGiftsLeft >= 0.0) ? instance.partnerGiftsLeft : (width - 260.0 * scale.ScaleX - height * 0.03));
		double length2 = ((instance.partnerGiftsTop >= 0.0) ? instance.partnerGiftsTop : (height * 0.36));
		Canvas.SetLeft(root, OverlayLayout.KeepIn(root, length));
		Canvas.SetTop(root, length2);
	}

	private void SetScale(double ratio)
	{
		ratio = Math.Max(0.5, Math.Min(ratio, 2.5));
		scale.ScaleX = ratio;
		scale.ScaleY = ratio;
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
		if (dragging)
		{
			if (e.LeftButton != MouseButtonState.Pressed)
			{
				OnUp(sender, null);
				return;
			}
			Point position = e.GetPosition(Core.OverlayCanvas);
			Point point = EditMode.Snap(root, downPos.X + position.X - downMouse.X, downPos.Y + position.Y - downMouse.Y, Canvas.GetLeft(root), Canvas.GetTop(root));
			Settings.Instance.partnerGiftsLeft = Math.Max(0.0, point.X);
			Settings.Instance.partnerGiftsTop = Math.Max(0.0, point.Y);
			Position();
		}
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
			SetScale(EditMode.SnapScale(root, scale.ScaleX, scale.ScaleX + ((e.Delta > 0) ? 0.1 : (-0.1))));
			Settings.Instance.partnerGiftsScale = scale.ScaleX;
			Settings.Save();
			Position();
			e.Handled = true;
		}
	}
}
