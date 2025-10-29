using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Voidstrap.Enums;
using Voidstrap.Models.SettingTasks.Base;
using Voidstrap.Resources;
using Voidstrap.UI.Elements.About;

namespace Voidstrap.UI.ViewModels.Settings;

public class MainWindowViewModel : NotifyPropertyChangedViewModel
{
	public EventHandler? RequestSaveNoticeEvent;

	public EventHandler? RequestSaveLaunchNoticeEvent;

	public EventHandler? RequestCloseWindowEvent;

	public ICommand OpenAboutCommand => new RelayCommand(OpenAbout);

	public ICommand SaveSettingsCommand => new RelayCommand(SaveSettings);

	public ICommand SaveAndLaunchSettingsCommand => new RelayCommand(SaveAndLaunchSettings);

	public ICommand CloseWindowCommand => new RelayCommand(CloseWindow);

	public bool TestModeEnabled
	{
		get
		{
			return App.LaunchSettings.TestModeFlag.Active;
		}
		set
		{
			if (value && !App.State.Prop.TestModeWarningShown)
			{
				if (Frontend.ShowMessageBox(Strings.Menu_TestMode_Prompt, MessageBoxImage.Asterisk, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
				{
					return;
				}
				App.State.Prop.TestModeWarningShown = true;
			}
			App.LaunchSettings.TestModeFlag.Active = value;
		}
	}

	public new event PropertyChangedEventHandler? PropertyChanged;

	private void OpenAbout()
	{
		new MainWindow().ShowDialog();
	}

	private void CloseWindow()
	{
		RequestCloseWindowEvent?.Invoke(this, EventArgs.Empty);
	}

	private void SaveSettings()
	{
		App.Settings.Save();
		App.State.Save();
		App.FastFlags.Save();
		foreach (KeyValuePair<string, BaseTask> pendingSettingTask in App.PendingSettingTasks)
		{
			BaseTask value = pendingSettingTask.Value;
			if (value.Changed)
			{
				App.Logger.WriteLine("MainWindowViewModel::SaveSettings", $"Executing pending task '{value}'");
				value.Execute();
			}
		}
		App.PendingSettingTasks.Clear();
		RequestSaveNoticeEvent?.Invoke(this, EventArgs.Empty);
	}

	public void SaveAndLaunchSettings()
	{
		SaveSettings();
		RequestSaveLaunchNoticeEvent?.Invoke(this, EventArgs.Empty);
		LaunchHandler.LaunchRoblox(LaunchMode.Player);
	}

	protected new bool SetProperty<T>(ref T field, T newValue, [CallerMemberName] string? propertyName = null)
	{
		if (EqualityComparer<T>.Default.Equals(field, newValue))
		{
			return false;
		}
		field = newValue;
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName ?? throw new ArgumentNullException("propertyName")));
		return true;
	}
}
