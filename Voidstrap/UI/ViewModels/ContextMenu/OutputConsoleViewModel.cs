using System;
using System.Collections.Generic;
using System.Windows.Input;
using Voidstrap.Enums;
using Voidstrap.Integrations;
using Voidstrap.Models.Entities;

namespace Voidstrap.UI.ViewModels.ContextMenu;

internal class OutputConsoleViewModel : NotifyPropertyChangedViewModel
{
	private readonly ActivityWatcher _activityWatcher;

	public EventHandler? RequestCloseEvent;

	public Dictionary<int, ActivityData.UserLog>? PlayerLogs { get; private set; }

	public IEnumerable<KeyValuePair<int, ActivityData.UserLog>>? PlayerLogsCollection => PlayerLogs;

	public GenericTriState LoadState { get; private set; } = GenericTriState.Unknown;

	public string Error { get; private set; } = string.Empty;

	public ICommand CloseWindowCommand => new RelayCommand(RequestClose);

	public OutputConsoleViewModel(ActivityWatcher activityWatcher)
	{
		_activityWatcher = activityWatcher;
		_activityWatcher.OnNewPlayerRequest += delegate
		{
			LoadData();
		};
		LoadData();
	}

	private void LoadData()
	{
		LoadState = GenericTriState.Unknown;
		OnPropertyChanged("LoadState");
		PlayerLogs = new Dictionary<int, ActivityData.UserLog>(_activityWatcher.PlayerLogs);
		OnPropertyChanged("PlayerLogsCollection");
		LoadState = GenericTriState.Successful;
		OnPropertyChanged("LoadState");
	}

	private void RequestClose()
	{
		RequestCloseEvent?.Invoke(this, EventArgs.Empty);
	}
}
