using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using Voidstrap.Models;
using Voidstrap.Resources;
using Voidstrap.UI.Elements.Dialogs;
using Wpf.Ui.Controls;
using Wpf.Ui.Mvvm.Contracts;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class FastFlagEditorPage : UiPage, IComponentConnector
{
	public class FlagHistoryEntry
	{
		public string FlagName { get; set; }

		public string? OldValue { get; set; }

		public string? NewValue { get; set; }

		public DateTime Timestamp { get; set; }

		public override string ToString()
		{
			return $"{Timestamp:HH:mm:ss} - '{FlagName}' changed from '{OldValue}' to '{NewValue}'";
		}
	}

	private readonly ObservableCollection<FastFlag> _fastFlagList = new ObservableCollection<FastFlag>();

	private readonly ObservableCollection<FlagHistoryEntry> _flagHistory = new ObservableCollection<FlagHistoryEntry>();

	private Dictionary<string, DateTime> flagTimeAdded = new Dictionary<string, DateTime>();

	private bool _showPresets = true;

	private string _searchFilter = string.Empty;

	private string _lastSearch = string.Empty;

	private DateTime _lastSearchTime = DateTime.MinValue;

	private const int _debounceDelay = 70;

	private CancellationTokenSource? _searchCancellationTokenSource;

	public FastFlagEditorPage()
	{
		InitializeComponent();
		SetDefaultStates();
		HistoryListBox.ItemsSource = _flagHistory;
	}

	private void SetDefaultStates()
	{
		TogglePresetsButton.IsChecked = true;
	}

	private void ReloadList()
	{
		_fastFlagList.Clear();
		IEnumerable<string> values = FastFlagManager.PresetFlags.Values;
		foreach (KeyValuePair<string, object> item2 in App.FastFlags.Prop.OrderBy<KeyValuePair<string, object>, string>((KeyValuePair<string, object> x) => x.Key))
		{
			if ((_showPresets || !values.Contains(item2.Key)) && item2.Key.Contains(_searchFilter, StringComparison.OrdinalIgnoreCase))
			{
				FastFlag item = new FastFlag
				{
					Name = item2.Key,
					Value = (item2.Value?.ToString() ?? string.Empty),
					Preset = (values.Contains(item2.Key) ? "pack://application:,,,/Resources/Checkmark.ico" : "pack://application:,,,/Resources/CrossMark.ico")
				};
				_fastFlagList.Add(item);
			}
		}
		if (DataGrid.ItemsSource == null)
		{
			DataGrid.ItemsSource = _fastFlagList;
		}
		UpdateTotalFlagsCount();
		UpdateCrashRate();
	}

	private void UpdateCrashRate()
	{
		int count = DataGrid.Items.Count;
		double num = 0.2;
		double val = (double)count * num;
		val = Math.Min(val, 100.0);
		string text = ((val % 1.0 == 0.0) ? val.ToString("0") : val.ToString("0.##"));
		CrashRateTextBlock.Text = "Crash: " + text + "%";
	}

	private void AddToHistory(string flagName, string? newValue)
	{
		string value = App.FastFlags.GetValue(flagName);
		FlagHistoryEntry item = new FlagHistoryEntry
		{
			FlagName = flagName,
			OldValue = value,
			NewValue = newValue,
			Timestamp = DateTime.Now
		};
		_flagHistory.Add(item);
	}

	private void UpdateTotalFlagsCount()
	{
		TotalFlagsTextBlock.Text = $"Total flags: {_fastFlagList.Count}";
	}

	private void ClearSearch(bool refresh = true)
	{
		SearchTextBox.Text = "";
		_searchFilter = "";
		if (refresh)
		{
			ReloadList();
		}
	}

	private void ShowAddDialog()
	{
		AddFastFlagDialog addFastFlagDialog = new AddFastFlagDialog();
		addFastFlagDialog.ShowDialog();
		if (addFastFlagDialog.Result == MessageBoxResult.OK)
		{
			if (addFastFlagDialog.Tabs.SelectedIndex == 0)
			{
				AddSingle(addFastFlagDialog.FlagNameTextBox.Text.Trim(), addFastFlagDialog.FlagValueTextBox.Text);
			}
			else if (addFastFlagDialog.Tabs.SelectedIndex == 1)
			{
				ImportJSON(addFastFlagDialog.JsonTextBox.Text);
			}
		}
	}

	private void ShowProfilesDialog()
	{
		FlagProfilesDialog flagProfilesDialog = new FlagProfilesDialog();
		flagProfilesDialog.ShowDialog();
		if (flagProfilesDialog.Result != MessageBoxResult.OK)
		{
			return;
		}
		if (flagProfilesDialog.Tabs.SelectedIndex == 0)
		{
			App.FastFlags.SaveBackup(flagProfilesDialog.SaveBackup.Text);
		}
		else if (flagProfilesDialog.Tabs.SelectedIndex == 1)
		{
			if (flagProfilesDialog.LoadBackup.SelectedValue == null)
			{
				return;
			}
			App.FastFlags.LoadBackup(flagProfilesDialog.LoadBackup.SelectedValue.ToString(), flagProfilesDialog.ClearFlags.IsChecked);
		}
		Thread.Sleep(1000);
		ReloadList();
	}

	private async void ShowFFlagSearchDialog()
	{
		new FFlagSearchDialog().ShowDialog();
		await Task.Delay(1000);
		ReloadList();
	}

	private void AddSingle(string name, string value)
	{
		FastFlag fastFlag;
		if (App.FastFlags.GetValue(name) == null)
		{
			fastFlag = new FastFlag
			{
				Name = name,
				Value = value
			};
			if (!name.Contains(_searchFilter, StringComparison.OrdinalIgnoreCase))
			{
				ClearSearch();
			}
			App.FastFlags.SetValue(fastFlag.Name, fastFlag.Value);
			_fastFlagList.Add(fastFlag);
		}
		else
		{
			Frontend.ShowMessageBox(Strings.Menu_FastFlagEditor_AlreadyExists, MessageBoxImage.Asterisk);
			bool flag = false;
			if (!_showPresets && FastFlagManager.PresetFlags.Values.Contains(name))
			{
				TogglePresetsButton.IsChecked = true;
				_showPresets = true;
				flag = true;
			}
			if (!name.Contains(_searchFilter, StringComparison.OrdinalIgnoreCase))
			{
				ClearSearch(refresh: false);
				flag = true;
			}
			if (flag)
			{
				ReloadList();
			}
			fastFlag = _fastFlagList.FirstOrDefault((FastFlag x) => x.Name == name);
		}
		DataGrid.SelectedItem = fastFlag;
		DataGrid.ScrollIntoView(fastFlag);
		UpdateTotalFlagsCount();
		UpdateCrashRate();
	}

	private void ImportJSON(string json)
	{
		Dictionary<string, object> list = null;
		json = json.Trim();
		if (!json.StartsWith('{'))
		{
			json = "{" + json;
		}
		if (!json.EndsWith('}'))
		{
			int num = json.LastIndexOf('}');
			json = ((num != -1) ? json.Substring(0, num + 1) : (json + "}"));
		}
		try
		{
			JsonSerializerOptions options = new JsonSerializerOptions
			{
				ReadCommentHandling = JsonCommentHandling.Skip,
				AllowTrailingCommas = true
			};
			list = JsonSerializer.Deserialize<Dictionary<string, object>>(json, options);
			if (list == null)
			{
				throw new Exception("JSON deserialization returned null");
			}
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox(string.Format(Strings.Menu_FastFlagEditor_InvalidJSON, ex.Message), MessageBoxImage.Hand);
			ShowAddDialog();
			return;
		}
		IEnumerable<string> source = from x in App.FastFlags.Prop
			where list.ContainsKey(x.Key)
			select x.Key;
		bool flag = false;
		if (source.Any())
		{
			int num2 = source.Count();
			string text = string.Format(Strings.Menu_FastFlagEditor_ConflictingImport, num2, string.Join(", ", source.Take(25)));
			if (num2 > 25)
			{
				text += "...";
			}
			flag = Frontend.ShowMessageBox(text, MessageBoxImage.Question, MessageBoxButton.YesNo) == MessageBoxResult.Yes;
		}
		foreach (KeyValuePair<string, object> item in list)
		{
			if ((!App.FastFlags.Prop.ContainsKey(item.Key) || flag) && item.Value != null)
			{
				string text2 = item.Value.ToString();
				if (text2 != null)
				{
					App.FastFlags.SetValue(item.Key, text2);
				}
			}
		}
		ClearSearch();
	}

	private void Page_Loaded(object sender, RoutedEventArgs e)
	{
		ReloadList();
	}

	private void DataGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
	{
		if (e.EditAction != DataGridEditAction.Commit || !(e.Row.DataContext is FastFlag fastFlag) || !(e.EditingElement is System.Windows.Controls.TextBox { Text: var text } textBox))
		{
			return;
		}
		switch (e.Column.Header as string)
		{
		case "Name":
		{
			string name = fastFlag.Name;
			string text3 = text;
			if (text3 == name)
			{
				return;
			}
			if (App.FastFlags.GetValue(text3) != null)
			{
				Frontend.ShowMessageBox(Strings.Menu_FastFlagEditor_AlreadyExists, MessageBoxImage.Asterisk);
				e.Cancel = true;
				textBox.Text = name;
				return;
			}
			if (flagTimeAdded.ContainsKey(name))
			{
				flagTimeAdded[text3] = flagTimeAdded[name];
				flagTimeAdded.Remove(name);
			}
			AddToHistory(name, null);
			App.FastFlags.SetValue(name, null);
			App.FastFlags.SetValue(text3, fastFlag.Value);
			AddToHistory(text3, fastFlag.Value);
			if (!text3.Contains(_searchFilter, StringComparison.OrdinalIgnoreCase))
			{
				ClearSearch();
			}
			fastFlag.Name = text3;
			break;
		}
		case "Value":
		{
			string value = fastFlag.Value;
			string text2 = text;
			if (string.IsNullOrEmpty(value) && !string.IsNullOrEmpty(text2))
			{
				flagTimeAdded[fastFlag.Name] = DateTime.Now;
				AddToHistory(fastFlag.Name, text2);
			}
			else if (value != text2)
			{
				flagTimeAdded[fastFlag.Name] = DateTime.Now;
				AddToHistory(fastFlag.Name, text2);
			}
			App.FastFlags.SetValue(fastFlag.Name, text2);
			break;
		}
		}
		UpdateTotalFlagsCount();
		UpdateCrashRate();
	}

	private void BackButton_Click(object sender, RoutedEventArgs e)
	{
		if (Window.GetWindow(this) is INavigationWindow navigationWindow)
		{
			navigationWindow.Navigate(typeof(FastFlagsPage));
		}
	}

	private void AddButton_Click(object sender, RoutedEventArgs e)
	{
		ShowAddDialog();
	}

	private void FlagProfiles_Click(object sender, RoutedEventArgs e)
	{
		ShowProfilesDialog();
	}

	private void FlagFind_Click(object sender, RoutedEventArgs e)
	{
		ShowFFlagSearchDialog();
	}

	private void DeleteButton_Click(object sender, RoutedEventArgs e)
	{
		List<FastFlag> list = new List<FastFlag>();
		foreach (FastFlag selectedItem in DataGrid.SelectedItems)
		{
			list.Add(selectedItem);
		}
		foreach (FastFlag item in list)
		{
			_fastFlagList.Remove(item);
			App.FastFlags.SetValue(item.Name, null);
		}
		UpdateTotalFlagsCount();
		UpdateCrashRate();
	}

	private void ToggleButton_Click(object sender, RoutedEventArgs e)
	{
		if (sender is ToggleButton toggleButton)
		{
			DataGrid.Columns[0].Visibility = ((toggleButton.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
			_showPresets = toggleButton.IsChecked ?? true;
			ReloadList();
		}
	}

	private void ExportJSONButton_Click(object sender, RoutedEventArgs e)
	{
		Dictionary<string, object> prop = App.FastFlags.Prop;
		IOrderedEnumerable<IGrouping<string, KeyValuePair<string, object>>> orderedEnumerable = from g in prop.GroupBy(delegate(KeyValuePair<string, object> kvp)
			{
				Match match = Regex.Match(kvp.Key, "^[A-Z]+[a-z]*");
				return (!match.Success) ? "Other" : match.Value;
			})
			orderby g.Key
			select g;
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("{");
		int count = prop.Count;
		int num = 0;
		int num2 = 0;
		foreach (IGrouping<string, KeyValuePair<string, object>> item in orderedEnumerable)
		{
			if (num2 > 0)
			{
				stringBuilder.AppendLine();
			}
			foreach (KeyValuePair<string, object> item2 in item.OrderByDescending((KeyValuePair<string, object> kvp) => kvp.Key.Length + (kvp.Value?.ToString()?.Length).GetValueOrDefault()))
			{
				num++;
				bool num3 = num == count;
				string text = $"    \"{item2.Key}\": \"{item2.Value}\"";
				if (!num3)
				{
					text += ",";
				}
				stringBuilder.AppendLine(text);
			}
			num2++;
		}
		stringBuilder.AppendLine("}");
		SaveJSONToFile(stringBuilder.ToString());
	}

	private void CopyJSONButton_Click1(object sender, RoutedEventArgs e)
	{
		Clipboard.SetText(JsonSerializer.Serialize(App.FastFlags.Prop, new JsonSerializerOptions
		{
			WriteIndented = true
		}));
	}

	private void CopyJSONButton_Click2(object sender, RoutedEventArgs e)
	{
		Dictionary<string, object> prop = App.FastFlags.Prop;
		IOrderedEnumerable<IGrouping<string, KeyValuePair<string, object>>> orderedEnumerable = from g in prop.GroupBy(delegate(KeyValuePair<string, object> kvp)
			{
				Match match = Regex.Match(kvp.Key, "^[A-Z]+[a-z]*");
				return (!match.Success) ? "Other" : match.Value;
			})
			orderby g.Key
			select g;
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("{");
		int count = prop.Count;
		int num = 0;
		int num2 = 0;
		foreach (IGrouping<string, KeyValuePair<string, object>> item in orderedEnumerable)
		{
			if (num2 > 0)
			{
				stringBuilder.AppendLine();
			}
			foreach (KeyValuePair<string, object> item2 in item.OrderByDescending((KeyValuePair<string, object> kvp) => kvp.Key.Length + (kvp.Value?.ToString()?.Length).GetValueOrDefault()))
			{
				num++;
				bool num3 = num == count;
				string text = $"    \"{item2.Key}\": \"{item2.Value}\"";
				if (!num3)
				{
					text += ",";
				}
				stringBuilder.AppendLine(text);
			}
			num2++;
		}
		stringBuilder.AppendLine("}");
		Clipboard.SetText(stringBuilder.ToString());
	}

	private void SaveJSONToFile(string json)
	{
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Filter = "JSON files (*.json)|*.json|Text files (*.txt)|*.txt",
			Title = "Save JSON or TXT File",
			FileName = "VoidstrapExport.json"
		};
		if (saveFileDialog.ShowDialog() != true)
		{
			return;
		}
		try
		{
			string text = saveFileDialog.FileName;
			if (string.IsNullOrEmpty(Path.GetExtension(text)))
			{
				text += ".json";
			}
			File.WriteAllText(text, json);
			Frontend.ShowMessageBox("JSON file saved successfully!", MessageBoxImage.Asterisk);
		}
		catch (IOException ex)
		{
			Frontend.ShowMessageBox("Error saving file: " + ex.Message, MessageBoxImage.Hand);
		}
		catch (UnauthorizedAccessException ex2)
		{
			Frontend.ShowMessageBox("Permission error: " + ex2.Message, MessageBoxImage.Hand);
		}
		catch (Exception ex3)
		{
			Frontend.ShowMessageBox("Unexpected error: " + ex3.Message, MessageBoxImage.Hand);
		}
	}

	private void ShowDeleteAllFlagsConfirmation()
	{
		if (Frontend.ShowMessageBox("Are you sure you want to delete all flags?", MessageBoxImage.Exclamation, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
		{
			return;
		}
		if (!HasFlagsToDelete())
		{
			ShowInfoMessage("There are no flags to delete.");
			return;
		}
		try
		{
			DeleteAllFlags();
			ReloadUI();
		}
		catch (Exception ex)
		{
			HandleError(ex);
		}
	}

	private bool HasFlagsToDelete()
	{
		if (!_fastFlagList.Any())
		{
			return App.FastFlags.Prop.Any();
		}
		return true;
	}

	private void DeleteAllFlags()
	{
		_fastFlagList.Clear();
		foreach (string item in App.FastFlags.Prop.Keys.ToList())
		{
			App.FastFlags.SetValue(item, null);
		}
	}

	private void ReloadUI()
	{
		ReloadList();
	}

	private void ShowInfoMessage(string message)
	{
		Frontend.ShowMessageBox(message, MessageBoxImage.Asterisk);
	}

	private void HandleError(Exception ex)
	{
		Frontend.ShowMessageBox("An error occurred while deleting flags:\n" + ex.Message, MessageBoxImage.Hand);
		LogError(ex);
	}

	private void LogError(Exception ex)
	{
		Console.WriteLine(ex.ToString());
	}

	private void DeleteAllButton_Click(object sender, RoutedEventArgs e)
	{
		ShowDeleteAllFlagsConfirmation();
	}

	private async void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		if (!(sender is System.Windows.Controls.TextBox textBox))
		{
			return;
		}
		string newSearch = textBox.Text.Trim();
		if (newSearch == _lastSearch && (DateTime.Now - _lastSearchTime).TotalMilliseconds < 70.0)
		{
			return;
		}
		_searchCancellationTokenSource?.Cancel();
		_searchCancellationTokenSource = new CancellationTokenSource();
		_searchFilter = newSearch;
		_lastSearch = newSearch;
		_lastSearchTime = DateTime.Now;
		try
		{
			await Task.Delay(70, _searchCancellationTokenSource.Token);
			if (!_searchCancellationTokenSource.Token.IsCancellationRequested)
			{
				base.Dispatcher.Invoke(delegate
				{
					ReloadList();
					ShowSearchSuggestion(newSearch);
				});
			}
		}
		catch (TaskCanceledException)
		{
		}
	}

	private void ShowSearchSuggestion(string searchFilter)
	{
		if (string.IsNullOrWhiteSpace(searchFilter))
		{
			AnimateSuggestionVisibility(0.0);
			return;
		}
		string text = (from flag in App.FastFlags.Prop.Keys
			where flag.Contains(searchFilter, StringComparison.OrdinalIgnoreCase)
			orderby !flag.StartsWith(searchFilter, StringComparison.OrdinalIgnoreCase), flag.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase), flag.Length
			select flag).FirstOrDefault();
		if (!string.IsNullOrEmpty(text))
		{
			SuggestionKeywordRun.Text = text;
			AnimateSuggestionVisibility(1.0);
		}
		else
		{
			AnimateSuggestionVisibility(0.0);
		}
	}

	private void SuggestionTextBlock_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
	{
		string text = SuggestionKeywordRun.Text;
		if (!string.IsNullOrEmpty(text))
		{
			SearchTextBox.Text = text;
			SearchTextBox.CaretIndex = text.Length;
		}
	}

	private void AnimateSuggestionVisibility(double targetOpacity)
	{
		CubicEase easingFunction = new CubicEase
		{
			EasingMode = EasingMode.EaseInOut
		};
		DoubleAnimation doubleAnimation = new DoubleAnimation
		{
			To = targetOpacity,
			Duration = TimeSpan.FromMilliseconds(250.0),
			EasingFunction = easingFunction
		};
		DoubleAnimation animation = new DoubleAnimation
		{
			To = ((!(targetOpacity > 0.0)) ? 10 : 0),
			Duration = TimeSpan.FromMilliseconds(250.0),
			EasingFunction = easingFunction
		};
		doubleAnimation.Completed += delegate
		{
			if (targetOpacity == 0.0)
			{
				SuggestionTextBlock.Visibility = Visibility.Collapsed;
			}
		};
		if (targetOpacity > 0.0)
		{
			SuggestionTextBlock.Visibility = Visibility.Visible;
		}
		SuggestionTextBlock.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
		SuggestionTranslateTransform.BeginAnimation(TranslateTransform.XProperty, animation);
	}
}
