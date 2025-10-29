using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Shell;
using System.Windows.Threading;
using DiscordRPC;
using Microsoft.Win32;
using Voidstrap.Enums;
using Voidstrap.Extensions;
using Voidstrap.Models.APIs.GitHub;
using Voidstrap.Models.Attributes;
using Voidstrap.Models.Persistable;
using Voidstrap.Models.SettingTasks.Base;
using Voidstrap.UI;
using Voidstrap.UI.ViewModels.ContextMenu;
using Voidstrap.Utility;
using Wpf.Ui.Hardware;

namespace Voidstrap;

public partial class App : Application
{
	public const string ProjectName = "Voidstrap";

	public const string ProjectOwner = "Voidstrap";

	public const string ProjectRepository = "/voidstrap/Voidstrap/";

	public const string ProjectDownloadLink = "https://github.com/voidstrap/Voidstrap/releases";

	public const string ProjectHelpLink = "https://github.com/BloxstrapLabs/Bloxstrap/wiki";

	public const string ProjectSupportLink = "https://github.com/voidstrap/Voidstrap/issues/new";

	public const string RobloxPlayerAppName = "RobloxPlayerBeta";

	public const string RobloxStudioAppName = "RobloxStudioBeta";

	public const string UninstallKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Voidstrap";

	public const string ApisKey = "Software\\Voidstrap";

	public static readonly string RobloxCookiesFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox\\LocalStorage\\RobloxCookies.dat");

	public static BuildMetadataAttribute BuildMetadata = Assembly.GetExecutingAssembly().GetCustomAttribute<BuildMetadataAttribute>();

	public static string Version = Assembly.GetExecutingAssembly().GetName().Version.ToString();

	public static readonly MD5 MD5Provider = MD5.Create();

	public static readonly Logger Logger = new Logger();

	public static readonly Dictionary<string, BaseTask> PendingSettingTasks = new Dictionary<string, BaseTask>();

	public static readonly JsonManager<AppSettings> Settings = new JsonManager<AppSettings>();

	public static readonly JsonManager<DownloadStats> DownloadStats = new JsonManager<DownloadStats>();

	public static readonly JsonManager<State> State = new JsonManager<State>();

	public static readonly JsonManager<RobloxState> RobloxState = new JsonManager<RobloxState>();

	public static readonly FastFlagManager FastFlags = new FastFlagManager();

	public static readonly GBSEditor GlobalSettings = new GBSEditor();

	private static readonly MD5 mD5 = MD5.Create();

	private static MD5? _md5Provider = mD5;

	private static HttpClient? _httpClient;

	private static bool _showingExceptionDialog = false;

	public static DiscordRpcClient? DiscordClient;

	public static LaunchSettings LaunchSettings { get; private set; } = null;

	public static Bootstrapper? Bootstrapper { get; set; } = null;

	public static bool IsActionBuild => !string.IsNullOrEmpty(BuildMetadata.CommitRef);

	public static bool IsProductionBuild
	{
		get
		{
			if (IsActionBuild)
			{
				return BuildMetadata.CommitRef.StartsWith("tag", StringComparison.Ordinal);
			}
			return false;
		}
	}

	public static bool IsStudioVisible => !string.IsNullOrEmpty(State.Prop.Studio.VersionGuid);

	public static HttpClient HttpClient => _httpClient ?? (_httpClient = new HttpClient(new HttpClientLoggingHandler(new HttpClientHandler
	{
		AutomaticDecompression = DecompressionMethods.All
	})));

	public static void Terminate(ErrorCode exitCode = ErrorCode.ERROR_SUCCESS)
	{
		Logger.WriteLine("App::Terminate", $"Terminating with exit code {exitCode} ({exitCode})");
		Environment.Exit((int)exitCode);
	}

	public static void SoftTerminate(ErrorCode exitCode = ErrorCode.ERROR_SUCCESS)
	{
		int exitCodeNum = (int)exitCode;
		Logger.WriteLine("App::SoftTerminate", $"Terminating with exit code {exitCodeNum} ({exitCode})");
		Application.Current.Dispatcher.Invoke(delegate
		{
			Application.Current.Shutdown(exitCodeNum);
		});
	}

