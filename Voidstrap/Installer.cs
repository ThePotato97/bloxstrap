using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using ShellLink;
using Voidstrap.Enums;
using Voidstrap.Extensions;
using Voidstrap.Resources;
using Voidstrap.UI;
using Voidstrap.Utility;

namespace Voidstrap;

internal class Installer
{
	private const bool OpenReleaseNotes = false;

	public string InstallLocation = Path.Combine(Paths.LocalAppData, "Voidstrap");

	public bool CreateDesktopShortcuts = true;

	public bool CreateStartMenuShortcuts = true;

	public bool EnableAnalytics = true;

	public bool VoidstrapRPCReal = true;

	public bool IsImplicitInstall;

	private static string DesktopShortcut => Path.Combine(Paths.Desktop, "Voidstrap.lnk");

	private static string StartMenuShortcut => Path.Combine(Paths.WindowsStartMenu, "Voidstrap.lnk");

	public bool ExistingDataPresent => File.Exists(Path.Combine(InstallLocation, "Settings.json"));

	public string InstallLocationError { get; set; } = "";

	public void DoInstall()
	{
		App.Logger.WriteLine("Installer::DoInstall", "Beginning installation");
		Directory.CreateDirectory(InstallLocation);
		Paths.Initialize(InstallLocation);
		if (!IsImplicitInstall)
		{
			Filesystem.AssertReadOnly(Paths.Application);
			try
			{
				File.Copy(Paths.Process, Paths.Application, overwrite: true);
			}
			catch (Exception ex)
			{
				App.Logger.WriteLine("Installer::DoInstall", "Could not overwrite executable");
				App.Logger.WriteException("Installer::DoInstall", ex);
				Frontend.ShowMessageBox(Strings.Installer_Install_CannotOverwrite, MessageBoxImage.Hand);
				App.Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
			}
		}
		using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Voidstrap"))
		{
			registryKey.SetValueSafe("DisplayIcon", Paths.Application + ",0");
			registryKey.SetValueSafe("DisplayName", "Voidstrap");
			registryKey.SetValueSafe("DisplayVersion", App.Version);
			if (registryKey.GetValue("InstallDate") == null)
			{
				registryKey.SetValueSafe("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
			}
			registryKey.SetValueSafe("InstallLocation", Paths.Base);
			registryKey.SetValueSafe("NoRepair", 1);
			registryKey.SetValueSafe("Publisher", "Voidstrap");
			registryKey.SetValueSafe("ModifyPath", "\"" + Paths.Application + "\" -settings");
			registryKey.SetValueSafe("QuietUninstallString", "\"" + Paths.Application + "\" -uninstall -quiet");
			registryKey.SetValueSafe("UninstallString", "\"" + Paths.Application + "\" -uninstall");
			registryKey.SetValueSafe("HelpLink", "https://github.com/BloxstrapLabs/Bloxstrap/wiki");
			registryKey.SetValueSafe("URLInfoAbout", "https://github.com/voidstrap/Voidstrap/issues/new");
			registryKey.SetValueSafe("URLUpdateInfo", "https://github.com/voidstrap/Voidstrap/releases");
		}
		WindowsRegistry.RegisterApis();
		WindowsRegistry.RegisterPlayer();
		if (CreateDesktopShortcuts)
		{
			Voidstrap.Utility.Shortcut.Create(Paths.Application, "", DesktopShortcut);
		}
		if (CreateStartMenuShortcuts)
		{
			Voidstrap.Utility.Shortcut.Create(Paths.Application, "", StartMenuShortcut);
		}
		App.Settings.Load(alertFailure: false);
		App.State.Load(alertFailure: false);
		App.FastFlags.Load(alertFailure: false);
		App.Settings.Prop.EnableAnalytics = EnableAnalytics;
		if (App.IsStudioVisible)
		{
			WindowsRegistry.RegisterStudio();
		}
		App.Settings.Save();
		App.Logger.WriteLine("Installer::DoInstall", "Installation finished");
	}

	private bool ValidateLocation()
	{
		if (InstallLocation.Length <= 3)
		{
			return false;
		}
		if (InstallLocation.StartsWith("\\\\"))
		{
			return false;
		}
		if (InstallLocation.StartsWith(Path.GetTempPath(), StringComparison.InvariantCultureIgnoreCase) || InstallLocation.Contains("\\Temp\\", StringComparison.InvariantCultureIgnoreCase))
		{
			return false;
		}
		if (InstallLocation.Contains("OneDrive", StringComparison.InvariantCultureIgnoreCase))
		{
			return false;
		}
		if (string.Compare(Directory.GetParent(InstallLocation)?.FullName, Paths.UserProfile, StringComparison.InvariantCultureIgnoreCase) == 0)
		{
			return false;
		}
		if (InstallLocation.Contains("Program Files"))
		{
			return false;
		}
		return true;
	}

	public bool CheckInstallLocation()
	{
		if (string.IsNullOrEmpty(InstallLocation))
		{
			InstallLocationError = Strings.Menu_InstallLocation_NotSet;
		}
		else if (!ValidateLocation())
		{
			InstallLocationError = Strings.Menu_InstallLocation_CantInstall;
		}
		else
		{
			if (!IsImplicitInstall && !InstallLocation.EndsWith("Voidstrap", StringComparison.InvariantCultureIgnoreCase) && Directory.Exists(InstallLocation) && Directory.EnumerateFileSystemEntries(InstallLocation).Any())
			{
				string text = Path.Combine(InstallLocation, "Voidstrap");
				switch (Frontend.ShowMessageBox(string.Format(Strings.Menu_InstallLocation_NotEmpty, text), MessageBoxImage.Exclamation, MessageBoxButton.YesNoCancel, MessageBoxResult.Yes))
				{
				case MessageBoxResult.Yes:
					InstallLocation = text;
					break;
				case MessageBoxResult.None:
				case MessageBoxResult.Cancel:
					return false;
				}
			}
			try
			{
				string path = Path.Combine(InstallLocation, "VoidstrapWriteTest.txt");
				Directory.CreateDirectory(InstallLocation);
				File.WriteAllText(path, "");
				File.Delete(path);
			}
			catch (UnauthorizedAccessException)
			{
				InstallLocationError = Strings.Menu_InstallLocation_NoWritePerms;
			}
			catch (Exception ex2)
			{
				InstallLocationError = ex2.Message;
			}
		}
		return string.IsNullOrEmpty(InstallLocationError);
	}

	public static void DoUninstall(bool keepData)
	{
		List<Process> list = new List<Process>();
		if (!string.IsNullOrEmpty(App.State.Prop.Player.VersionGuid))
		{
			list.AddRange(Process.GetProcessesByName("RobloxPlayerBeta"));
		}
		if (App.IsStudioVisible)
		{
			list.AddRange(Process.GetProcessesByName("RobloxStudioBeta"));
		}
		if (list.Any())
		{
			if (Frontend.ShowMessageBox(Strings.Bootstrapper_Uninstall_RobloxRunning, MessageBoxImage.Asterisk, MessageBoxButton.OKCancel, MessageBoxResult.OK) != MessageBoxResult.OK)
			{
				App.Terminate(ErrorCode.ERROR_CANCELLED);
				return;
			}
			try
			{
				foreach (Process item in list)
				{
					item.Kill();
					item.Close();
				}
			}
			catch (Exception value)
			{
				App.Logger.WriteLine("Installer::DoUninstall", $"Failed to close process! {value}");
			}
		}
		string robloxFolder = Path.Combine(Paths.LocalAppData, "Roblox");
		bool flag = true;
		bool flag2 = true;
		using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\roblox-player");
		object obj = registryKey?.GetValue("InstallLocation");
		if (registryKey == null || !(obj is string))
		{
			flag = false;
			WindowsRegistry.Unregister("roblox");
			WindowsRegistry.Unregister("roblox-player");
		}
		else
		{
			WindowsRegistry.RegisterPlayer(Path.Combine((string)obj, "RobloxPlayerBeta.exe"), "%1");
		}
		using RegistryKey registryKey2 = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\roblox-studio");
		object obj2 = registryKey2?.GetValue("InstallLocation");
		if (registryKey2 == null || !(obj2 is string))
		{
			flag2 = false;
			WindowsRegistry.Unregister("roblox-studio");
			WindowsRegistry.Unregister("roblox-studio-auth");
			WindowsRegistry.Unregister("Roblox.Place");
			WindowsRegistry.Unregister(".rbxl");
			WindowsRegistry.Unregister(".rbxlx");
		}
		else
		{
			string handler = Path.Combine((string)obj2, "RobloxStudioBeta.exe");
			Path.Combine((string)obj2, "RobloxStudioLauncherBeta.exe");
			WindowsRegistry.RegisterStudioProtocol(handler, "%1");
			WindowsRegistry.RegisterStudioFileClass(handler, "-ide \"%1\"");
		}
		Registry.CurrentUser.DeleteSubKey("Software\\Voidstrap");
		List<Action> list2 = new List<Action>
		{
			delegate
			{
				foreach (string item2 in from x in Directory.GetFiles(Paths.Desktop)
					where x.EndsWith("lnk")
					select x)
				{
					if (ShellLink.Shortcut.ReadFromFile(item2).ExtraData.EnvironmentVariableDataBlock?.TargetUnicode == Paths.Application)
					{
						File.Delete(item2);
					}
				}
			},
			delegate
			{
				File.Delete(StartMenuShortcut);
			},
			delegate
			{
				Directory.Delete(Paths.Versions, recursive: true);
			},
			delegate
			{
				Directory.Delete(Paths.Downloads, recursive: true);
			},
			delegate
			{
				File.Delete(App.State.FileLocation);
			},
			delegate
			{
				if (Paths.Roblox == Path.Combine(Paths.Base, "Roblox"))
				{
					Directory.Delete(Paths.Roblox, recursive: true);
				}
			}
		};
		if (!keepData)
		{
			list2.AddRange(new List<Action>
			{
				delegate
				{
					Directory.Delete(Paths.Mods, recursive: true);
				},
				delegate
				{
					Directory.Delete(Paths.Logs, recursive: true);
				},
				delegate
				{
					File.Delete(App.Settings.FileLocation);
				}
			});
		}
		bool flag3 = Directory.GetFiles(Paths.Base).Length <= 3;
		if (flag3)
		{
			list2.Add(delegate
			{
				Directory.Delete(Paths.Base, recursive: true);
			});
		}
		if (!flag && !flag2 && Directory.Exists(robloxFolder))
		{
			list2.Add(delegate
			{
				Directory.Delete(robloxFolder, recursive: true);
			});
		}
		list2.Add(delegate
		{
			Registry.CurrentUser.DeleteSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Voidstrap");
		});
		foreach (Action item3 in list2)
		{
			try
			{
				item3();
			}
			catch (Exception ex)
			{
				App.Logger.WriteLine("Installer::DoUninstall", $"Encountered exception when running cleanup sequence (#{list2.IndexOf(item3)})");
				App.Logger.WriteException("Installer::DoUninstall", ex);
			}
		}
		if (Directory.Exists(Paths.Base))
		{
			string text = ((!flag3) ? ("del /Q \"" + Paths.Application + "\"") : $"del /Q \"{Paths.Base}\\*\" && rmdir \"{Paths.Base}\"");
			Process.Start(new ProcessStartInfo
			{
				FileName = "cmd.exe",
				Arguments = "/c timeout 5 && " + text,
				UseShellExecute = true,
				WindowStyle = ProcessWindowStyle.Hidden
			});
		}
	}

	public static void HandleUpgrade()
	{
		if (!File.Exists(Paths.Application) || Paths.Process == Paths.Application)
		{
			return;
		}
		bool flag = App.LaunchSettings.UpgradeFlag.Active || Paths.Process.StartsWith(Path.Combine(Paths.Base, "Updates")) || Paths.Process.StartsWith(Path.Combine(Paths.LocalAppData, "Temp")) || Paths.Process.StartsWith(Paths.TempUpdates);
		string productVersion = FileVersionInfo.GetVersionInfo(Paths.Application).ProductVersion;
		string productVersion2 = FileVersionInfo.GetVersionInfo(Paths.Process).ProductVersion;
		if (MD5Hash.FromFile(Paths.Process) == MD5Hash.FromFile(Paths.Application) || (productVersion2 != null && productVersion != null && Utilities.CompareVersions(productVersion2, productVersion) == VersionComparison.LessThan && Frontend.ShowMessageBox(Strings.InstallChecker_VersionLessThanInstalled, MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes) || (!flag && Frontend.ShowMessageBox(Strings.InstallChecker_VersionDifferentThanInstalled, MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes))
		{
			return;
		}
		App.Logger.WriteLine("Installer::HandleUpgrade", "Doing upgrade");
		Filesystem.AssertReadOnly(Paths.Application);
		using (InterProcessLock interProcessLock = new InterProcessLock("AutoUpdater", TimeSpan.FromSeconds(5.0)))
		{
			if (!interProcessLock.IsAcquired)
			{
				App.Logger.WriteLine("Installer::HandleUpgrade", "Failed to update! (Could not obtain singleton mutex)");
				return;
			}
		}
		for (int i = 1; i <= 10; i++)
		{
			try
			{
				File.Copy(Paths.Process, Paths.Application, overwrite: true);
			}
			catch (Exception ex)
			{
				switch (i)
				{
				case 1:
					App.Logger.WriteLine("Installer::HandleUpgrade", "Waiting for write permissions to update version");
					break;
				case 10:
					App.Logger.WriteLine("Installer::HandleUpgrade", "Failed to update! (Could not get write permissions after 10 tries/5 seconds)");
					App.Logger.WriteException("Installer::HandleUpgrade", ex);
					return;
				}
				Thread.Sleep(500);
				continue;
			}
			break;
		}
		using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Voidstrap"))
		{
			registryKey.SetValueSafe("DisplayVersion", App.Version);
			registryKey.SetValueSafe("Publisher", "Voidstrap");
			registryKey.SetValueSafe("HelpLink", "https://github.com/BloxstrapLabs/Bloxstrap/wiki");
			registryKey.SetValueSafe("URLInfoAbout", "https://github.com/voidstrap/Voidstrap/issues/new");
			registryKey.SetValueSafe("URLUpdateInfo", "https://github.com/voidstrap/Voidstrap/releases");
		}
		if (productVersion != null)
		{
			if (Utilities.CompareVersions(productVersion, "2.2.0") == VersionComparison.LessThan)
			{
				string path = Path.Combine(Paths.Integrations, "rbxfpsunlocker");
				try
				{
					if (Directory.Exists(path))
					{
						Directory.Delete(path, recursive: true);
					}
				}
				catch (Exception ex2)
				{
					App.Logger.WriteException("Installer::HandleUpgrade", ex2);
				}
			}
			if (Utilities.CompareVersions(productVersion, "2.3.0") == VersionComparison.LessThan)
			{
				string path2 = Path.Combine(Paths.Mods, "dxgi.dll");
				string path3 = Path.Combine(Paths.Mods, "ReShade.ini");
				if (File.Exists(path2))
				{
					File.Delete(path2);
				}
				if (File.Exists(path3))
				{
					File.Delete(path3);
				}
			}
			if (Utilities.CompareVersions(productVersion, "2.5.0") == VersionComparison.LessThan)
			{
				App.FastFlags.SetValue("DFFlagDisableDPIScale", null);
				App.FastFlags.SetValue("DFFlagVariableDPIScale2", null);
			}
			if (Utilities.CompareVersions(productVersion, "2.6.0") == VersionComparison.LessThan)
			{
				if (App.Settings.Prop.UseDisableAppPatch)
				{
					try
					{
						File.Delete(Path.Combine(Paths.Mods, "ExtraContent\\places\\Mobile.rbxl"));
					}
					catch (Exception ex3)
					{
						App.Logger.WriteException("Installer::HandleUpgrade", ex3);
					}
					App.Settings.Prop.EnableActivityTracking = true;
				}
				if (App.Settings.Prop.BootstrapperStyle == BootstrapperStyle.ClassicFluentDialog)
				{
					App.Settings.Prop.BootstrapperStyle = BootstrapperStyle.FluentDialog;
				}
				int.TryParse(App.FastFlags.GetPreset("Rendering.Framerate"), out var result);
				if (result == 0)
				{
					App.FastFlags.SetPreset("Rendering.Framerate", null);
				}
			}
			if (Utilities.CompareVersions(productVersion, "1.0.3.6") == VersionComparison.LessThan)
			{
				if (flag)
				{
					if (App.LaunchSettings.Args.Length == 0)
					{
						App.LaunchSettings.RobloxLaunchMode = LaunchMode.Player;
					}
					string text = App.LaunchSettings.Args.FirstOrDefault((string x) => x.Contains("roblox"));
					if (text != null)
					{
						App.LaunchSettings.RobloxLaunchMode = LaunchMode.Player;
						App.LaunchSettings.RobloxLaunchArgs = text;
					}
				}
				string text2 = Path.Combine(Paths.Desktop, "Play Roblox.lnk");
				string path4 = Path.Combine(Paths.WindowsStartMenu, "Voidstrap");
				if (File.Exists(text2))
				{
					File.Move(text2, DesktopShortcut, overwrite: true);
				}
				if (Directory.Exists(path4))
				{
					try
					{
						Directory.Delete(path4, recursive: true);
					}
					catch (Exception ex4)
					{
						App.Logger.WriteException("Installer::HandleUpgrade", ex4);
					}
					Voidstrap.Utility.Shortcut.Create(Paths.Application, "", StartMenuShortcut);
				}
				Registry.CurrentUser.DeleteSubKeyTree("Software\\Voidstrap", throwOnMissingSubKey: false);
				WindowsRegistry.RegisterPlayer();
				App.FastFlags.SetValue("FFlagDisableNewIGMinDUA", null);
				App.FastFlags.SetValue("FFlagFixGraphicsQuality", null);
			}
			if (Utilities.CompareVersions(productVersion, "2.8.1") == VersionComparison.LessThan)
			{
				App.FastFlags.SetValue("FIntNewInGameMenuPercentRollout3", null);
				App.FastFlags.SetValue("FFlagEnableInGameMenuControls", null);
				App.FastFlags.SetValue("FFlagEnableInGameMenuModernization", null);
				App.FastFlags.SetValue("FFlagEnableInGameMenuChrome", null);
				App.FastFlags.SetValue("FFlagFixReportButtonCutOff", null);
				App.FastFlags.SetValue("FFlagEnableMenuControlsABTest", null);
				App.FastFlags.SetValue("FFlagEnableV3MenuABTest3", null);
				App.FastFlags.SetValue("FFlagEnableInGameMenuChromeABTest3", null);
				App.FastFlags.SetValue("FFlagEnableInGameMenuChromeABTest4", null);
			}
			if (Utilities.CompareVersions(productVersion, "2.8.2") == VersionComparison.LessThan)
			{
				string path5 = Path.Combine(Paths.Base, "Roblox");
				if (Directory.Exists(path5))
				{
					try
					{
						Directory.Delete(path5, recursive: true);
					}
					catch (Exception ex5)
					{
						App.Logger.WriteLine("Installer::HandleUpgrade", "Failed to delete the Roblox directory");
						App.Logger.WriteException("Installer::HandleUpgrade", ex5);
					}
				}
			}
			if (Utilities.CompareVersions(productVersion, "2.8.3") == VersionComparison.LessThan)
			{
				App.State.Prop.Player.VersionGuid = "";
				App.State.Prop.Studio.VersionGuid = "";
			}
			App.Settings.Save();
			App.FastFlags.Save();
			App.State.Save();
		}
		if (productVersion2 != null && !flag)
		{
			Frontend.ShowMessageBox(string.Format(Strings.InstallChecker_Updated, productVersion2), MessageBoxImage.Asterisk);
		}
	}
}
