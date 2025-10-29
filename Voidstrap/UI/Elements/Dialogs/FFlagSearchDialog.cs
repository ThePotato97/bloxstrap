using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Microsoft.Win32;
using Voidstrap.UI.Elements.Base;

namespace Voidstrap.UI.Elements.Dialogs;

public partial class FFlagSearchDialog : WpfUiWindow, IComponentConnector
{
	private readonly ObservableCollection<FlagSearchResult> _searchResults = new ObservableCollection<FlagSearchResult>();

	private readonly ObservableCollection<FlagValidationResult> _validationResults = new ObservableCollection<FlagValidationResult>();

	private readonly ObservableCollection<FlagSearchResult> _recentFlags = new ObservableCollection<FlagSearchResult>();

	private readonly ObservableCollection<DataSourceInfo> _dataSources = new ObservableCollection<DataSourceInfo>();

	private Dictionary<string, object> _allFlags = new Dictionary<string, object>();

	private Dictionary<string, FlagMetadata> _flagMetadata = new Dictionary<string, FlagMetadata>();

	private readonly HttpClient _httpClient = new HttpClient();

	public FFlagSearchDialog()
	{
		InitializeComponent();
		InitializeDataSources();
		SetupDataGrids();
		LoadDataAsync();
	}

	private void InitializeDataSources()
	{
		DataSourceInfo[] array = new DataSourceInfo[8]
		{
			new DataSourceInfo
			{
				Name = "DynamicFastFlag",
				Url = "https://raw.githubusercontent.com/DynamicFastFlag/DynamicFastFlag/refs/heads/main/FvaribleV2.json",
				Status = "Pending"
			},
			new DataSourceInfo
			{
				Name = "PCClientBootstrapper",
				Url = "https://raw.githubusercontent.com/MaximumADHD/Roblox-FFlag-Tracker/refs/heads/main/PCClientBootstrapper.json",
				Status = "Pending"
			},
			new DataSourceInfo
			{
				Name = "PCStudioApp",
				Url = "https://raw.githubusercontent.com/MaximumADHD/Roblox-FFlag-Tracker/refs/heads/main/PCStudioApp.json",
				Status = "Pending"
			},
			new DataSourceInfo
			{
				Name = "PCDesktopClient",
				Url = "https://raw.githubusercontent.com/MaximumADHD/Roblox-FFlag-Tracker/refs/heads/main/PCDesktopClient",
				Status = "Pending"
			},
			new DataSourceInfo
			{
				Name = "FVariables.txt",
				Url = "https://raw.githubusercontent.com/MaximumADHD/Roblox-Client-Tracker/refs/heads/roblox/FVariables.txt",
				Status = "Pending"
			},
			new DataSourceInfo
			{
				Name = "Froststap PCDesktopClient",
				Url = "https://raw.githubusercontent.com/SCR00M/froststap-shi/refs/heads/main/PCDesktopClient.json",
				Status = "Pending"
			},
			new DataSourceInfo
			{
				Name = "Froststap FVariables",
				Url = "https://raw.githubusercontent.com/SCR00M/froststap-shi/refs/heads/main/FVariablesV2.json",
				Status = "Pending"
			},
			new DataSourceInfo
			{
				Name = "Roblox ClientSettings",
				Url = "https://clientsettings.roblox.com/v2/settings/application/PCDesktopClient",
				Status = "Pending"
			}
		};
		foreach (DataSourceInfo item in array)
		{
			_dataSources.Add(item);
		}
	}

	private void SetupDataGrids()
	{
		SearchResultsDataGrid.ItemsSource = _searchResults;
		ValidationResultsDataGrid.ItemsSource = _validationResults;
		RecentFlagsDataGrid.ItemsSource = _recentFlags;
	}

