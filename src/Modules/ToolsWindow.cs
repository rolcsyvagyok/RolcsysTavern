using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace BGCompanion;

public class ToolsWindow : Window
{
	private static ToolsWindow instance;

	private readonly Button deityButton;

	public static void ShowWindow()
	{
		RolcsysBGHelper.App.MainWindow.ShowWindow("General");
	}

	private static void ShowOldWindow()
	{
		if (instance == null)
		{
			instance = new ToolsWindow();
			instance.Closed += delegate
			{
				instance = null;
			};
			instance.Show();
		}
		else
		{
			instance.Activate();
		}
	}

	private ToolsWindow()
	{
		base.Title = "Bob's Grotto tools";
		base.SizeToContent = SizeToContent.WidthAndHeight;
		base.ResizeMode = ResizeMode.NoResize;
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		// In front when it opens, but not "always on top": it must not float over other apps after alt-tab.
		base.Topmost = true;
		ContentRendered += delegate { Activate(); Topmost = false; };
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(14.0),
			MinWidth = 260.0
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = $"Bob's Grotto {BGCompanionPlugin.PluginVersion}",
			FontWeight = FontWeights.Bold,
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
		});
		deityButton = AddButton(stackPanel, DeityLabel(), SwitchDeity);
		stackPanel.Children.Add(new TextBlock
		{
			Text = "Partner's Dark Gift uses left:",
			Margin = new Thickness(0.0, 6.0, 0.0, 4.0)
		});
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		for (int num = Settings.Instance.darkGiftMaxUses; num >= 0; num--)
		{
			int value = num;
			Button button = new Button
			{
				Content = value.ToString(),
				Width = 40.0,
				Padding = new Thickness(0.0, 4.0, 0.0, 4.0),
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
			};
			button.Click += delegate
			{
				DarkGiftCounter.PendingPartnerUsesLeft = value;
				Log.DarkGift.Info($"Tools: partner uses left set to {value}");
			};
			stackPanel2.Children.Add(button);
		}
		stackPanel.Children.Add(stackPanel2);
		stackPanel.Children.Add(new TextBlock
		{
			Text = "Favourite tribes:",
			Margin = new Thickness(0.0, 2.0, 0.0, 4.0)
		});
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = 3,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		HashSet<string> hashSet = TribesStrip.Favourites();
		foreach (KeyValuePair<string, (string, string)> item in from t in TribesStrip.Tribes
			where t.Key != "ABERRATION"
			orderby t.Value.Label
			select t)
		{
			string race = item.Key;
			CheckBox checkBox = new CheckBox
			{
				Content = item.Value.Item1,
				IsChecked = hashSet.Contains(race),
				Margin = new Thickness(0.0, 2.0, 8.0, 2.0)
			};
			checkBox.Checked += delegate
			{
				TribesStrip.SetFavourite(race, favourite: true);
			};
			checkBox.Unchecked += delegate
			{
				TribesStrip.SetFavourite(race, favourite: false);
			};
			uniformGrid.Children.Add(checkBox);
		}
		stackPanel.Children.Add(uniformGrid);
		CheckBox checkBox2 = new CheckBox
		{
			Content = "Show top compositions in game",
			IsChecked = Settings.Instance.showCompsPanel,
			Margin = new Thickness(0.0, 2.0, 0.0, 8.0)
		};
		checkBox2.Checked += delegate
		{
			Settings.Instance.showCompsPanel = true;
			Settings.Save();
			Log.Tier7.Info("Tools: comps panel on");
		};
		checkBox2.Unchecked += delegate
		{
			Settings.Instance.showCompsPanel = false;
			Settings.Save();
			Log.Tier7.Info("Tools: comps panel off");
		};
		stackPanel.Children.Add(checkBox2);
		AddButton(stackPanel, "Show match history panel", delegate
		{
			SessionModule.OpenRequested = true;
		});
		AddButton(stackPanel, "Open stats page", StatsPage.Open);
		AddButton(stackPanel, "Remove games from stats…", GamesWindow.ShowWindow);
		AddButton(stackPanel, "Open match history file", OpenMatchHistory);
		AddButton(stackPanel, "Open log folder", OpenLogFolder);
		AddButton(stackPanel, "Open settings file", OpenSettingsFile);
		AddButton(stackPanel, "Reset all settings", ResetSettings);
		base.Content = stackPanel;
	}

	private static Button AddButton(Panel panel, string text, Action onClick)
	{
		Button button = new Button
		{
			Content = text,
			Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		};
		button.Click += delegate
		{
			try
			{
				onClick();
			}
			catch (Exception ex)
			{
				Log.Core.Error("Tools button '" + text + "' failed", ex);
			}
		};
		panel.Children.Add(button);
		return button;
	}

	private static string DeityLabel()
	{
		string text = (Settings.Instance.testDeity ?? "").Trim().ToLowerInvariant();
		string text2 = ((text == "cthun") ? "C'Thun" : ((text == "yshaarj") ? "Y'Shaarj" : ((text == "nzoth") ? "N'Zoth" : "off (real deity)")));
		return "Test deity: " + text2 + "  -  click to switch";
	}

	private void SwitchDeity()
	{
		string text = (Settings.Instance.testDeity ?? "").Trim().ToLowerInvariant();
		Settings.Instance.testDeity = ((text == "") ? "CThun" : ((text == "cthun") ? "YShaarj" : ((text == "yshaarj") ? "NZoth" : "")));
		Settings.Save();
		Log.Deity.Info("Tools: test deity set to '" + Settings.Instance.testDeity + "'");
		deityButton.Content = DeityLabel();
	}

	public static void OpenMatchHistory()
	{
		if (File.Exists(SessionData.HistoryPath))
		{
			Process.Start("explorer.exe", "/select,\"" + SessionData.HistoryPath + "\"");
		}
		else
		{
			MessageBox.Show("No match history yet: it's created after your first Battlegrounds game with Bob's Grotto running.", "Bob's Grotto", MessageBoxButton.OK, MessageBoxImage.Asterisk);
		}
		Log.Session.Info("Tools: opened match history");
	}

	private static void OpenLogFolder()
	{
		Directory.CreateDirectory(Settings.Folder);
		Process.Start("explorer.exe", "\"" + Settings.Folder + "\"");
		Log.Core.Info("Tools: opened log folder");
	}

	private static void OpenSettingsFile()
	{
		Settings.Save();
		Process.Start("notepad.exe", "\"" + Path.Combine(Settings.Folder, "BGCompanionSettings.xml") + "\"");
		Log.Core.Info("Tools: opened settings file");
	}

	private void ResetSettings()
	{
		if (MessageBox.Show(this, "Reset all Bob's Grotto settings to their defaults?", "Bob's Grotto", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
		{
			Settings.Reset();
			deityButton.Content = DeityLabel();
		}
	}
}