	private void GlobalExceptionHandler(object sender, DispatcherUnhandledExceptionEventArgs e)
	{
		e.Handled = true;
		Logger.WriteLine("App::GlobalExceptionHandler", "An exception occurred");
		FinalizeExceptionHandling(e.Exception);
	}

	public static void FinalizeExceptionHandling(AggregateException ex)
	{
		foreach (Exception innerException in ex.InnerExceptions)
		{
			Logger.WriteException("App::FinalizeExceptionHandling", innerException);
		}
		FinalizeExceptionHandling(ex.GetBaseException(), log: false);
	}

	public static void FinalizeExceptionHandling(Exception ex, bool log = true)
	{
		if (log)
		{
			Logger.WriteException("App::FinalizeExceptionHandling", ex);
		}
		if (_showingExceptionDialog)
		{
			return;
		}
		_showingExceptionDialog = true;
		SendLog();
		if (Bootstrapper?.Dialog != null)
		{
			if (Bootstrapper.Dialog.TaskbarProgressValue == 0.0)
			{
				Bootstrapper.Dialog.TaskbarProgressValue = 1.0;
			}
			Bootstrapper.Dialog.TaskbarProgressState = TaskbarItemProgressState.Error;
		}
		Frontend.ShowExceptionDialog(ex);
		Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
	}

	public static async Task<GithubRelease?> GetLatestRelease()
	{
		try
		{
			GithubRelease githubRelease = await Http.GetJson<GithubRelease>("https://api.github.com/repos//voidstrap/Voidstrap//releases/latest");
			if (githubRelease == null || githubRelease.Assets == null)
			{
				Logger.WriteLine("App::GetLatestRelease", "Encountered invalid data");
				return null;
			}
			return githubRelease;
		}
		catch (Exception ex)
		{
			Logger.WriteException("App::GetLatestRelease", ex);
		}
		return null;
	}

	public static void SendStat(string key, string value)
	{
	}

	public static void SendLog()
	{
	}

	public static void AssertWindowsOSVersion()
	{
		if (Environment.OSVersion.Version.Major < 7)
		{
			Logger.WriteLine("App::AssertWindowsOSVersion", $"Detected unsupported Windows version ({Environment.OSVersion.Version}).");
			if (!LaunchSettings.QuietFlag.Active)
			{
				Frontend.ShowMessageBox("Your Windows Version is not supported with Voidstrap!", MessageBoxImage.Hand);
			}
			Terminate(ErrorCode.ERROR_INVALID_FUNCTION);
		}
	}

