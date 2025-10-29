using System;
using System.Collections.Generic;
using System.Windows.Input;
using Voidstrap.Enums;
using Voidstrap.Integrations;
using Voidstrap.Models.Entities;

namespace Voidstrap.UI.ViewModels.ContextMenu;

internal class ChatLogsViewModel : NotifyPropertyChangedViewModel
{
	private readonly ActivityWatcher _activityWatcher;

	public Dictionary<int, ActivityData.UserMessage>? MessageLogs { get; private set; }

	public IEnumerable<KeyValuePair<int, ActivityData.UserMessage>>? MessageLogsCollection => MessageLogs;

	public GenericTriState LoadState { get; private set; } = GenericTriState.Unknown;

	public string Error { get; private set; } = string.Empty;

	public ICommand CloseWindowCommand { get; }

	public event EventHandler? RequestCloseEvent;

	public ChatLogsViewModel(ActivityWatcher activityWatcher)
	{
		_activityWatcher = activityWatcher ?? throw new ArgumentNullException("activityWatcher");
		CloseWindowCommand = new RelayCommand(RequestClose);
		_activityWatcher.OnNewMessageRequest += delegate
		{
			LoadData();
		};
		LoadData();
	}

	private void LoadData()
	{
		try
		{
			LoadState = GenericTriState.Unknown;
			OnPropertyChanged("LoadState");
			MessageLogs = new Dictionary<int, ActivityData.UserMessage>(_activityWatcher.MessageLogs);
			OnPropertyChanged("MessageLogs");
			OnPropertyChanged("MessageLogsCollection");
			LoadState = GenericTriState.Successful;
		}
		catch (Exception ex)
		{
			Error = ex.Message;
			LoadState = GenericTriState.Failed;
			OnPropertyChanged("Error");
		}
		finally
		{
			OnPropertyChanged("LoadState");
		}
	}

	private void RequestClose()
	{
		this.RequestCloseEvent?.Invoke(this, EventArgs.Empty);
	}
}