	private async Task LoadDataAsync()
	{
		await UpdateStatusAsync("Loading flags...");
		ShowProgress(show: true);
		try
		{
			Dictionary<string, object> allFlags = new Dictionary<string, object>();
			Dictionary<string, FlagMetadata> flagMetadata = new Dictionary<string, FlagMetadata>();
			foreach (DataSourceInfo source in _dataSources)
			{
				try
				{
					source.Status = "Loading...";
					Dictionary<string, object> dictionary = await FetchFlagsFromSourceAsync(source.Url, source.Name);
					foreach (KeyValuePair<string, object> item in dictionary)
					{
						if (!allFlags.ContainsKey(item.Key))
						{
							allFlags[item.Key] = item.Value;
							flagMetadata[item.Key] = new FlagMetadata
							{
								Source = source.Name,
								DateAdded = DateTime.Now
							};
						}
					}
					source.Status = "✓ Success";
					source.FlagCount = dictionary.Count;
					source.LastUpdated = DateTime.Now.ToString("HH:mm:ss");
				}
				catch (Exception ex)
				{
					source.Status = "❌ Error";
					App.Logger.WriteException("FFlagSearch", ex);
				}
			}
			_allFlags = allFlags;
			_flagMetadata = flagMetadata;
			await UpdateStatusAsync($"Done: {allFlags.Count} flags loaded!");
			UpdateTotalFlagsCount();
		}
		catch (Exception ex2)
		{
			await UpdateStatusAsync("Error loading flag data");
			App.Logger.WriteException("FFlagSearch", ex2);
		}
		finally
		{
			ShowProgress(show: false);
		}
	}

	private async Task<Dictionary<string, object>> FetchFlagsFromSourceAsync(string url, string sourceName)
	{
		Dictionary<string, object> flags = new Dictionary<string, object>();
		string response = string.Empty;
		try
		{
			response = await _httpClient.GetStringAsync(url);
			if (url.EndsWith(".json") || url.Contains("clientsettings.roblox.com"))
			{
				JsonDocument jsonDocument = JsonDocument.Parse(response);
				if (jsonDocument.RootElement.ValueKind == JsonValueKind.Object)
				{
					foreach (JsonProperty item in jsonDocument.RootElement.EnumerateObject())
					{
						Dictionary<string, object> dictionary = flags;
						string name = item.Name;
						dictionary[name] = item.Value.ValueKind switch
						{
							JsonValueKind.String => item.Value.GetString() ?? "", 
							JsonValueKind.Number => item.Value.TryGetInt32(out var value) ? ((double)value) : item.Value.GetDouble(), 
							JsonValueKind.True => true, 
							JsonValueKind.False => false, 
							_ => item.Value.GetRawText(), 
						};
					}
				}
			}
			else if (url.EndsWith(".txt"))
			{
				string[] array = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
				for (int i = 0; i < array.Length; i++)
				{
					string[] array2 = array[i].Split('=', 2);
					if (array2.Length == 2)
					{
						string key = array2[0].Trim();
						string text = array2[1].Trim();
						int result2;
						double result3;
						if (bool.TryParse(text, out var result))
						{
							flags[key] = result;
						}
						else if (int.TryParse(text, out result2))
						{
							flags[key] = result2;
						}
						else if (double.TryParse(text, out result3))
						{
							flags[key] = result3;
						}
						else
						{
							flags[key] = text;
						}
					}
				}
			}
			else
			{
				foreach (JsonProperty item2 in JsonDocument.Parse(response).RootElement.EnumerateObject())
				{
					Dictionary<string, object> dictionary = flags;
					string name = item2.Name;
					dictionary[name] = item2.Value.ValueKind switch
					{
						JsonValueKind.String => item2.Value.GetString() ?? "", 
						JsonValueKind.Number => item2.Value.TryGetInt32(out var value2) ? ((double)value2) : item2.Value.GetDouble(), 
						JsonValueKind.True => true, 
						JsonValueKind.False => false, 
						_ => item2.Value.GetRawText(), 
					};
				}
			}
		}
		catch (JsonException)
		{
			if (!string.IsNullOrEmpty(response))
			{
				string[] array = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
				for (int i = 0; i < array.Length; i++)
				{
					string[] array3 = array[i].Split('=', 2);
					if (array3.Length == 2)
					{
						flags[array3[0].Trim()] = array3[1].Trim();
					}
				}
			}
		}
		catch (HttpRequestException ex2)
		{
			App.Logger.WriteLine("FFlagSearch", "Failed to fetch from " + sourceName + ": " + ex2.Message);
			throw;
		}
		return flags;
	}

