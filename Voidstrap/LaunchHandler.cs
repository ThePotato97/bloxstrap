using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Voidstrap.Enums;
using Voidstrap.Extensions;
using Voidstrap.Integrations;
using Voidstrap.Resources;
using Voidstrap.UI;
using Voidstrap.UI.Elements.Dialogs;
using Voidstrap.UI.Elements.Installer;
using Voidstrap.UI.Elements.Settings;
using Voidstrap.Utility;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Voidstrap;

public static class LaunchHandler
{
	public static void ProcessNextAction(NextAction action, bool isUnfinishedInstall = false)
	{
		switch (action)
		{
		case NextAction.LaunchSettings:
			App.Logger.WriteLine("LaunchHandler::ProcessNextAction", "Opening settings");
			LaunchSettings();
			break;
		case NextAction.LaunchRoblox:
			App.Logger.WriteLine("LaunchHandler::ProcessNextAction", "Opening Roblox");
			LaunchRoblox(LaunchMode.Player);
			break;
		case NextAction.LaunchRobloxStudio:
			App.Logger.WriteLine("LaunchHandler::ProcessNextAction", "Opening Roblox Studio");
			LaunchRoblox(LaunchMode.Studio);
			break;
		default:
			App.Logger.WriteLine("LaunchHandler::ProcessNextAction", "Closing");
			App.Terminate(isUnfinishedInstall ? ErrorCode.ERROR_INSTALL_USEREXIT : ErrorCode.ERROR_SUCCESS);
			break;
		}
	}

	public static void ProcessLaunchArgs()
	{
		if (App.LaunchSettings.UninstallFlag.Active)
		{
			App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Opening uninstaller");
			LaunchUninstaller();
		}
		else if (App.LaunchSettings.MenuFlag.Active)
		{
			App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Opening settings");
			LaunchSettings();
		}
		else if (App.LaunchSettings.WatcherFlag.Active)
		{
			App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Opening watcher");
			LaunchWatcher();
		}
		else if (App.LaunchSettings.RobloxLaunchMode != LaunchMode.None)
		{
			App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", $"Opening bootstrapper ({App.LaunchSettings.RobloxLaunchMode})");
			LaunchRoblox(App.LaunchSettings.RobloxLaunchMode);
		}
		else if (App.LaunchSettings.BloxshadeFlag.Active)
		{
			App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Opening Bloxshade");
			LaunchBloxshadeConfig();
		}
		else if (!App.LaunchSettings.QuietFlag.Active)
		{
			App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Opening menu");
			LaunchMenu();
		}
		else
		{
			App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Closing - quiet flag active");
			App.Terminate();
		}
	}

	public static void LaunchInstaller()
	{
		using InterProcessLock interProcessLock = new InterProcessLock("Installer");
		if (!interProcessLock.IsAcquired)
		{
			Frontend.ShowMessageBox(Strings.Dialog_AlreadyRunning_Installer, MessageBoxImage.Hand);
			App.Terminate();
		}
		else if (App.LaunchSettings.UninstallFlag.Active)
		{
			Frontend.ShowMessageBox(Strings.Bootstrapper_FirstRunUninstall, MessageBoxImage.Hand);
			App.Terminate(ErrorCode.ERROR_INVALID_FUNCTION);
		}
		else if (App.LaunchSettings.QuietFlag.Active)
		{
			Installer installer = new Installer();
			if (!installer.CheckInstallLocation())
			{
				App.Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
			}
			installer.DoInstall();
			interProcessLock.Dispose();
			ProcessLaunchArgs();
		}
		else
		{
			new LanguageSelectorDialog().ShowDialog();
			Voidstrap.UI.Elements.Installer.MainWindow mainWindow = new Voidstrap.UI.Elements.Installer.MainWindow();
			mainWindow.ShowDialog();
			interProcessLock.Dispose();
			ProcessNextAction(mainWindow.CloseAction, !mainWindow.Finished);
		}
	}

	public static void LaunchUninstaller()
	{
		using InterProcessLock interProcessLock = new InterProcessLock("Uninstaller");
		if (!interProcessLock.IsAcquired)
		{
			Frontend.ShowMessageBox(Strings.Dialog_AlreadyRunning_Uninstaller, MessageBoxImage.Hand);
			App.Terminate();
			return;
		}
		bool flag = false;
		bool keepData = true;
		if (App.LaunchSettings.QuietFlag.Active)
		{
			flag = true;
		}
		else
		{
			UninstallerDialog uninstallerDialog = new UninstallerDialog();
			uninstallerDialog.ShowDialog();
			flag = uninstallerDialog.Confirmed;
			keepData = uninstallerDialog.KeepData;
		}
		if (!flag)
		{
			App.Terminate();
			return;
		}
		Installer.DoUninstall(keepData);
		Frontend.ShowMessageBox(Strings.Bootstrapper_SuccessfullyUninstalled, MessageBoxImage.Asterisk);
		App.Terminate();
	}

