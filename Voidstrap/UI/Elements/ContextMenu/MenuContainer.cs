using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using Voidstrap.Enums;
using Voidstrap.Integrations;
using Voidstrap.Resources;
using Voidstrap.UI.Elements.Base;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Voidstrap.UI.Elements.ContextMenu;

public partial class MenuContainer : WpfUiWindow, IComponentConnector
{
	private readonly Watcher _watcher;

	private ServerInformation? _serverInformationWindow;

	private ServerHistory? _gameHistoryWindow;

	private MusicPlayer? _musicplayerWindow;

	private GamePassConsole? _GamepassWindow;

	private BetterBloxDataCenterConsole? _betterbloxWindow;

	private OutputConsole? _OutputConsole;

	private ChatLogs? _ChatLogs;

	private TimeSpan playTime = TimeSpan.Zero;

	private DispatcherTimer playTimer;

	private ActivityWatcher? _activityWatcher => _watcher.ActivityWatcher;

	public MenuContainer(Watcher watcher)
	{
		InitializeComponent();
		StartPlayTimeTimer();
		_watcher = watcher;
		if (_activityWatcher != null)
		{
			_activityWatcher.OnLogOpen += ActivityWatcher_OnLogOpen;
			_activityWatcher.OnGameJoin += ActivityWatcher_OnGameJoin;
			_activityWatcher.OnGameLeave += ActivityWatcher_OnGameLeave;
			if (!App.Settings.Prop.UseDisableAppPatch)
			{
				GameHistoryMenuItem.Visibility = Visibility.Visible;
			}
			if (!App.Settings.Prop.UseDisableAppPatch)
			{
				MusicMenuItem.Visibility = Visibility.Visible;
			}
		}
		if (_watcher.RichPresence != null)
		{
			RichPresenceMenuItem.Visibility = Visibility.Visible;
		}
		VersionTextBlock.Text = "Voidstrap v" + App.Version;
	}

	public void ShowServerInformationWindow()
	{
		if (_serverInformationWindow == null)
		{
			_serverInformationWindow = new ServerInformation(_watcher);
			_serverInformationWindow.Closed += delegate
			{
				_serverInformationWindow = null;
			};
		}
		if (!_serverInformationWindow.IsVisible)
		{
			_serverInformationWindow.ShowDialog();
		}
		else
		{
			_serverInformationWindow.Activate();
		}
	}

	public void ActivityWatcher_OnLogOpen(object? sender, EventArgs e)
	{
		base.Dispatcher.Invoke(() => LogTracerMenuItem.Visibility = Visibility.Visible);
	}

	public void ActivityWatcher_OnGameJoin(object? sender, EventArgs e)
	{
		if (_activityWatcher == null)
		{
			return;
		}
		base.Dispatcher.Invoke(delegate
		{
			if (_activityWatcher.Data.ServerType == ServerType.Public)
			{
				InviteDeeplinkMenuItem.Visibility = Visibility.Visible;
			}
			ServerDetailsMenuItem.Visibility = Visibility.Visible;
			GamePassDetailsMenuItem.Visibility = Visibility.Visible;
			if (App.FastFlags.GetPreset("Players.LogLevel") == "trace")
			{
				OutputConsoleMenuItem.Visibility = Visibility.Visible;
				ChatLogsMenuItem.Visibility = Visibility.Visible;
			}
		});
	}

	public void ActivityWatcher_OnGameLeave(object? sender, EventArgs e)
	{
		base.Dispatcher.Invoke(delegate
		{
			InviteDeeplinkMenuItem.Visibility = Visibility.Collapsed;
			ServerDetailsMenuItem.Visibility = Visibility.Collapsed;
			GamePassDetailsMenuItem.Visibility = Visibility.Collapsed;
			if (App.FastFlags.GetPreset("Players.LogLevel") == "trace")
			{
				OutputConsoleMenuItem.Visibility = Visibility.Collapsed;
				ChatLogsMenuItem.Visibility = Visibility.Collapsed;
				_ChatLogs?.Close();
				_OutputConsole?.Close();
			}
			_serverInformationWindow?.Close();
		});
	}

	private void StartPlayTimeTimer()
	{
		playTimer = new DispatcherTimer();
		playTimer.Interval = TimeSpan.FromSeconds(1.0);
		playTimer.Tick += PlayTimer_Tick;
		playTimer.Start();
	}

	private void PlayTimer_Tick(object sender, EventArgs e)
	{
		playTime = playTime.Add(TimeSpan.FromSeconds(1.0));
		UpdatePlayTime(playTime);
	}

	private void UpdatePlayTime(TimeSpan playTime)
	{
		PlayTimeTextBlock.Text = $"PlayTime: {playTime:hh\\:mm\\:ss}";
	}