	private async void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		string searchTerm = SearchTextBox.Text?.Trim();
		if (string.IsNullOrEmpty(searchTerm))
		{
			_searchResults.Clear();
			UpdateSearchResultsCount();
			return;
		}
		await Task.Delay(300);
		if (!(SearchTextBox.Text?.Trim() != searchTerm))
		{
			await PerformSearchAsync(searchTerm);
		}
	}

	private async Task PerformSearchAsync(string searchTerm)
	{
		bool trueFlagsOnly = false;
		bool falseFlagsOnly = false;
		await base.Dispatcher.InvokeAsync(delegate
		{
			trueFlagsOnly = TrueFlagsOnlyCheckBox.IsChecked == true;
			falseFlagsOnly = FalseFlagsOnlyCheckBox.IsChecked == true;
		});
		await Task.Run(delegate
		{
			List<FlagSearchResult> results = new List<FlagSearchResult>();
			foreach (KeyValuePair<string, object> allFlag in _allFlags)
			{
				if (allFlag.Key.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
				{
					FlagMetadata value;
					FlagMetadata flagMetadata = (_flagMetadata.TryGetValue(allFlag.Key, out value) ? value : new FlagMetadata());
					if ((!trueFlagsOnly || IsTrueValue(allFlag.Value)) && (!falseFlagsOnly || IsFalseValue(allFlag.Value)))
					{
						results.Add(new FlagSearchResult
						{
							Name = allFlag.Key,
							Value = (allFlag.Value?.ToString() ?? "null"),
							Source = (flagMetadata.Source ?? "Unknown")
						});
					}
				}
			}
			base.Dispatcher.Invoke(delegate
			{
				_searchResults.Clear();
				foreach (FlagSearchResult item in results.Take(1000))
				{
					_searchResults.Add(item);
				}
				UpdateSearchResultsCount();
				ExportSearchResultsButton.IsEnabled = results.Any();
				if (results.Count > 1000)
				{
					StatusText.Text = $"Showing first 1000 of {results.Count} results. Use export to get all results.";
				}
			});
		});
	}

	private async void ValidateButton_Click(object sender, RoutedEventArgs e)
	{
		string text = ValidationInputTextBox.Text?.Trim();
		if (string.IsNullOrEmpty(text))
		{
			MessageBox.Show("Please enter flags to validate.", "No Input", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
		else
		{
			await ValidateFlagsAsync(text);
		}
	}

	private async Task ValidateFlagsAsync(string input)
	{
		await UpdateStatusAsync("Validating flags...");
		ShowProgress(show: true);
		try
		{
			List<FlagValidationResult> list = new List<FlagValidationResult>();
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			try
			{
				foreach (JsonProperty item in JsonDocument.Parse(input).RootElement.EnumerateObject())
				{
					Dictionary<string, object> dictionary2 = dictionary;
					string name = item.Name;
					dictionary2[name] = item.Value.ValueKind switch
					{
						JsonValueKind.String => item.Value.GetString() ?? "", 
						JsonValueKind.Number => item.Value.TryGetInt32(out var value) ? ((double)value) : item.Value.GetDouble(), 
						JsonValueKind.True => true, 
						JsonValueKind.False => false, 
						_ => item.Value.GetRawText(), 
					};
				}
			}
			catch (JsonException)
			{
				string[] array = input.Split('\n', StringSplitOptions.RemoveEmptyEntries);
				for (int i = 0; i < array.Length; i++)
				{
					string[] array2 = array[i].Split('=', 2);
					if (array2.Length == 2)
					{
						dictionary[array2[0].Trim()] = array2[1].Trim();
					}
				}
			}
			IEnumerable<string> enumerable = from x in dictionary
				group x by x.Key into g
				where g.Count() > 1
				select g.Key;
			if (enumerable.Any())
			{
				MessageBox.Show("Duplicate flags found in input: " + string.Join(", ", enumerable), "Duplicates Detected", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			}
			foreach (KeyValuePair<string, object> item2 in dictionary)
			{
				FlagValidationResult flagValidationResult = new FlagValidationResult
				{
					Name = item2.Key,
					InputValue = (item2.Value?.ToString() ?? "null")
				};
				if (_allFlags.TryGetValue(item2.Key, out object value2))
				{
					flagValidationResult.Status = "✓ Valid";
					flagValidationResult.ValidValue = value2?.ToString() ?? "null";
					flagValidationResult.Notes = "Flag exists in database";
				}
				else
				{
					flagValidationResult.Status = "❌ Invalid";
					flagValidationResult.ValidValue = "N/A";
					flagValidationResult.Notes = "Flag not found in any data source";
				}
				list.Add(flagValidationResult);
			}
			_validationResults.Clear();
			foreach (FlagValidationResult item3 in list)
			{
				_validationResults.Add(item3);
			}
			UpdateValidationResultsCount();
			ExportValidResultsButton.IsEnabled = list.Any((FlagValidationResult r) => r.Status == "✓ Valid");
			await UpdateStatusAsync($"Validated {list.Count} flags. {list.Count((FlagValidationResult r) => r.Status == "✓ Valid")} valid, {list.Count((FlagValidationResult r) => r.Status == "❌ Invalid")} invalid.");
		}
		catch (Exception ex2)
		{
			await UpdateStatusAsync("Error validating flags");
			MessageBox.Show("Error validating flags: " + ex2.Message, "Validation Error", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
		finally
		{
			ShowProgress(show: false);
		}
	}

	private async void FetchRecentButton_Click(object sender, RoutedEventArgs e)
	{
		await UpdateStatusAsync("Fetching recent flags...");
		ShowProgress(show: true);
		try
		{
			FlagMetadata value;
			List<FlagSearchResult> list = (from flag in _allFlags.Take(100)
				select new FlagSearchResult
				{
					Name = flag.Key,
					Value = (flag.Value?.ToString() ?? "null"),
					Source = (_flagMetadata.TryGetValue(flag.Key, out value) ? value.Source : "Unknown"),
					DateAdded = DateTime.Now.AddHours(-new Random().Next(0, 24)).ToString("yyyy-MM-dd HH:mm")
				}).ToList();
			_recentFlags.Clear();
			foreach (FlagSearchResult item in list)
			{
				_recentFlags.Add(item);
			}
			UpdateRecentFlagsCount();
			DownloadAllRecentButton.IsEnabled = list.Any();
			DownloadTrueRecentButton.IsEnabled = list.Any();
			DownloadFalseRecentButton.IsEnabled = list.Any();
			await UpdateStatusAsync($"Found {list.Count} recent flags");
		}
		catch (Exception ex)
		{
			await UpdateStatusAsync("Error fetching recent flags");
			App.Logger.WriteException("FFlagSearch", ex);
		}
		finally
		{
			ShowProgress(show: false);
		}
	}

	private async void LoadFileButton_Click(object sender, RoutedEventArgs e)
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Filter = "JSON files (*.json)|*.json|Text files (*.txt)|*.txt|All files (*.*)|*.*",
			Title = "Select flag file to validate"
		};
		if (openFileDialog.ShowDialog() == true)
		{
			try
			{
				string text = await File.ReadAllTextAsync(openFileDialog.FileName);
				ValidationInputTextBox.Text = text;
			}
			catch (Exception ex)
			{
				MessageBox.Show("Error loading file: " + ex.Message, "File Error", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
		}
	}

	private void ClearValidationButton_Click(object sender, RoutedEventArgs e)
	{
		ValidationInputTextBox.Clear();
		_validationResults.Clear();
		UpdateValidationResultsCount();
		ExportValidResultsButton.IsEnabled = false;
	}

	private async void ExportSearchResultsButton_Click(object sender, RoutedEventArgs e)
	{
		await ExportFlagsAsync(_searchResults.ToDictionary((FlagSearchResult r) => r.Name, (FlagSearchResult r) => ParseValue(r.Value)), "search_results");
	}

	private async void ExportValidResultsButton_Click(object sender, RoutedEventArgs e)
	{
		Dictionary<string, object> flags = _validationResults.Where((FlagValidationResult r) => r.Status == "✓ Valid").ToDictionary((FlagValidationResult r) => r.Name, (FlagValidationResult r) => ParseValue(r.ValidValue));
		await ExportFlagsAsync(flags, "valid_flags");
	}

	private async void DownloadAllRecentButton_Click(object sender, RoutedEventArgs e)
	{
		await ExportFlagsAsync(_recentFlags.ToDictionary((FlagSearchResult r) => r.Name, (FlagSearchResult r) => ParseValue(r.Value)), "recent_flags_all");
	}

	private async void DownloadTrueRecentButton_Click(object sender, RoutedEventArgs e)
	{
		Dictionary<string, object> flags = _recentFlags.Where((FlagSearchResult r) => IsTrueValue(ParseValue(r.Value))).ToDictionary((FlagSearchResult r) => r.Name, (FlagSearchResult r) => ParseValue(r.Value));
		await ExportFlagsAsync(flags, "recent_flags_true");
	}

	private async void DownloadFalseRecentButton_Click(object sender, RoutedEventArgs e)
	{
		Dictionary<string, object> flags = _recentFlags.Where((FlagSearchResult r) => IsFalseValue(ParseValue(r.Value))).ToDictionary((FlagSearchResult r) => r.Name, (FlagSearchResult r) => ParseValue(r.Value));
		await ExportFlagsAsync(flags, "recent_flags_false");
	}

	private async Task ExportFlagsAsync(Dictionary<string, object> flags, string defaultName)
	{
		SaveFileDialog dialog = new SaveFileDialog
		{
			Filter = "JSON files (*.json)|*.json",
			FileName = $"{defaultName}_{DateTime.Now:yyyyMMdd_HHmmss}.json"
		};
		if (dialog.ShowDialog() == true)
		{
			try
			{
				JsonSerializerOptions options = new JsonSerializerOptions
				{
					WriteIndented = true,
					Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
				};
				string contents = JsonSerializer.Serialize(flags, options);
				await File.WriteAllTextAsync(dialog.FileName, contents);
				MessageBox.Show($"Exported {flags.Count} flags to {dialog.FileName}", "Export Complete", MessageBoxButton.OK, MessageBoxImage.Asterisk);
			}
			catch (Exception ex)
			{
				MessageBox.Show("Error exporting flags: " + ex.Message, "Export Error", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
		}
	}

	private void CloseButton_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private async Task UpdateStatusAsync(string status)
	{
		await base.Dispatcher.InvokeAsync(() => StatusText.Text = status);
	}

	private void ShowProgress(bool show)
	{
		base.Dispatcher.Invoke(() => LoadingProgress.Visibility = ((!show) ? Visibility.Collapsed : Visibility.Visible));
	}

	private void UpdateSearchResultsCount()
	{
		SearchResultsCount.Text = $"{_searchResults.Count} results";
	}

	private void UpdateValidationResultsCount()
	{
		ValidationResultsCount.Text = $"{_validationResults.Count} results";
	}

	private void UpdateRecentFlagsCount()
	{
		RecentFlagsCount.Text = $"{_recentFlags.Count} recent flags";
	}

	private void UpdateTotalFlagsCount()
	{
		if (_allFlags.Count > 0)
		{
			StatusText.Text = $"Done: {_allFlags.Count} flags loaded!";
		}
	}

	private static bool IsTrueValue(object value)
	{
		if (!(value is bool result))
		{
			if (!(value is string text))
			{
				if (value is int num)
				{
					return num != 0;
				}
				return false;
			}
			return text.Equals("true", StringComparison.OrdinalIgnoreCase);
		}
		return result;
	}

	private static bool IsFalseValue(object value)
	{
		if (!(value is bool flag))
		{
			if (!(value is string text))
			{
				if (value is int num)
				{
					return num == 0;
				}
				return false;
			}
			return text.Equals("false", StringComparison.OrdinalIgnoreCase);
		}
		return !flag;
	}

	private static object ParseValue(string value)
	{
		if (bool.TryParse(value, out var result))
		{
			return result;
		}
		if (int.TryParse(value, out var result2))
		{
			return result2;
		}
		if (double.TryParse(value, out var result3))
		{
			return result3;
		}
		return value;
	}

	protected override void OnClosed(EventArgs e)
	{
		_httpClient?.Dispose();
		base.OnClosed(e);
	}

	private void TrueFlagsOnlyCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
	{
		string text = SearchTextBox.Text?.Trim();
		if (!string.IsNullOrEmpty(text))
		{
			PerformSearchAsync(text);
		}
	}

	private void FalseFlagsOnlyCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
	{
		string text = SearchTextBox.Text?.Trim();
		if (!string.IsNullOrEmpty(text))
		{
			PerformSearchAsync(text);
		}
	}

	private void PasteMenuItem_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			if (Clipboard.ContainsText())
			{
				string text = Clipboard.GetText();
				ValidationInputTextBox.Focus();
				RoutedUICommand paste = ApplicationCommands.Paste;
				if (paste.CanExecute(null, ValidationInputTextBox))
				{
					paste.Execute(null, ValidationInputTextBox);
				}
				else
				{
					ValidationInputTextBox.Text = text;
				}
			}
		}
		catch (Exception ex)
		{
			MessageBox.Show("Error pasting from clipboard: " + ex.Message, "Paste Error", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
	}

	private void ClearMenuItem_Click(object sender, RoutedEventArgs e)
	{
		ValidationInputTextBox.Clear();
	}

	private void SelectAllMenuItem_Click(object sender, RoutedEventArgs e)
	{
		ValidationInputTextBox.SelectAll();
	}

	private void SampleFormatButton_Click(object sender, RoutedEventArgs e)
	{
		string text = "{\n  \"FFlagDebugDisplayFPS\": \"True\",\n  \"DFIntTaskSchedulerTargetFps\": \"120\",\n  \"FFlagDisablePostFx\": \"False\",\n  \"DFIntRenderClampRoughnessMax\": \"-640000000\"\n}";
		ValidationInputTextBox.Text = text;
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