	public static void LaunchSettings()
	{
		using InterProcessLock interProcessLock = new InterProcessLock("Settings");
		if (interProcessLock.IsAcquired)
		{
			new Voidstrap.UI.Elements.Settings.MainWindow(Process.GetProcessesByName("Voidstrap").Length > 1).ShowDialog();
			return;
		}
		App.Logger.WriteLine("LaunchHandler::LaunchSettings", "Found an already existing menu window");
		Process process = (from x in Utilities.GetProcessesSafe()
			where x.MainWindowTitle == Strings.Menu_Title
			select x).FirstOrDefault();
		if (process != null)
		{
			Windows.Win32.PInvoke.SetForegroundWindow((Windows.Win32.Foundation.HWND)process.MainWindowHandle);
		}
		App.Terminate();
	}

	public static void LaunchMenu()
	{
		LaunchMenuDialog launchMenuDialog = new LaunchMenuDialog();
		launchMenuDialog.ShowDialog();
		ProcessNextAction(launchMenuDialog.CloseAction);
	}

	public static void LaunchRoblox(LaunchMode launchMode)
	{
		if (launchMode == LaunchMode.None)
		{
			throw new InvalidOperationException("No Roblox launch mode set");
		}
		if (!File.Exists(Path.Combine(Paths.System, "mfplat.dll")))
		{
			Frontend.ShowMessageBox(Strings.Bootstrapper_WMFNotFound, MessageBoxImage.Hand);
			if (!App.LaunchSettings.QuietFlag.Active)
			{
				Utilities.ShellExecute("https://support.microsoft.com/en-us/topic/media-feature-pack-list-for-windows-n-editions-c1c6fffa-d052-8338-7a79-a4bb980a700a");
			}
			App.Terminate(ErrorCode.ERROR_FILE_NOT_FOUND);
		}
		if (App.Settings.Prop.ConfirmLaunches && Mutex.TryOpenExisting("ROBLOX_singletonMutex", out Mutex _) && !App.Settings.Prop.MultiInstanceLaunching && (!App.Settings.Prop.IsGameEnabled || string.IsNullOrWhiteSpace(App.Settings.Prop.LaunchGameID)) && Frontend.ShowMessageBox(Strings.Bootstrapper_ConfirmLaunch, MessageBoxImage.Exclamation, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
		{
			App.Terminate();
			return;
		}
		App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Initializing bootstrapper");
		App.Bootstrapper = new Bootstrapper(launchMode);
		IBootstrapperDialog bootstrapperDialog = null;
		if (!App.LaunchSettings.QuietFlag.Active)
		{
			App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Initializing bootstrapper dialog");
			bootstrapperDialog = App.Settings.Prop.BootstrapperStyle.GetNew();
			App.Bootstrapper.Dialog = bootstrapperDialog;
			bootstrapperDialog.Bootstrapper = App.Bootstrapper;
		}
		App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Creating ROBLOX_singletonMutex");
		Mutex mutex = null;
		if (App.Settings.Prop.MultiInstanceLaunching)
		{
			try
			{
				mutex = new Mutex(initiallyOwned: true, "ROBLOX_singletonMutex");
				App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Created ROBLOX_singletonMutex");
			}
			catch
			{
				App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Failed to create ROBLOX_singletonMutex");
			}
		}
		Task.Run((Func<Task?>)App.Bootstrapper.Run).ContinueWith(delegate(Task t)
		{
			App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Bootstrapper task has finished");
			if (t.IsFaulted)
			{
				App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "An exception occurred when running the bootstrapper");
				if (t.Exception != null)
				{
					App.FinalizeExceptionHandling(t.Exception);
				}
			}
			if (mutex != null)
			{
				string text = "RobloxPlayerBeta".Split(".")[0];
				App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Resolved Roblox name " + text + ".exe, running  in background.");
				while (Process.GetProcessesByName(text).Any())
				{
					Thread.Sleep(5000);
				}
				App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Every Roblox instance is closed, terminating the process");
			}
			App.Terminate();
		});
		bootstrapperDialog?.ShowBootstrapper();
		App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Exiting");
	}

	public static void LaunchWatcher()
	{
		Watcher watcher = new Watcher();
		Task.Run((Func<Task?>)watcher.Run).ContinueWith(delegate(Task t)
		{
			App.Logger.WriteLine("LaunchHandler::LaunchWatcher", "Watcher task has finished");
			watcher.Dispose();
			if (t.IsFaulted)
			{
				App.Logger.WriteLine("LaunchHandler::LaunchWatcher", "An exception occurred when running the watcher");
				if (t.Exception != null)
				{
					App.FinalizeExceptionHandling(t.Exception);
				}
			}
			if (App.Settings.Prop.CleanerOptions != CleanerOptions.Never)
			{
				Cleaner.DoCleaning();
			}
			App.Terminate();
		});
	}

	public static void LaunchBloxshadeConfig()
	{
		App.Logger.WriteLine("LaunchHandler::LaunchBloxshade", "Showing unsupported warning");
		new BloxshadeDialog().ShowDialog();
		App.SoftTerminate();
	}
}
