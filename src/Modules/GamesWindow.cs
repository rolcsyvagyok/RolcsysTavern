using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BGCompanion;

public class GamesWindow : Window
{
	private static GamesWindow instance;

	private readonly StackPanel list;

	private readonly TextBlock status;

	private readonly Button removeButton;

	private readonly List<(CheckBox Box, SessionData.SavedGame Game)> rows = new List<(CheckBox, SessionData.SavedGame)>();

	public static void ShowWindow()
	{
		if (instance == null)
		{
			instance = new GamesWindow();
			instance.Closed += delegate
			{
				instance = null;
			};
			instance.Show();
		}
		else
		{
			instance.Fill();
			instance.Activate();
		}
	}

	private GamesWindow()
	{
		base.Title = "Bob's Grotto: saved games";
		base.Width = 470.0;
		base.Height = 520.0;
		base.MinWidth = 380.0;
		base.MinHeight = 260.0;
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		// In front when it opens, but not "always on top": it must not float over other apps after alt-tab.
		base.Topmost = true;
		ContentRendered += delegate { Activate(); Topmost = false; };
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(12.0)
		};
		TextBlock element = new TextBlock
		{
			Text = "Tick the games to take out of your statistics (for example test games). They disappear from the stats page and the session panel, and won't come back.",
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		DockPanel.SetDock(element, Dock.Top);
		dockPanel.Children.Add(element);
		DockPanel dockPanel2 = new DockPanel
		{
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			LastChildFill = false
		};
		status = new TextBlock
		{
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = Brushes.Gray
		};
		removeButton = new Button
		{
			Content = "Remove selected",
			Padding = new Thickness(12.0, 5.0, 12.0, 5.0),
			IsEnabled = false
		};
		removeButton.Click += delegate
		{
			RemoveSelected();
		};
		Button button = new Button
		{
			Content = "Close",
			Padding = new Thickness(12.0, 5.0, 12.0, 5.0),
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0)
		};
		button.Click += delegate
		{
			Close();
		};
		DockPanel.SetDock(status, Dock.Left);
		DockPanel.SetDock(button, Dock.Right);
		DockPanel.SetDock(removeButton, Dock.Right);
		dockPanel2.Children.Add(status);
		dockPanel2.Children.Add(button);
		dockPanel2.Children.Add(removeButton);
		DockPanel.SetDock(dockPanel2, Dock.Bottom);
		dockPanel.Children.Add(dockPanel2);
		list = new StackPanel();
		dockPanel.Children.Add(new ScrollViewer
		{
			Content = list,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			BorderBrush = Brushes.LightGray,
			BorderThickness = new Thickness(1.0)
		});
		base.Content = dockPanel;
		Fill();
	}

	private void Fill()
	{
		this.list.Children.Clear();
		rows.Clear();
		List<SessionData.SavedGame> list;
		try
		{
			list = SessionData.LoadSavedGames();
		}
		catch (Exception ex)
		{
			Log.Session.Error("saved games: could not read the match history", ex);
			list = new List<SessionData.SavedGame>();
		}
		if (list.Count == 0)
		{
			this.list.Children.Add(new TextBlock
			{
				Text = "No saved games yet.",
				Margin = new Thickness(8.0),
				Foreground = Brushes.Gray
			});
		}
		foreach (SessionData.SavedGame item in list)
		{
			int? delta = item.Delta;
			object obj;
			if (delta.HasValue)
			{
				int valueOrDefault = delta.GetValueOrDefault();
				obj = ((valueOrDefault > 0) ? ("+" + valueOrDefault) : valueOrDefault.ToString());
			}
			else
			{
				obj = "–";
			}
			string text = (string)obj;
			CheckBox checkBox = new CheckBox
			{
				Margin = new Thickness(6.0, 3.0, 6.0, 3.0),
				Content = new TextBlock
				{
					Text = string.Format("{0:yyyy-MM-dd HH:mm}   {1}   {2}   ", (item.Start.Kind == DateTimeKind.Utc) ? item.Start.ToLocalTime() : item.Start, item.Duos ? "Duos" : "Solo", item.Hero) + ((item.Placement > 0) ? Ordinal(item.Placement) : "–") + "   " + text
				}
			};
			checkBox.Checked += delegate
			{
				UpdateStatus();
			};
			checkBox.Unchecked += delegate
			{
				UpdateStatus();
			};
			rows.Add((checkBox, item));
			this.list.Children.Add(checkBox);
		}
		UpdateStatus();
	}

	private void UpdateStatus()
	{
		int num = rows.Count(((CheckBox Box, SessionData.SavedGame Game) r) => r.Box.IsChecked == true);
		removeButton.IsEnabled = num > 0;
		status.Text = ((num > 0) ? $"{num} selected" : string.Format("{0} game{1}", rows.Count, (rows.Count == 1) ? "" : "s"));
	}

	private void RemoveSelected()
	{
		List<string> list = (from r in rows
			where r.Box.IsChecked == true
			select r.Game.Key).ToList();
		if (list.Count != 0 && MessageBox.Show(this, string.Format("Remove {0} game{1} from your statistics? This can't be undone.", list.Count, (list.Count == 1) ? "" : "s"), "Bob's Grotto", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
		{
			try
			{
				SessionData.RemoveGames(list);
			}
			catch (Exception ex)
			{
				Log.Session.Error("saved games: removing failed", ex);
				MessageBox.Show(this, "Removing failed, see the log.", "Bob's Grotto");
			}
			Fill();
		}
	}

	private static string Ordinal(int n)
	{
		return n + n switch
		{
			3 => "rd", 
			2 => "nd", 
			1 => "st", 
			_ => "th", 
		};
	}
}
