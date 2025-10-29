using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Voidstrap.Enums;
using Voidstrap.Models.Persistable;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels.Settings;
using Wpf.Ui.Common;
using Wpf.Ui.Controls.Interfaces;
using Wpf.Ui.Mvvm.Contracts;

namespace Voidstrap.UI.Elements.Settings;

public partial class MainWindow : WpfUiWindow, INavigationWindow, IComponentConnector
{
	private bool _isSaveAndLaunchClicked;

	private Voidstrap.Models.Persistable.WindowState _state => App.State.Prop.SettingsWindow;

	public MainWindow(bool showAlreadyRunningWarning)
	{
		InitializeComponent();
		InitializeViewModel();
		InitializeWindowState();
		InitializeNavigation();
		UpdateButtonContent();
		App.Logger.WriteLine("MainWindow", "Initializing settings window");
		if (showAlreadyRunningWarning)
		{
			ShowAlreadyRunningSnackbarAsync();
		}
	}

	private void InitializeViewModel()
	{
		MainWindowViewModel mainWindowViewModel = (MainWindowViewModel)(base.DataContext = new MainWindowViewModel());
		mainWindowViewModel.RequestSaveNoticeEvent = (EventHandler)Delegate.Combine(mainWindowViewModel.RequestSaveNoticeEvent, new EventHandler(OnRequestSaveNotice));
		mainWindowViewModel.RequestSaveLaunchNoticeEvent = (EventHandler)Delegate.Combine(mainWindowViewModel.RequestSaveLaunchNoticeEvent, new EventHandler(OnRequestSaveLaunchNotice));
		mainWindowViewModel.RequestCloseWindowEvent = (EventHandler)Delegate.Combine(mainWindowViewModel.RequestCloseWindowEvent, new EventHandler(OnRequestCloseWindow));
	}

	private void UpdateButtonContent()
	{
		if (InstallLaunchButton != null)
		{
			string versions = Paths.Versions;
			InstallLaunchButton.Content = ((Directory.Exists(versions) && Directory.EnumerateFileSystemEntries(versions).Any()) ? "Save and Launch" : "Install");
		}
	}

	private void InitializeWindowState()
	{
		if (_state.Left > SystemParameters.VirtualScreenWidth || _state.Top > SystemParameters.VirtualScreenHeight)
		{
			_state.Left = 0.0;
			_state.Top = 0.0;
		}
		if (_state.Width > 0.0)
		{
			base.Width = _state.Width;
		}
		if (_state.Height > 0.0)
		{
			base.Height = _state.Height;
		}
		if (_state.Left > 0.0 && _state.Top > 0.0)
		{
			base.WindowStartupLocation = WindowStartupLocation.Manual;
			base.Left = _state.Left;
			base.Top = _state.Top;
		}
	}

	private void InitializeNavigation()
	{
		if (RootNavigation != null)
		{
			RootNavigation.SelectedPageIndex = App.State.Prop.LastPage;
			RootNavigation.Navigated += SaveNavigation;
		}
	}

	private void OnRequestSaveNotice(object? sender, EventArgs e)
	{
		if (!_isSaveAndLaunchClicked)
		{
			SettingsSavedSnackbar.Show();
		}
	}

	private void OnRequestSaveLaunchNotice(object? sender, EventArgs e)
	{
		if (!_isSaveAndLaunchClicked)
		{
			SettingsSavedLaunchSnackbar.Show();
		}
	}

	private async Task ShowAlreadyRunningSnackbarAsync()
	{
		await Task.Delay(225);
		if (!base.Dispatcher.HasShutdownStarted)
		{
			base.Dispatcher.InvokeAsync(() => AlreadyRunningSnackbar?.Show());
		}
	}

	private async void OnRequestCloseWindow(object? sender, EventArgs e)
	{
		await Task.Yield();
		Close();
	}

	private void OnSaveAndLaunchButtonClick(object sender, EventArgs e)
	{
		_isSaveAndLaunchClicked = true;
	}

	private void WpfUiWindow_Closing(object sender, CancelEventArgs e)
	{
		SaveWindowState();
	}

	private void WpfUiWindow_Closed(object sender, EventArgs e)
	{
		if (App.LaunchSettings.TestModeFlag.Active)
		{
			LaunchHandler.LaunchRoblox(LaunchMode.Player);
		}
		else
		{
			App.SoftTerminate();
		}
	}

	private void SaveWindowState()
	{
		_state.Width = base.Width;
		_state.Height = base.Height;
		_state.Top = base.Top;
		_state.Left = base.Left;
		App.State.Save();
	}

	private void SaveNavigation(INavigation sender, RoutedNavigationEventArgs e)
	{
		App.State.Prop.LastPage = RootNavigation.SelectedPageIndex;
	}

	public Frame GetFrame()
	{
		return RootFrame;
	}

	public INavigation GetNavigation()
	{
		return RootNavigation;
	}

	public bool Navigate(Type pageType)
	{
		return RootNavigation.Navigate(pageType);
	}

	public void SetPageService(IPageService pageService)
	{
		RootNavigation.PageService = pageService;
	}

	public void ShowWindow()
	{
		Show();
	}

	public void CloseWindow()
	{
		Close();
	}

	private void NavigationItem_Click(object sender, RoutedEventArgs e)
	{
	}

	private void NavigationItem_Click_1(object sender, RoutedEventArgs e)
	{
	}

	private void Button_Click(object sender, RoutedEventArgs e)
	{
	}

	private void Button_Click_1(object sender, RoutedEventArgs e)
	{
	}

	private void Button_Click_2(object sender, RoutedEventArgs e)
	{
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