	private void Window_Loaded(object? sender, RoutedEventArgs e)
	{
		Windows.Win32.Foundation.HWND hWnd = (Windows.Win32.Foundation.HWND)new WindowInteropHelper(this).Handle;
		int windowLong = Windows.Win32.PInvoke.GetWindowLong(hWnd, Windows.Win32.UI.WindowsAndMessaging.WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
		windowLong |= 0x80;
		Windows.Win32.PInvoke.SetWindowLong(hWnd, Windows.Win32.UI.WindowsAndMessaging.WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, windowLong);
	}

	private void Window_Closed(object sender, EventArgs e)
	{
		App.Logger.WriteLine("MenuContainer::Window_Closed", "Context menu container closed");
	}

	private void RichPresenceMenuItem_Click(object sender, RoutedEventArgs e)
	{
		_watcher.RichPresence?.SetVisibility(((MenuItem)sender).IsChecked);
	}

	private void InviteDeeplinkMenuItem_Click(object sender, RoutedEventArgs e)
	{
		Clipboard.SetDataObject(_activityWatcher?.Data.GetInviteDeeplink());
	}

	private void ServerDetailsMenuItem_Click(object sender, RoutedEventArgs e)
	{
		ShowServerInformationWindow();
	}

	private void LogTracerMenuItem_Click(object sender, RoutedEventArgs e)
	{
		string text = _activityWatcher?.LogLocation;
		if (text != null)
		{
			Utilities.ShellExecute(text);
		}
	}

	private void CloseRobloxMenuItem_Click(object sender, RoutedEventArgs e)
	{
		if (Frontend.ShowMessageBox(Strings.ContextMenu_CloseRobloxMessage, MessageBoxImage.Exclamation, MessageBoxButton.YesNo) == MessageBoxResult.Yes)
		{
			_watcher.KillRobloxProcess();
		}
	}

	private void JoinLastServerMenuItem_Click(object sender, RoutedEventArgs e)
	{
		if (_activityWatcher == null)
		{
			throw new ArgumentNullException("_activityWatcher");
		}
		if (_gameHistoryWindow == null)
		{
			_gameHistoryWindow = new ServerHistory(_activityWatcher);
			_gameHistoryWindow.Closed += delegate
			{
				_gameHistoryWindow = null;
			};
		}
		if (!_gameHistoryWindow.IsVisible)
		{
			_gameHistoryWindow.ShowDialog();
		}
		else
		{
			_gameHistoryWindow.Activate();
		}
	}

	private void GamePassDetailsMenuItem_Click(object sender, RoutedEventArgs e)
	{
		if (_activityWatcher == null)
		{
			throw new ArgumentNullException("_activityWatcher");
		}
		long userId = _activityWatcher.Data.UserId;
		if (_GamepassWindow == null)
		{
			_GamepassWindow = new GamePassConsole(userId);
			_GamepassWindow.Closed += delegate
			{
				_GamepassWindow = null;
			};
		}
		if (!_GamepassWindow.IsVisible)
		{
			_GamepassWindow.ShowDialog();
		}
		else
		{
			_GamepassWindow.Activate();
		}
	}

	private void BetterBloxDataCentersMenuItem_Click(object sender, RoutedEventArgs e)
	{
		if (_activityWatcher == null)
		{
			throw new ArgumentNullException("_activityWatcher");
		}
		if (_betterbloxWindow == null)
		{
			_betterbloxWindow = new BetterBloxDataCenterConsole();
			_betterbloxWindow.Closed += delegate
			{
				_betterbloxWindow = null;
			};
		}
		if (!_betterbloxWindow.IsVisible)
		{
			_betterbloxWindow.ShowDialog();
		}
		else
		{
			_betterbloxWindow.Activate();
		}
	}

	private void MusicPlayerMenuItem_Click(object sender, RoutedEventArgs e)
	{
		if (_activityWatcher == null)
		{
			throw new ArgumentNullException("_activityWatcher");
		}
		if (_musicplayerWindow == null)
		{
			_musicplayerWindow = new MusicPlayer();
			_musicplayerWindow.Closed += delegate
			{
				_musicplayerWindow = null;
			};
		}
		if (!_musicplayerWindow.IsVisible)
		{
			_musicplayerWindow.ShowDialog();
		}
		else
		{
			_musicplayerWindow.Activate();
		}
	}

	private void OutputConsoleMenuItem_Click(object sender, RoutedEventArgs e)
	{
		if (_activityWatcher == null)
		{
			throw new ArgumentNullException("_activityWatcher");
		}
		if (_OutputConsole == null)
		{
			_OutputConsole = new OutputConsole(_activityWatcher);
			_OutputConsole.Closed += delegate
			{
				_OutputConsole = null;
			};
		}
		if (!_OutputConsole.IsVisible)
		{
			_OutputConsole.ShowDialog();
		}
		else
		{
			_OutputConsole.Activate();
		}
	}

	private void ChatLogsMenuItemMenuItem_Click(object sender, RoutedEventArgs e)
	{
		if (_activityWatcher == null)
		{
			throw new ArgumentNullException("_activityWatcher");
		}
		if (_ChatLogs == null)
		{
			_ChatLogs = new ChatLogs(_activityWatcher);
			_ChatLogs.Closed += delegate
			{
				_ChatLogs = null;
			};
		}
		if (!_ChatLogs.IsVisible)
		{
			_ChatLogs.ShowDialog();
		}
		else
		{
			_ChatLogs.Activate();
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