	protected override void OnStartup(StartupEventArgs e)
	{
		Locale.Initialize();
		base.OnStartup(e);
		Logger.WriteLine("App::OnStartup", "Starting Voidstrap v" + Version);
		string text = "Voidstrap/" + Version;
		if (IsActionBuild)
		{
			Logger.WriteLine("App::OnStartup", $"Compiled {BuildMetadata.Timestamp.ToFriendlyString()} from commit {BuildMetadata.CommitHash} ({BuildMetadata.CommitRef})");
			text = ((!IsProductionBuild) ? (text + $" (Artifact {BuildMetadata.CommitHash}, {BuildMetadata.CommitRef})") : (text + " (Production)"));
		}
		else
		{
			Logger.WriteLine("App::OnStartup", "Compiled " + BuildMetadata.Timestamp.ToFriendlyString() + " from " + BuildMetadata.Machine);
			text = text + " (Build " + Convert.ToBase64String(Encoding.UTF8.GetBytes(BuildMetadata.Machine)) + ")";
		}
		Logger.WriteLine("App::OnStartup", "Loaded from " + Paths.Process);
		Logger.WriteLine("App::OnStartup", "Temp path is " + Paths.Temp);
		Logger.WriteLine("App::OnStartup", "WindowsStartMenu path is " + Paths.WindowsStartMenu);
		HttpClient.Timeout = TimeSpan.FromSeconds(30.0);
		HttpClient.DefaultRequestHeaders.Add("User-Agent", text);
		LaunchSettings = new LaunchSettings(e.Args);
		using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Voidstrap");
		string text2 = null;
		bool flag = false;
		if (registryKey?.GetValue("InstallLocation") is string text3)
		{
			if (Directory.Exists(text3))
			{
				text2 = text3;
			}
			else
			{
				Match match = Regex.Match(text3, "^[a-zA-Z]:\\\\Users\\\\([^\\\\]+)", RegexOptions.IgnoreCase);
				if (match.Success)
				{
					string text4 = text3.Replace(match.Value, Paths.UserProfile, StringComparison.InvariantCultureIgnoreCase);
					if (Directory.Exists(text4))
					{
						text2 = text4;
						flag = true;
					}
				}
			}
		}
		if (text2 == null)
		{
			string text5 = Directory.GetParent(Paths.Process)?.FullName;
			if (text5 != null)
			{
				string[] array = (from x in Directory.GetFiles(text5)
					select Path.GetFileName(x)).ToArray();
				if (array.Length <= 3 && array.Contains("Settings.json") && array.Contains("State.json") && array.Contains("DownloadStats.json"))
				{
					text2 = text5;
					flag = true;
				}
			}
		}
		if (flag && text2 != null)
		{
			Installer installer = new Installer
			{
				InstallLocation = text2,
				IsImplicitInstall = true
			};
			if (installer.CheckInstallLocation())
			{
				Logger.WriteLine("App::OnStartup", "Changing install location to '" + text2 + "'");
				installer.DoInstall();
			}
			else
			{
				text2 = null;
			}
		}
		if (text2 == null)
		{
			Logger.Initialize(useTempDir: true);
			LaunchHandler.LaunchInstaller();
			return;
		}
		Paths.Initialize(text2);
		if (Paths.Process != Paths.Application && !File.Exists(Paths.Application))
		{
			File.Copy(Paths.Process, Paths.Application);
		}
		Logger.Initialize(LaunchSettings.UninstallFlag.Active);
		if (!Logger.Initialized && !Logger.NoWriteMode)
		{
			Logger.WriteLine("App::OnStartup", "Possible duplicate launch detected, terminating.");
			Terminate();
		}
		DownloadStats.Load();
		State.Load();
		RobloxState.Load();
		FastFlags.Load(alertFailure: false);
		Settings.Load();
		RPCCustomizerViewModel rPCCustomizerViewModel = new RPCCustomizerViewModel();
		if (rPCCustomizerViewModel.AutoStartRpc && !string.IsNullOrWhiteSpace(rPCCustomizerViewModel.ApplicationId))
		{
			rPCCustomizerViewModel.GetType().GetMethod("SafeStartRpc", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(rPCCustomizerViewModel, null);
		}
		Application.Current.Resources["RPCCustomizerVM"] = rPCCustomizerViewModel;
		JsonManager<AppSettings> settings = Settings;
		if (settings != null && settings.Prop?.WPFSoftwareRender == true)
		{
			HardwareAcceleration.DisableAllAnimations();
			HardwareAcceleration.FreeMemory();
			HardwareAcceleration.OptimizeVisualRendering();
			HardwareAcceleration.DisableTransparencyEffects();
			HardwareAcceleration.MinimizeMemoryFootprint();
		}
		if (!Locale.SupportedLocales.ContainsKey(Settings.Prop.Locale))
		{
			Settings.Prop.Locale = "nil";
			Settings.Save();
		}
		Locale.Set(Settings.Prop.Locale);
		if (!LaunchSettings.BypassUpdateCheck)
		{
			Installer.HandleUpgrade();
		}
		WindowsRegistry.RegisterApis();
		LaunchHandler.ProcessLaunchArgs();
	}

	protected override void OnExit(ExitEventArgs e)
	{
		try
		{
			if (Application.Current.MainWindow?.DataContext is RPCCustomizerViewModel rPCCustomizerViewModel)
			{
				rPCCustomizerViewModel?.GetType().GetMethod("SafeStopRpc", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(rPCCustomizerViewModel, null);
			}
			DiscordClient?.Dispose();
			DiscordClient = null;
			if (Application.Current.MainWindow?.DataContext is MusicPlayerViewModel musicPlayerViewModel)
			{
				musicPlayerViewModel.Dispose();
			}
		}
		catch (Exception)
		{
		}
		base.OnExit(e);
	}
}
