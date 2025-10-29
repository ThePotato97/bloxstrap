using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using Voidstrap.Enums;
using Voidstrap.Resources;

namespace Voidstrap.Models.Persistable;

public class AppSettings
{
	public BootstrapperStyle BootstrapperStyle { get; set; } = BootstrapperStyle.FluentAeroDialog;

	public BootstrapperIcon BootstrapperIcon { get; set; }

	public CleanerOptions CleanerOptions { get; set; }

	public List<string> CleanerDirectories { get; set; } = new List<string>();

	public string BootstrapperTitle { get; set; } = "Voidstrap";

	public string BootstrapperIconCustomLocation { get; set; } = "";

	public Theme Theme { get; set; } = Theme.Voidstrap;

	public string? SelectedCustomTheme { get; set; }

	public bool CheckForUpdates { get; set; } = true;

	public bool IsChannelEnabled { get; set; }

	public bool UpdateRoblox { get; set; } = true;

	public bool DisableCrash { get; set; }

	public int CpuCoreLimit { get; set; } = Environment.ProcessorCount;

	public string ShiftlockCursorSelectedPath { get; set; } = "";

	public string UseCustomIcon { get; set; } = "";

	public string CustomGameName { get; set; } = "";

	public string PriorityLimit { get; set; } = "Normal";

	public string SelectedStatus { get; set; } = "Gray";

	public string ArrowCursorSelectedPath { get; set; } = "";

	public string ArrowFarCursorSelectedPath { get; set; } = "";

	public string IBeamCursorSelectedPath { get; set; } = "";

	public bool DisableSplashScreen { get; set; } = true;

	public bool EnableAnalytics { get; set; } = true;

	public bool ShouldExportConfig { get; set; } = true;

	public bool ShouldExportLogs { get; set; } = true;

	public bool UseFastFlagManager { get; set; } = true;

	public bool WPFSoftwareRender { get; set; }

	public bool FixTeleports { get; set; }

	public bool ConfirmLaunches { get; set; } = true;

	public bool HasLaunchedGame { get; set; }

	public bool OptimizeRoblox { get; set; }

	public bool BackgroundUpdatesEnabled { get; set; } = true;

	public bool MultiInstanceLaunching { get; set; }

	public bool EnableCustomStatusDisplay { get; set; } = true;

	public bool RenameClientToEuroTrucks2 { get; set; }

	public string ClientPath { get; set; } = Path.Combine(Paths.Base, "Roblox", "Player");

	public string Locale { get; set; } = "nil";

	public bool ForceRobloxLanguage { get; set; } = true;

	public bool FastFlagBypass { get; set; }

	public bool DarkTextures { get; set; }

	public bool EnableActivityTracking { get; set; } = true;

	public bool OverClockCPU { get; set; }

	public bool exitondissy { get; set; }

	public bool ServerUptimeBetterBLOXcuzitsbetterXD { get; set; } = true;

	public string DownloadingStringFormat { get; set; } = Strings.Bootstrapper_Status_Downloading + " {0} - {1}MB / {2}MB";

	public bool ConnectCloset { get; set; }

	public bool GameIconChecked { get; set; } = true;

	public bool ServerLocationGame { get; set; }

	public bool GameNameChecked { get; set; } = true;

	public bool GameCreatorChecked { get; set; } = true;

	public bool GameStatusChecked { get; set; } = true;

	public bool DX12Like { get; set; }

	public bool UseDiscordRichPresence { get; set; } = true;

	public bool HideRPCButtons { get; set; } = true;

	public bool ShowAccountOnRichPresence { get; set; } = true;

	public bool MultiAccount { get; set; }

	public bool ShowServerDetails { get; set; } = true;

	public string CustomFontLocation { get; set; } = string.Empty;

	public CursorType CursorType { get; set; }

	public ObservableCollection<CustomIntegration> CustomIntegrations { get; set; } = new ObservableCollection<CustomIntegration>();

	public bool UseDisableAppPatch { get; set; }

	public string Channel { get; set; } = "production";

	public string ChannelHash { get; set; } = "";

	public string LaunchGameID { get; set; } = "";

	public bool IsGameEnabled { get; set; }

	public bool IsBetterServersEnabled { get; set; }

	public bool OverClockGPU { get; set; }
}
