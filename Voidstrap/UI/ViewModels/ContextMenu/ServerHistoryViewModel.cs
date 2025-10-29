using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Voidstrap.Enums;
using Voidstrap.Integrations;
using Voidstrap.Models.Entities;

namespace Voidstrap.UI.ViewModels.ContextMenu;

internal class ServerHistoryViewModel : NotifyPropertyChangedViewModel, IDisposable
{
	private readonly ActivityWatcher _activityWatcher;

	private readonly EventHandler _onGameLeaveHandler;

	private readonly string _historyFilePath = Path.Combine(Paths.Base, "ServerHistory.json");

	private const int MaxHistoryEntries = 30;

	public List<ActivityData> GameHistory { get; private set; } = new List<ActivityData>();

	public GenericTriState LoadState { get; private set; } = GenericTriState.Unknown;

	public string Error { get; private set; } = string.Empty;

	public ICommand CloseWindowCommand { get; }

	public ICommand CopyDeeplinkCommand { get; }

	public ICommand LaunchDeeplinkCommand { get; }

	public event EventHandler? RequestCloseEvent;

	public ServerHistoryViewModel(ActivityWatcher activityWatcher)
	{
		_activityWatcher = activityWatcher ?? throw new ArgumentNullException("activityWatcher");
		CloseWindowCommand = new RelayCommand(RequestClose);
		CopyDeeplinkCommand = new RelayCommand<ActivityData>(CopyDeeplinkToClipboard);
		LaunchDeeplinkCommand = new RelayCommand<ActivityData>(LaunchDeeplink);
		_onGameLeaveHandler = delegate
		{
			LoadDataAsync();
		};
		_activityWatcher.OnGameLeave += _onGameLeaveHandler;
		LoadHistoryFromFile();
		LoadDataAsync();
	}

	private void LoadHistoryFromFile()
	{
		try
		{
			if (File.Exists(_historyFilePath))
			{
				List<ActivityData> list = JsonSerializer.Deserialize<List<ActivityData>>(File.ReadAllText(_historyFilePath));
				if (list != null)
				{
					MergeAndConsolidateHistory(list);
					OnPropertyChanged("GameHistory");
				}
			}
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ServerHistoryViewModel::LoadHistoryFromFile", ex);
		}
	}

	private async void LoadDataAsync()
	{
		SetLoadingState();
		List<ActivityData> history = _activityWatcher.History.ToList();
		List<ActivityData> list = history.Where((ActivityData x) => x.UniverseDetails == null).ToList();
		if (list.Any())
		{
			await TryLoadUniverseDetailsAsync(list);
		}
		MergeAndConsolidateHistory(history);
		foreach (ActivityData item in GameHistory)
		{
			item.ComputeDisplayTimes();
		}
		OnPropertyChanged("GameHistory");
		SaveHistoryToFile();
		SetSuccessState();
	}

	private void MergeAndConsolidateHistory(IEnumerable<ActivityData> incoming)
	{
		Dictionary<string, ActivityData> dictionary = GameHistory.ToDictionary((ActivityData x) => $"{x.PlaceId}_{x.JobId}", (ActivityData x) => x);
		foreach (ActivityData item2 in incoming)
		{
			string key = $"{item2.PlaceId}_{item2.JobId}";
			if (dictionary.TryGetValue(key, out var value))
			{
				if (value.TimeJoined > item2.TimeJoined)
				{
					value.TimeJoined = item2.TimeJoined;
				}
				if (value.TimeLeft < item2.TimeLeft)
				{
					value.TimeLeft = item2.TimeLeft;
				}
				if (value.RootActivity == null && item2.RootActivity != null)
				{
					value.RootActivity = item2.RootActivity;
				}
				foreach (KeyValuePair<int, ActivityData.UserLog> playerLog in item2.PlayerLogs)
				{
					value.PlayerLogs[playerLog.Key] = playerLog.Value;
				}
				foreach (KeyValuePair<int, ActivityData.UserMessage> messageLog in item2.MessageLogs)
				{
					value.MessageLogs[messageLog.Key] = messageLog.Value;
				}
				if (value.UniverseDetails == null && item2.UniverseDetails != null)
				{
					value.UniverseDetails = item2.UniverseDetails;
				}
			}
			else
			{
				dictionary[key] = item2;
			}
		}
		HashSet<string> hashSet = new HashSet<string>();
		foreach (ActivityData value2 in dictionary.Values)
		{
			if (value2.RootActivity != null)
			{
				if (value2.RootActivity.TimeLeft < value2.TimeLeft)
				{
					value2.RootActivity.TimeLeft = value2.TimeLeft;
				}
				string item = $"{value2.PlaceId}_{value2.JobId}";
				if (!hashSet.Contains(item))
				{
					value2.RootActivity.JobId = value2.JobId;
					hashSet.Add(item);
				}
				else
				{
					value2.RootActivity = null;
				}
			}
		}
		GameHistory = dictionary.Values.OrderByDescending((ActivityData x) => x.TimeJoined).Take(30).ToList();
	}

	private void SaveHistoryToFile()
	{
		try
		{
			Directory.CreateDirectory(Paths.Base);
			string contents = JsonSerializer.Serialize(GameHistory);
			File.WriteAllText(_historyFilePath, contents);
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ServerHistoryViewModel::SaveHistoryToFile", ex);
		}
	}

	private void LaunchDeeplink(ActivityData data)
	{
		if (data == null)
		{
			return;
		}
		try
		{
			string inviteDeeplink = data.GetInviteDeeplink();
			Process.Start(new ProcessStartInfo
			{
				FileName = inviteDeeplink,
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ServerHistoryViewModel::LaunchDeeplink", ex);
		}
	}

	private void CopyDeeplinkToClipboard(ActivityData data)
	{
		if (data == null)
		{
			return;
		}
		try
		{
			Clipboard.SetText(data.GetInviteDeeplink());
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ServerHistoryViewModel::CopyDeeplinkToClipboard", ex);
		}
	}

	private void SetLoadingState()
	{
		LoadState = GenericTriState.Unknown;
		OnPropertyChanged("LoadState");
	}

	private async Task TryLoadUniverseDetailsAsync(List<ActivityData> entries)
	{
		try
		{
			await UniverseDetails.FetchBulk(string.Join(',', entries.Select((ActivityData x) => x.UniverseId).Distinct()));
			foreach (ActivityData entry in entries)
			{
				entry.UniverseDetails = UniverseDetails.LoadFromCache(entry.UniverseId);
			}
		}
		catch (Exception ex)
		{
			HandleError(ex);
		}
	}

	private void HandleError(Exception ex)
	{
		App.Logger.WriteException("ServerHistoryViewModel::LoadData", ex);
		Error = "Failed to load universe details: " + ex.Message;
		OnPropertyChanged("Error");
		LoadState = GenericTriState.Failed;
		OnPropertyChanged("LoadState");
	}

	private void SetSuccessState()
	{
		LoadState = GenericTriState.Successful;
		OnPropertyChanged("LoadState");
	}

	private void RequestClose()
	{
		this.RequestCloseEvent?.Invoke(this, EventArgs.Empty);
	}

	public void Dispose()
	{
		_activityWatcher.OnGameLeave -= _onGameLeaveHandler;
	}
}
