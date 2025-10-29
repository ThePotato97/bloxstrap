using System;
using System.Buffers;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Shell;
using ICSharpCode.SharpZipLib.Core;
using ICSharpCode.SharpZipLib.Zip;
using Microsoft.VisualBasic.Devices;
using Microsoft.Win32;
using RobloxDX12Optimizer;
using Voidstrap.AppData;
using Voidstrap.Enums;
using Voidstrap.Exceptions;
using Voidstrap.Extensions;
using Voidstrap.Models;
using Voidstrap.Models.APIs.GitHub;
using Voidstrap.Models.APIs.Roblox;
using Voidstrap.Models.Manifest;
using Voidstrap.Resources;
using Voidstrap.RobloxInterfaces;
using Voidstrap.UI;
using Voidstrap.UI.Elements.Bootstrapper.Base;
using Voidstrap.Utility;

namespace Voidstrap;

public class Bootstrapper
{
	internal static class NativeMethods
	{
		internal enum PriorityClass : uint
		{
			PROCESS_MODE_BACKGROUND_BEGIN = 0x100000u,
			PROCESS_MODE_BACKGROUND_END = 0x200000u
		}

		[DllImport("kernel32.dll")]
		internal static extern bool SetProcessPriority(nint handle, PriorityClass priorityClass);
	}

	private const int ProgressBarMaximum = 10000;

	private const double TaskbarProgressMaximumWpf = 1.0;

	private const int TaskbarProgressMaximumWinForms = 100;

	private const string AppSettings = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n<Settings>\r\n\t<ContentFolder>content</ContentFolder>\r\n\t<BaseUrl>http://www.roblox.com</BaseUrl>\r\n</Settings>\r\n";

	private readonly FastZipEvents _fastZipEvents = new FastZipEvents();

	private readonly CancellationTokenSource _cancelTokenSource = new CancellationTokenSource();

	private readonly IAppData AppData;

	private readonly LaunchMode _launchMode;

	private AggressivePerformanceManager? _gpuPerfManager;

	private string _launchCommandLine = App.LaunchSettings.RobloxLaunchArgs;

	private string _latestVersionGuid;

	private string _latestVersionDirectory;

	private PackageManifest _versionPackageManifest;

	private bool _isInstalling;

	private double _progressIncrement;

	private double _taskbarProgressIncrement;

	private double _taskbarProgressMaximum;

	private long _totalDownloadedBytes;

	private CancellationTokenSource? _optimizationCts;

	private Thread _monitorThread;

	private bool _running;

	private bool _noConnection;

	private AsyncMutex? _mutex;

	private int _appPid;

	private int totalPackageSize;

	public IBootstrapperDialog? Dialog;

	private Process? _robloxProcess;

	private System.Threading.Timer? _gcTimer;

	private System.Threading.Timer? _processOptimizerTimer;

	private Stopwatch? _downloadStopwatch;

	private static readonly HttpClient _http = new HttpClient(new HttpClientHandler
	{
		AllowAutoRedirect = true
	})
	{
		Timeout = TimeSpan.FromSeconds(7.0)
	};

	private nint _originalAffinity;

	private ProcessPriorityClass _originalPriority;

	private static readonly float CpuHighThreshold = 80f;

	private static readonly float CpuLowThreshold = 20f;

	private static readonly float MemoryHighThreshold = 0.7f;

	private static readonly int MinWorkingSetMB = 50;

	private bool _mustUpgrade
	{
		get
		{
			if (!string.IsNullOrEmpty(AppData.State.VersionGuid))
			{
				return !File.Exists(AppData.ExecutablePath);
			}
			return true;
		}
	}

	public bool IsStudioLaunch => _launchMode != LaunchMode.Player;

	public Bootstrapper(LaunchMode launchMode)
	{
		_launchMode = launchMode;
		FastZipEvents fastZipEvents = _fastZipEvents;
		fastZipEvents.FileFailure = (FileFailureHandler)Delegate.Combine(fastZipEvents.FileFailure, (FileFailureHandler)delegate(object _, ScanFailureEventArgs e)
		{
			throw e.Exception;
		});
		FastZipEvents fastZipEvents2 = _fastZipEvents;
		fastZipEvents2.DirectoryFailure = (DirectoryFailureHandler)Delegate.Combine(fastZipEvents2.DirectoryFailure, (DirectoryFailureHandler)delegate(object _, ScanFailureEventArgs e)
		{
			throw e.Exception;
		});
		FastZipEvents fastZipEvents3 = _fastZipEvents;
		fastZipEvents3.ProcessFile = (ProcessFileHandler)Delegate.Combine(fastZipEvents3.ProcessFile, (ProcessFileHandler)delegate(object _, ScanEventArgs e)
		{
			e.ContinueRunning = !_cancelTokenSource.IsCancellationRequested;
		});
		IAppData appData2;
		if (!IsStudioLaunch)
		{
			IAppData appData = new RobloxPlayerData();
			appData2 = appData;
		}
		else
		{
			IAppData appData = new RobloxStudioData();
			appData2 = appData;
		}
		AppData = appData2;
		Deployment.BinaryType = AppData.BinaryType;
	}

	[DllImport("kernel32.dll")]
	private static extern bool SetProcessWorkingSetSize(nint procHandle, int min, int max);

	private void SetStatus(string message)
	{
		App.Logger.WriteLine("Bootstrapper::SetStatus", message);
		message = message.Replace("{product}", AppData.ProductName);
		if (Dialog != null)
		{
			Dialog.Message = message;
		}
	}

	private void UpdateProgressBar()
	{
		if (Dialog != null)
		{
			if (_totalDownloadedBytes <= 0 || _progressIncrement <= 0.0)
			{
				Dialog.ProgressValue = 0;
				Dialog.TaskbarProgressValue = 0.0;
				return;
			}
			int value = (int)Math.Floor(_progressIncrement * (double)_totalDownloadedBytes);
			value = Math.Clamp(value, 0, 10000);
			Dialog.ProgressValue = value;
			double value2 = _taskbarProgressIncrement * (double)_totalDownloadedBytes;
			value2 = Math.Clamp(value2, 0.0, _taskbarProgressMaximum);
			Dialog.TaskbarProgressValue = value2;
		}
	}

	private void HandleConnectionError(Exception exception)
	{
		if (exception == null)
		{
			App.Logger.WriteLine("Bootstrapper::HandleConnectionError", "HandleConnectionError called with null exception.");
			return;
		}
		if (exception is AggregateException ex)
		{
			exception = ex.InnerException ?? ex;
		}
		if (exception is HttpRequestException { StatusCode: var statusCode } && statusCode == HttpStatusCode.Forbidden)
		{
			App.Logger.WriteLine("Bootstrapper::HandleConnectionError", "Encountered 403 Forbidden — defaulting to 'production' channel and retrying.");
			try
			{
				Deployment.Channel = "production";
				_noConnection = false;
				App.Logger.WriteLine("Bootstrapper::HandleConnectionError", "Switched to Deployment.Channel='" + Deployment.Channel + "'");
				return;
			}
			catch (Exception value)
			{
				App.Logger.WriteLine("Bootstrapper::HandleConnectionError", $"Failed to set fallback channel: {value}");
				return;
			}
		}
		_noConnection = true;
		App.Logger.WriteLine("Bootstrapper::HandleConnectionError", "Connectivity check failed");
		App.Logger.WriteException("Bootstrapper::HandleConnectionError", exception);
		string text = Strings.Dialog_Connectivity_BadConnection ?? "Connection failed.";
		if (exception is HttpRequestException && exception.InnerException == null)
		{
			text = string.Format(Strings.Dialog_Connectivity_RobloxDown ?? "Roblox may be down. See {0}", "[status.roblox.com](https://status.roblox.com)");
		}
		text = ((!_mustUpgrade) ? (text + "\n\n" + (Strings.Dialog_Connectivity_RobloxUpgradeSkip ?? "You can skip the upgrade.")) : (text + "\n\n" + (Strings.Dialog_Connectivity_RobloxUpgradeNeeded ?? "Upgrade required.") + "\n\n" + (Strings.Dialog_Connectivity_TryAgainLater ?? "Try again later.")));
		string title = string.Format(Strings.Dialog_Connectivity_UnableToConnect ?? "Unable to connect to {0}", "Roblox");
		try
		{
			Frontend.ShowConnectivityDialog(title, text, _mustUpgrade ? MessageBoxImage.Hand : MessageBoxImage.Exclamation, exception);
		}
		catch (Exception value2)
		{
			App.Logger.WriteLine("Bootstrapper::HandleConnectionError", $"Failed to show connectivity dialog: {value2}");
		}
		if (_mustUpgrade)
		{
			App.Terminate(ErrorCode.ERROR_CANCELLED);
		}
	}

	public async Task Run()
	{
		App.Logger.WriteLine("Bootstrapper::Run", "Running bootstrapper");
		if (Dialog != null)
		{
			Dialog.CancelEnabled = true;
		}
		SetStatus(Strings.Bootstrapper_Status_Connecting);
		Exception ex = await Deployment.InitializeConnectivity();
		App.Logger.WriteLine("Bootstrapper::Run", "Connectivity check finished");
		if (ex != null)
		{
			HandleConnectionError(ex);
		}
		if (App.Settings.Prop.CheckForUpdates && !App.LaunchSettings.UpgradeFlag.Active)
		{
			string text = await GithubUpdater.GetLatestVersionTagAsync();
			if (!string.IsNullOrEmpty(text))
			{
				App.Logger.WriteLine("Bootstrapper::Run", "Latest GitHub release tag: " + text);
				string text2 = text.TrimStart('v', 'V');
				string text3 = (App.Version = (string.IsNullOrWhiteSpace(AppData.State.VersionGuid) ? "0.0.0" : AppData.State.VersionGuid.Trim()));
				if (IsNewerVersion(text3, text2))
				{
					App.Logger.WriteLine("Bootstrapper::Run", "New version detected! Local: " + text3 + ", Remote: " + text2);
					SetStatus("Updating to v" + text2 + "...");
					if (await GithubUpdater.DownloadAndInstallUpdate(text))
					{
						App.Logger.WriteLine("Bootstrapper::Run", "Update installed successfully — restarting Voidstrap...");
						RestartApplication();
						return;
					}
					App.Logger.WriteLine("Bootstrapper::Run", "Update failed — continuing without updating.");
				}
				else
				{
					App.Logger.WriteLine("Bootstrapper::Run", "Already up to date.");
				}
			}
		}
		bool mutexExists = false;
		try
		{
			using (Mutex.OpenExisting("Voidstrap-Bootstrapper"))
			{
				App.Logger.WriteLine("Bootstrapper::Run", "Voidstrap-Bootstrapper mutex exists, waiting...");
				SetStatus(Strings.Bootstrapper_Status_WaitingOtherInstances);
				mutexExists = true;
			}
		}
		catch (WaitHandleCannotBeOpenedException)
		{
		}
		catch (Exception value)
		{
			App.Logger.WriteLine("Bootstrapper::Run", $"Unexpected error checking mutex: {value}");
		}
		await using AsyncMutex mutex = new AsyncMutex(initiallyOwned: false, "Voidstrap-Bootstrapper");
		await mutex.AcquireAsync(_cancelTokenSource.Token);
		_mutex = mutex;
		if (mutexExists)
		{
			App.Settings.Load();
			App.State.Load();
		}
		if (!_noConnection)
		{
			try
			{
				await GetLatestVersionInfo();
			}
			catch (Exception exception)
			{
				HandleConnectionError(exception);
			}
		}
		if (!_noConnection)
		{
			if (AppData.State.VersionGuid != _latestVersionGuid || _mustUpgrade)
			{
				await UpgradeRoblox();
			}
			if (_cancelTokenSource.IsCancellationRequested)
			{
				return;
			}
			await ApplyModifications();
		}
		if (IsStudioLaunch)
		{
			WindowsRegistry.RegisterStudio();
		}
		else
		{
			WindowsRegistry.RegisterPlayer();
		}
		await mutex.ReleaseAsync();
		if (!App.LaunchSettings.NoLaunchFlag.Active && !_cancelTokenSource.IsCancellationRequested)
		{
			await StartRoblox();
		}
		Dialog?.CloseBootstrapper();
	}

	private void RestartApplication()
	{
		try
		{
			string processPath = Environment.ProcessPath;
			Process.Start(new ProcessStartInfo
			{
				FileName = processPath,
				UseShellExecute = true
			});
			Environment.Exit(0);
		}
		catch (Exception value)
		{
			App.Logger.WriteLine("Bootstrapper::Restart", $"Failed to restart: {value}");
		}
	}

	private static bool IsNewerVersion(string _, string latestVersion)
	{
		if (!App.Settings.Prop.CheckForUpdates)
		{
			return false;
		}
		string text = Assembly.GetExecutingAssembly().GetName().Version.ToString();
		Console.WriteLine("Current app version: " + text);
		latestVersion = latestVersion.TrimStart('v', 'V');
		App.Logger.WriteLine("IsNewerVersion", $"Local: '{text}', GitHub tag: '{latestVersion}'");
		if (Version.TryParse(text, out Version result) && Version.TryParse(latestVersion, out Version result2))
		{
			App.Logger.WriteLine("IsNewerVersion", $"Parsed Local: {result}, Latest: {result2}");
			return result2 > result;
		}
		return string.Compare(latestVersion, text, StringComparison.OrdinalIgnoreCase) > 0;
	}

	private async Task GetLatestVersionInfo()
	{
		App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", "Initializing GetLatestVersionInfo...");
		try
		{
			App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", "Fetching client version info for channel: " + Deployment.Channel);
			ClientVersion clientVersion;
			try
			{
				clientVersion = await Deployment.GetInfo(Deployment.Channel);
			}
			catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
			{
				App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", "403 on " + Deployment.Channel + " — switching to default channel.");
				Deployment.Channel = "production";
				clientVersion = await Deployment.GetInfo(Deployment.Channel);
			}
			catch (Exception value)
			{
				App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", $"Error fetching client version: {value}");
				App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", "Falling back to default channel.");
				Deployment.Channel = "production";
				clientVersion = await Deployment.GetInfo(Deployment.Channel);
			}
			_latestVersionGuid = clientVersion.VersionGuid;
			_latestVersionDirectory = Path.Combine(Paths.Versions, _latestVersionGuid);
			string text = "https://setup.rbxcdn.com/" + _latestVersionGuid + "-rbxPkgManifest.txt";
			App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", "Downloading manifest from " + text);
			try
			{
				_versionPackageManifest = new PackageManifest(await App.HttpClient.GetStringAsync(text));
				App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", $"Manifest successfully downloaded with {_versionPackageManifest.Count} entries.");
			}
			catch (HttpRequestException ex2)
			{
				App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", $"Failed to download manifest: {ex2.StatusCode} — falling back to production manifest.");
				try
				{
					Deployment.Channel = "production";
					string text2 = "https://setup.rbxcdn.com/" + _latestVersionGuid + "-rbxPkgManifest.txt";
					App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", "Retrying manifest from " + text2);
					_versionPackageManifest = new PackageManifest(await App.HttpClient.GetStringAsync(text2));
					App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", $"Fallback manifest downloaded with {_versionPackageManifest.Count} entries.");
				}
				catch (Exception value2)
				{
					App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", $"Fallback manifest failed: {value2}");
					_versionPackageManifest = new PackageManifest("");
				}
			}
		}
		catch (Exception value3)
		{
			App.Logger.WriteLine("Bootstrapper::GetLatestVersionInfo", $"Critical failure in GetLatestVersionInfo: {value3}");
			_versionPackageManifest = new PackageManifest("");
		}
	}

	private void StartMemoryAndProcessOptimizer()
	{
		_gcTimer = new System.Threading.Timer(delegate
		{
			try
			{
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GC.Collect();
				App.Logger.WriteLine("MemoryCleaner", $"GC ran at {DateTime.Now}");
			}
			catch (Exception value)
			{
				App.Logger.WriteLine("MemoryCleaner", $"Error during GC: {value}");
			}
		}, null, TimeSpan.Zero, TimeSpan.FromSeconds(3.0));
		_processOptimizerTimer = new System.Threading.Timer(delegate
		{
			try
			{
				if (_robloxProcess != null && !_robloxProcess.HasExited)
				{
					_robloxProcess.PriorityClass = ProcessPriorityClass.BelowNormal;
					SetProcessWorkingSetSize(_robloxProcess.Handle, -1, -1);
					_robloxProcess.Refresh();
					App.Logger.WriteLine("ProcessOptimizer", $"Optimized Roblox PID {_robloxProcess.Id} at {DateTime.Now}");
				}
			}
			catch (Exception value)
			{
				App.Logger.WriteLine("ProcessOptimizer", $"Error optimizing Roblox: {value}");
			}
		}, null, TimeSpan.FromSeconds(3.0), TimeSpan.FromSeconds(3.0));
	}

	private void StopMemoryAndProcessOptimizer()
	{
		_gcTimer?.Dispose();
		_gcTimer = null;
		_processOptimizerTimer?.Dispose();
		_processOptimizerTimer = null;
	}

	private async Task StartRoblox(CancellationToken ct = default(CancellationToken))
	{
		SetStatus(Strings.Bootstrapper_Status_Starting);
		try
		{
			StartMemoryAndProcessOptimizer();
			if (_launchMode == LaunchMode.Player && (App.Settings.Prop?.ForceRobloxLanguage ?? false))
			{
				Match match = Regex.Match(_launchCommandLine ?? string.Empty, "gameLocale:([a-zA-Z_-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
				if (match.Success && match.Groups.Count > 1)
				{
					string value = match.Groups[1].Value;
					_launchCommandLine = Regex.Replace(_launchCommandLine ?? string.Empty, "robloxLocale:[a-zA-Z_-]+", "robloxLocale:" + value, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
				}
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo
			{
				FileName = AppData.ExecutablePath,
				Arguments = (_launchCommandLine ?? string.Empty),
				WorkingDirectory = AppData.Directory,
				UseShellExecute = false
			};
			if (_launchMode == LaunchMode.Player && ShouldRunAsAdmin())
			{
				processStartInfo.Verb = "runas";
				processStartInfo.UseShellExecute = true;
			}
			if (_launchMode == LaunchMode.StudioAuth)
			{
				Process.Start(processStartInfo);
				return;
			}
			string path = Path.Combine(Paths.LocalAppData, "Roblox");
			string rbxLogDir = Path.Combine(path, "logs");
			Directory.CreateDirectory(rbxLogDir);
			AutoResetEvent logCreatedEvent = new AutoResetEvent(initialState: false);
			try
			{
				CancellationTokenSource ctsWatcher = CancellationTokenSource.CreateLinkedTokenSource(ct);
				try
				{
					string logFileName = null;
					using FileSystemWatcher logWatcher = new FileSystemWatcher(rbxLogDir, "*.log")
					{
						NotifyFilter = (NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime),
						IncludeSubdirectories = false,
						EnableRaisingEvents = true
					};
					FileSystemEventHandler onCreated = delegate(object _, FileSystemEventArgs e)
					{
						Task.Run(async delegate
						{
							for (int i = 0; i < 10; i++)
							{
								try
								{
									if (File.Exists(e.FullPath))
									{
										logFileName = e.FullPath;
										logCreatedEvent.Set();
										break;
									}
								}
								catch
								{
								}
								await Task.Delay(100, ctsWatcher.Token).ConfigureAwait(continueOnCapturedContext: false);
							}
						}, ctsWatcher.Token);
					};
					RenamedEventHandler onRenamed = delegate(object _, RenamedEventArgs e)
					{
						if (Path.GetExtension(e.FullPath).Equals(".log", StringComparison.OrdinalIgnoreCase))
						{
							logFileName = e.FullPath;
							logCreatedEvent.Set();
						}
					};
					ErrorEventHandler onError = delegate(object _, ErrorEventArgs err)
					{
						App.Logger.WriteLine("Bootstrapper::StartRoblox", "Log watcher error: " + err.GetException().Message);
						logCreatedEvent.Set();
					};
					logWatcher.Created += onCreated;
					logWatcher.Renamed += onRenamed;
					logWatcher.Error += onError;
					try
					{
						_robloxProcess = Process.Start(processStartInfo) ?? throw new InvalidOperationException("Failed to start Roblox process. Please retry.");
						_appPid = _robloxProcess.Id;
						Task.Run(() => TryApplyPriorityAsync(_robloxProcess, "Bootstrapper::StartRoblox", ct), ct);
						try
						{
							_robloxProcess.WaitForInputIdle(1000);
						}
						catch
						{
						}
						if (App.Settings.Prop?.OptimizeRoblox ?? false)
						{
							ApplyRuntimeOptimizations(_robloxProcess);
							StartContinuousRobloxOptimization();
						}
						if (App.Settings.Prop?.OverClockGPU ?? false)
						{
							StartAggressiveGpuPerf("Bootstrapper::StartRoblox");
						}
						if (App.Settings.Prop?.IsBetterServersEnabled ?? false)
						{
							ApplyOptimizations(_robloxProcess);
						}
						if (App.Settings.Prop?.OverClockCPU ?? false)
						{
							ApplyOverclock(_robloxProcess);
						}
						if (App.Settings.Prop?.DX12Like ?? false)
						{
							RobloxDx12Optimizer.OptimizerOptions options = new RobloxDx12Optimizer.OptimizerOptions
							{
								EnableHighResTimer = true,
								HighResMillis = 1u,
								OverrideAffinity = true,
								AffinityMask = ulong.MaxValue,
								PriorityClass = ProcessPriorityClass.High,
								WorkingSetMinMB = 128,
								WorkingSetMaxMB = 2048,
								BoostThreads = true,
								ProbeVendorAndDx = true,
								SafeMode = false
							};
							RobloxDx12Optimizer.Start(2000, options);
						}
						if (App.Settings.Prop?.MultiAccount ?? false)
						{
							RobloxMemoryCleaner.CleanAllRobloxMemory();
						}
					}
					catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
					{
						return;
					}
					catch (Exception value2)
					{
						App.Logger.WriteLine("Bootstrapper::StartRoblox", $"Roblox start failed: {value2}");
						throw;
					}
					App.Logger.WriteLine("Bootstrapper::StartRoblox", $"Started Roblox (PID {_appPid}), waiting for log file");
					using (CancellationTokenSource delayCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
					{
						if (!(await Task.Run(() => logCreatedEvent.WaitOne(TimeSpan.FromSeconds(35.0)), delayCts.Token)) || string.IsNullOrEmpty(logFileName))
						{
							try
							{
								logFileName = Directory.EnumerateFiles(rbxLogDir, "*.log").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
							}
							catch (Exception ex2)
							{
								App.Logger.WriteLine("Bootstrapper::StartRoblox", "Log enumeration failed: " + ex2.Message);
							}
						}
					}
					logWatcher.EnableRaisingEvents = false;
					ctsWatcher.Cancel();
					logWatcher.Created -= onCreated;
					logWatcher.Renamed -= onRenamed;
					logWatcher.Error -= onError;
					if (string.IsNullOrEmpty(logFileName))
					{
						App.Logger.WriteLine("Bootstrapper::StartRoblox", "Unable to identify log file");
						Frontend.ShowPlayerErrorDialog();
						return;
					}
					App.Logger.WriteLine("Bootstrapper::StartRoblox", "Got log file as " + logFileName);
					_mutex?.ReleaseAsync();
					if (IsStudioLaunch)
					{
						return;
					}
					List<int> autoclosePids = new List<int>();
					IEnumerable<CustomIntegration> enumerable = App.Settings.Prop?.CustomIntegrations;
					foreach (CustomIntegration item in (enumerable ?? Enumerable.Empty<CustomIntegration>()).Where((CustomIntegration i) => !i.SpecifyGame))
					{
						try
						{
							if (string.IsNullOrWhiteSpace(item.Location) || !File.Exists(item.Location))
							{
								App.Logger.WriteLine("Bootstrapper::StartRoblox", $"Integration missing: '{item.Name}' ({item.Location})");
								continue;
							}
							App.Logger.WriteLine("Bootstrapper::StartRoblox", $"Launching integration '{item.Name}' ({item.Location})");
							Process process = Process.Start(new ProcessStartInfo
							{
								FileName = item.Location,
								Arguments = (item.LaunchArgs ?? string.Empty).Replace("\r\n", " "),
								WorkingDirectory = Path.GetDirectoryName(item.Location),
								UseShellExecute = true
							});
							if (process != null && item.AutoClose)
							{
								autoclosePids.Add(process.Id);
							}
						}
						catch (Exception ex3)
						{
							App.Logger.WriteLine("Bootstrapper::StartRoblox", "Failed to launch '" + item.Name + "': " + ex3.Message);
						}
					}
					if (App.Settings.Prop.DisableCrash)
					{
						await Task.Delay(800, ct).ConfigureAwait(continueOnCapturedContext: false);
						try
						{
							Process[] processesByName = Process.GetProcessesByName("RobloxCrashHandler");
							if (processesByName.Length == 0)
							{
								App.Logger.WriteLine("Bootstrapper::StartRoblox", "No CrashHandler processes found — nothing to disable.");
							}
							Process[] array = processesByName;
							foreach (Process process2 in array)
							{
								try
								{
									if (process2.HasExited)
									{
										continue;
									}
									App.Logger.WriteLine("Bootstrapper::StartRoblox", $"Disabling RobloxCrashHandler PID={process2.Id}, Path={process2.MainModule?.FileName}");
									try
									{
										process2.CloseMainWindow();
										if (process2.WaitForExit(1000))
										{
											App.Logger.WriteLine("Bootstrapper::StartRoblox", $"CrashHandler {process2.Id} closed gracefully.");
											continue;
										}
									}
									catch
									{
									}
									try
									{
										process2.Kill(entireProcessTree: true);
										process2.WaitForExit(2000);
										App.Logger.WriteLine("Bootstrapper::StartRoblox", $"CrashHandler {process2.Id} terminated.");
									}
									catch (Win32Exception ex4)
									{
										App.Logger.WriteLine("Bootstrapper::StartRoblox", $"Access denied killing CrashHandler {process2.Id}: {ex4.Message}");
									}
									catch (InvalidOperationException)
									{
									}
									catch (Exception ex6)
									{
										App.Logger.WriteLine("Bootstrapper::StartRoblox", $"Unexpected kill error for CrashHandler {process2.Id}: {ex6.Message}");
									}
								}
								finally
								{
									try
									{
										process2.Dispose();
									}
									catch
									{
									}
								}
							}
						}
						catch (Exception ex7)
						{
							App.Logger.WriteLine("Bootstrapper::StartRoblox", "CrashHandler disable routine failed: " + ex7.Message);
						}
					}
					if ((App.Settings?.Prop.EnableActivityTracking ?? false) || (App.LaunchSettings.TestModeFlag?.Active ?? false) || autoclosePids.Any())
					{
						using InterProcessLock interProcessLock = new InterProcessLock("Watcher", TimeSpan.FromSeconds(5.0));
						WatcherData value3 = new WatcherData
						{
							ProcessId = _appPid,
							LogFile = logFileName,
							AutoclosePids = autoclosePids
						};
						string value4 = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value3)));
						StringBuilder stringBuilder = new StringBuilder().Append("-watcher \"").Append(value4).Append('"');
						if (App.LaunchSettings.TestModeFlag?.Active ?? false)
						{
							stringBuilder.Append(" -testmode");
						}
						if (interProcessLock.IsAcquired)
						{
							Process.Start(Paths.Process, stringBuilder.ToString());
						}
					}
					await Task.Delay(2500, ct).ConfigureAwait(continueOnCapturedContext: false);
					if (_robloxProcess == null)
					{
						return;
					}
					_robloxProcess.EnableRaisingEvents = true;
					_robloxProcess.Exited += delegate
					{
						try
						{
							StopContinuousRobloxOptimization();
						}
						catch
						{
						}
					};
				}
				finally
				{
					if (ctsWatcher != null)
					{
						((IDisposable)ctsWatcher).Dispose();
					}
				}
			}
			finally
			{
				if (logCreatedEvent != null)
				{
					((IDisposable)logCreatedEvent).Dispose();
				}
			}
		}
		catch (Exception value5)
		{
			App.Logger.WriteLine("Bootstrapper::StartRoblox", $"Unexpected error in StartRoblox: {value5}");
			Frontend.ShowPlayerErrorDialog();
		}
		finally
		{
			try
			{
				StopMemoryAndProcessOptimizer();
			}
			catch
			{
			}
		}
	}

	private static async Task TryApplyPriorityAsync(Process proc, string logIdent, CancellationToken ct)
	{
		try
		{
			await Task.Delay(1000, ct).ConfigureAwait(continueOnCapturedContext: false);
			proc.Refresh();
			if (proc.HasExited)
			{
				App.Logger.WriteLine(logIdent, "Roblox exited before priority could be set.");
				return;
			}
			string text = App.Settings.Prop?.PriorityLimit ?? "Normal";
			ProcessPriorityClass priorityClass = text switch
			{
				"Realtime" => ProcessPriorityClass.RealTime, 
				"High" => ProcessPriorityClass.High, 
				"Above Normal" => ProcessPriorityClass.AboveNormal, 
				"Below Normal" => ProcessPriorityClass.BelowNormal, 
				"Low" => ProcessPriorityClass.Idle, 
				_ => ProcessPriorityClass.Normal, 
			};
			try
			{
				proc.PriorityClass = priorityClass;
				App.Logger.WriteLine(logIdent, "Applied Roblox CPU priority: " + text);
			}
			catch (Win32Exception ex)
			{
				App.Logger.WriteLine(logIdent, "Access denied while setting " + text + " priority: " + ex.Message);
			}
			catch (InvalidOperationException ex2)
			{
				App.Logger.WriteLine(logIdent, "Roblox process invalid: " + ex2.Message);
			}
			catch (Exception ex3)
			{
				App.Logger.WriteLine(logIdent, "Failed to set Roblox process priority: " + ex3.Message);
			}
		}
		catch (Exception value)
		{
			App.Logger.WriteLine(logIdent, $"Priority worker crashed: {value}");
		}
	}

	private void StartAggressiveGpuPerf(string logIdent)
	{
		try
		{
			_gpuPerfManager = new AggressivePerformanceManager
			{
				MonitorInterval = TimeSpan.FromSeconds(2.0),
				CpuThresholdPercent = 40,
				GpuThresholdPercent = 50,
				MinModeHoldTime = TimeSpan.FromSeconds(10.0),
				RaiseProcessPriority = true,
				SetAffinityToAllLogicalProcessors = true,
				IncreaseTimerResolution = true,
				UseGpuStress = true,
				GpuStressThreadsPerDispatch = 256,
				GpuStressWorkMultiplier = 16
			};
			_gpuPerfManager.OnLog += delegate(string msg)
			{
				App.Logger.WriteLine("AggressivePerf", msg);
			};
			_gpuPerfManager.OnModeChanged += delegate(bool isHigh)
			{
				App.Logger.WriteLine("AggressivePerf", "Performance mode: " + (isHigh ? "High" : "Balanced"));
			};
			_gpuPerfManager.Start();
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine(logIdent, "GPU perf manager failed to start: " + ex.Message);
		}
	}

	public void ApplyOverclock(Process targetProcess)
	{
		if (targetProcess == null || targetProcess.HasExited)
		{
			return;
		}
		try
		{
			targetProcess.PriorityClass = ProcessPriorityClass.High;
			targetProcess.PriorityBoostEnabled = true;
			TrySetRealtimePriority(targetProcess);
			PinThreadsToCores(targetProcess);
			_running = true;
			_monitorThread = new Thread((ThreadStart)delegate
			{
				CpuLoadBalancer(targetProcess);
			})
			{
				IsBackground = true
			};
			_monitorThread.Start();
		}
		catch (Exception)
		{
		}
	}

	private void TrySetRealtimePriority(Process process)
	{
		try
		{
			process.PriorityClass = ProcessPriorityClass.RealTime;
		}
		catch
		{
			process.PriorityClass = ProcessPriorityClass.High;
		}
	}

	private void PinThreadsToCores(Process process)
	{
		int processorCount = Environment.ProcessorCount;
		int num = 0;
		foreach (ProcessThread item in process.Threads.Cast<ProcessThread>())
		{
			try
			{
				int num2 = 1 << num;
				item.ProcessorAffinity = num2;
				item.PriorityLevel = ThreadPriorityLevel.TimeCritical;
				num = (num + 1) % processorCount;
			}
			catch
			{
			}
		}
	}

	private void CpuLoadBalancer(Process process)
	{
		while (_running && !process.HasExited)
		{
			try
			{
				Thread.Sleep(100);
			}
			catch
			{
				break;
			}
		}
	}

	public void ApplyOptimizations(Process robloxProcess)
	{
		if (robloxProcess == null || robloxProcess.HasExited)
		{
			return;
		}
		if (!App.Settings.Prop.IsBetterServersEnabled)
		{
			RevertOptimizations(robloxProcess);
			return;
		}
		try
		{
			App.Logger.WriteLine("BetterServers", $"Applying optimizations for PID {robloxProcess.Id}");
			_originalPriority = robloxProcess.PriorityClass;
			_originalAffinity = robloxProcess.ProcessorAffinity;
			int num = Math.Min(Environment.ProcessorCount, 64);
			ulong num2 = 0uL;
			for (int i = 0; i < num; i++)
			{
				num2 |= (ulong)(1L << i);
			}
			robloxProcess.ProcessorAffinity = (nint)num2;
			robloxProcess.PriorityClass = ProcessPriorityClass.High;
			robloxProcess.MinWorkingSet = new IntPtr(134217728L);
			robloxProcess.MaxWorkingSet = new IntPtr(1073741824L);
			LowerBackgroundProcessesPriority();
			OptimizeNetworkForRoblox(robloxProcess);
			App.Logger.WriteLine("Servers", "Optimizations applied successfully.");
			robloxProcess.EnableRaisingEvents = true;
			robloxProcess.Exited += delegate
			{
				RevertOptimizations(robloxProcess);
			};
			Task.Run(delegate
			{
				MonitorRoblox(robloxProcess);
			});
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine("Servers", "Failed to apply optimizations: " + ex.Message);
		}
	}

	private void MonitorRoblox(Process robloxProcess)
	{
		while (!robloxProcess.HasExited)
		{
			Thread.Sleep(3000);
			if (!App.Settings.Prop.IsBetterServersEnabled)
			{
				RevertOptimizations(robloxProcess);
				break;
			}
			try
			{
				int num = Math.Min(Environment.ProcessorCount, 64);
				ulong num2 = 0uL;
				for (int i = 0; i < num; i++)
				{
					num2 |= (ulong)(1L << i);
				}
				robloxProcess.ProcessorAffinity = (nint)num2;
				robloxProcess.PriorityClass = ProcessPriorityClass.High;
				robloxProcess.MinWorkingSet = new IntPtr(134217728L);
				robloxProcess.MaxWorkingSet = new IntPtr(1073741824L);
				OptimizeNetworkForRoblox(robloxProcess);
			}
			catch
			{
			}
		}
	}

	public void RevertOptimizations(Process robloxProcess)
	{
		if (robloxProcess == null || robloxProcess.HasExited)
		{
			return;
		}
		try
		{
			App.Logger.WriteLine("Servers", $"Reverting optimizations for PID {robloxProcess.Id}");
			robloxProcess.ProcessorAffinity = _originalAffinity;
			robloxProcess.PriorityClass = _originalPriority;
			robloxProcess.MinWorkingSet = IntPtr.Zero;
			robloxProcess.MaxWorkingSet = IntPtr.Zero;
			RevertNetworkSettings(robloxProcess);
			App.Logger.WriteLine("Servers", "All optimizations reverted.");
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine("Servers", "Failed to revert optimizations: " + ex.Message);
		}
	}

	private void OptimizeNetworkForRoblox(Process robloxProcess)
	{
		try
		{
			Socket[] robloxSockets = GetRobloxSockets(robloxProcess);
			Socket[] array = robloxSockets;
			foreach (Socket socket in array)
			{
				try
				{
					socket.NoDelay = true;
					socket.SendBufferSize = 65536;
					socket.ReceiveBufferSize = 65536;
				}
				catch
				{
				}
			}
			App.Logger.WriteLine("Servers", $"Optimized {robloxSockets.Length} network connections for Roblox.");
		}
		catch
		{
		}
	}

	private void RevertNetworkSettings(Process robloxProcess)
	{
		try
		{
			Socket[] robloxSockets = GetRobloxSockets(robloxProcess);
			foreach (Socket socket in robloxSockets)
			{
				try
				{
					socket.NoDelay = false;
					socket.SendBufferSize = 8192;
					socket.ReceiveBufferSize = 8192;
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
	}

	private Socket[] GetRobloxSockets(Process robloxProcess)
	{
		try
		{
			return (from c in TcpHelper.GetTcpConnections()
				where c.pid == robloxProcess.Id
				select new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)).ToArray();
		}
		catch
		{
			return Array.Empty<Socket>();
		}
	}

	private void LowerBackgroundProcessesPriority()
	{
		foreach (Process item in from p in Process.GetProcesses()
			where p.Id != Process.GetCurrentProcess().Id && p.ProcessName != "RobloxPlayerBeta"
			select p)
		{
			try
			{
				if (item.PriorityClass > ProcessPriorityClass.Normal)
				{
					item.PriorityClass = ProcessPriorityClass.Normal;
				}
			}
			catch
			{
			}
		}
	}

	private void ApplyRuntimeOptimizations(Process process)
	{
		App.Logger.WriteLine("Optimizer", $"Applying extreme max optimizations to {process.ProcessName} (PID {process.Id})");
		int logicalCores = Environment.ProcessorCount;
		long affinityMask = ((logicalCores >= 64) ? (-1) : ((1L << logicalCores) - 1));
		SafeAction(delegate
		{
			process.ProcessorAffinity = (nint)affinityMask;
		}, "set CPU affinity");
		process.PriorityClass = ((logicalCores >= 4) ? ProcessPriorityClass.RealTime : ProcessPriorityClass.High);
		ulong totalPhysicalMemory = new ComputerInfo().TotalPhysicalMemory;
		long num = ((totalPhysicalMemory > 68719476736L) ? 34359738368L : ((totalPhysicalMemory > 34359738368L) ? 17179869184L : ((totalPhysicalMemory > 17179869184L) ? 8589934592L : ((totalPhysicalMemory <= 8589934592L) ? 2147483648u : 4294967296L))));
		long maxWorkingSet = num;
		SafeAction(delegate
		{
			process.MaxWorkingSet = new IntPtr(Math.Min(maxWorkingSet, IntPtr.MaxValue));
			process.MinWorkingSet = new IntPtr(52428800);
		}, "set working set");
		SafeAction(delegate
		{
			using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController");
			foreach (ManagementBaseObject item in managementObjectSearcher.Get())
			{
				string value = item["Name"]?.ToString() ?? "Unknown GPU";
				ulong num2 = (ulong)(item["AdapterRAM"] ?? ((object)0));
				App.Logger.WriteLine("Optimizer", $"Detected GPU: {value}, VRAM: {num2 / 1048576} MB");
			}
		}, "read GPU info");
		SafeAction(delegate
		{
			int num2 = logicalCores * 6;
			App.Logger.WriteLine("Optimizer", $"Spawning {num2} worker threads for extreme max CPU utilization.");
			for (int i = 0; i < num2; i++)
			{
				Thread thread = new Thread((ThreadStart)delegate
				{
					Random random = new Random();
					while (!process.HasExited)
					{
						Math.Sqrt(random.NextDouble());
						Math.Sqrt(random.NextDouble());
						double cpuUsage = GetCpuUsage(process);
						if (cpuUsage > 90.0)
						{
							Thread.Sleep(1);
						}
						else if (cpuUsage < 50.0)
						{
							Thread.SpinWait(100);
						}
					}
				});
				thread.IsBackground = true;
				thread.Priority = ThreadPriority.Highest;
				thread.Start();
			}
		}, "spawn extreme worker threads");
		App.Logger.WriteLine("Optimizer", "Extreme max optimization complete for " + process.ProcessName + ".");
		static void SafeAction(Action action, string description)
		{
			try
			{
				action();
			}
			catch (Exception ex)
			{
				App.Logger.WriteLine("Optimizer", "Failed to " + description + ": " + ex.Message);
			}
		}
	}

	private double GetCpuUsage(Process process)
	{
		try
		{
			DateTime utcNow = DateTime.UtcNow;
			TimeSpan totalProcessorTime = process.TotalProcessorTime;
			Thread.Sleep(50);
			DateTime utcNow2 = DateTime.UtcNow;
			double totalMilliseconds = (process.TotalProcessorTime - totalProcessorTime).TotalMilliseconds;
			double totalMilliseconds2 = (utcNow2 - utcNow).TotalMilliseconds;
			int processorCount = Environment.ProcessorCount;
			return totalMilliseconds / (totalMilliseconds2 * (double)processorCount) * 100.0;
		}
		catch
		{
			return 0.0;
		}
	}

	private void StartContinuousRobloxOptimization()
	{
		_optimizationCts?.Cancel();
		_optimizationCts = new CancellationTokenSource();
		Task.Run(() => ContinuousRobloxOptimizationLoop(_optimizationCts.Token));
	}

	private async Task ContinuousRobloxOptimizationLoop(CancellationToken token)
	{
		string[] processNames = new string[3] { "Roblox", "RobloxPlayerBeta", "Roblox Game Client" };
		HashSet<int> optimizedProcesses = new HashSet<int>();
		Dictionary<int, PerformanceCounter> cpuCounters = new Dictionary<int, PerformanceCounter>();
		while (!token.IsCancellationRequested)
		{
			try
			{
				List<Process> robloxProcesses = (from p in processNames.SelectMany((string name) => Process.GetProcessesByName(name))
					where !p.HasExited
					group p by p.Id into g
					select g.First()).ToList();
				if (robloxProcesses.Count == 0)
				{
					await Task.Delay(5000, token);
					continue;
				}
				foreach (Process process in robloxProcesses)
				{
					try
					{
						if (!optimizedProcesses.Contains(process.Id))
						{
							ApplyRuntimeOptimizations(process);
							optimizedProcesses.Add(process.Id);
							App.Logger.WriteLine("Optimizer", $"Optimizations applied to {process.ProcessName} (PID {process.Id}) at {DateTime.Now:T}");
						}
						await MonitorProcessPerformance(process, cpuCounters);
					}
					catch (Exception ex)
					{
						App.Logger.WriteLine("Optimizer", $"[Error] {process.ProcessName} (PID {process.Id}): {ex.Message}");
					}
				}
				optimizedProcesses.RemoveWhere((int pid) => robloxProcesses.All((Process p) => p.Id != pid));
				foreach (int item in cpuCounters.Keys.Except(robloxProcesses.Select((Process p) => p.Id)).ToList())
				{
					cpuCounters[item].Dispose();
					cpuCounters.Remove(item);
				}
				await Task.Delay(2000, token);
			}
			catch (TaskCanceledException)
			{
				break;
			}
			catch (Exception ex3)
			{
				App.Logger.WriteLine("Optimizer", $"[Loop Error] {ex3.Message} @ {DateTime.Now:T}");
			}
		}
		App.Logger.WriteLine("Optimizer", "Continuous Roblox optimization stopped.");
	}

	private async Task MonitorProcessPerformance(Process process, Dictionary<int, PerformanceCounter> cpuCounters)
	{
		try
		{
			process.Refresh();
			if (!cpuCounters.ContainsKey(process.Id))
			{
				PerformanceCounter performanceCounter = new PerformanceCounter("Process", "% Processor Time", process.ProcessName, readOnly: true);
				performanceCounter.NextValue();
				cpuCounters[process.Id] = performanceCounter;
			}
			await Task.Delay(300);
			float num = cpuCounters[process.Id].NextValue() / (float)Environment.ProcessorCount;
			if (num > CpuHighThreshold)
			{
				process.PriorityClass = ProcessPriorityClass.AboveNormal;
			}
			else if (num < CpuLowThreshold)
			{
				process.PriorityClass = ProcessPriorityClass.High;
			}
			ulong totalPhysicalMemory = new ComputerInfo().TotalPhysicalMemory;
			long workingSet = process.WorkingSet64;
			if ((float)workingSet > (float)totalPhysicalMemory * MemoryHighThreshold)
			{
				try
				{
					process.MinWorkingSet = MinWorkingSetMB * 1024 * 1024;
					process.MaxWorkingSet = (nint)Math.Min(workingSet, IntPtr.MaxValue);
				}
				catch
				{
				}
			}
			try
			{
				process.PriorityBoostEnabled = true;
				NativeMethods.SetProcessPriority(process.Handle, NativeMethods.PriorityClass.PROCESS_MODE_BACKGROUND_END);
			}
			catch
			{
			}
			try
			{
				using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher("SELECT CurrentUsage FROM Win32_VideoController");
				foreach (ManagementBaseObject item in managementObjectSearcher.Get())
				{
					if ((uint)(item["CurrentUsage"] ?? ((object)0)) > 85)
					{
						process.PriorityClass = ProcessPriorityClass.AboveNormal;
					}
				}
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine("Optimizer", $"[Monitor Error] {process.ProcessName} (PID {process.Id}): {ex.Message}");
		}
	}

	private void StopContinuousRobloxOptimization()
	{
		_optimizationCts?.Cancel();
		_optimizationCts = null;
	}

	private bool ShouldRunAsAdmin()
	{
		foreach (RegistryKey root in WindowsRegistry.Roots)
		{
			using RegistryKey registryKey = root.OpenSubKey("SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\AppCompatFlags\\Layers");
			if (registryKey != null)
			{
				string text = (string)registryKey.GetValue(AppData.ExecutablePath);
				if (text != null && text.Contains("RUNASADMIN", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
		}
		return false;
	}

	public void Cancel()
	{
		if (_cancelTokenSource.IsCancellationRequested)
		{
			return;
		}
		App.Logger.WriteLine("Bootstrapper::Cancel", "Cancelling launch...");
		_cancelTokenSource.Cancel();
		if (Dialog != null)
		{
			Dialog.CancelEnabled = false;
		}
		if (_isInstalling)
		{
			try
			{
				if (Directory.Exists(_latestVersionDirectory))
				{
					Directory.Delete(_latestVersionDirectory, recursive: true);
				}
			}
			catch (Exception ex)
			{
				App.Logger.WriteLine("Bootstrapper::Cancel", "Could not fully clean up installation!");
				App.Logger.WriteException("Bootstrapper::Cancel", ex);
			}
		}
		else if (_appPid != 0)
		{
			try
			{
				using Process process = Process.GetProcessById(_appPid);
				process.Kill();
			}
			catch (Exception)
			{
			}
		}
		Dialog?.CloseBootstrapper();
		App.SoftTerminate(ErrorCode.ERROR_CANCELLED);
	}

	private async Task<bool> CheckForUpdates()
	{
		if (Process.GetProcessesByName("Voidstrap").Length > 1)
		{
			App.Logger.WriteLine("Bootstrapper::CheckForUpdates", "More than one Voidstrap instance running, aborting update check");
			return false;
		}
		App.Logger.WriteLine("Bootstrapper::CheckForUpdates", "Checking for updates...");
		GithubRelease githubRelease = await App.GetLatestRelease();
		if (githubRelease == null)
		{
			App.Logger.WriteLine("Bootstrapper::CheckForUpdates", "Failed to fetch release information.");
			return false;
		}
		string versionStr = App.Version.TrimStart('V', 'v');
		string versionStr2 = githubRelease.TagName.TrimStart('V', 'v');
		VersionComparison versionComparison = Utilities.CompareVersions(versionStr, versionStr2);
		if (App.IsProductionBuild && (versionComparison == VersionComparison.Equal || versionComparison == VersionComparison.GreaterThan))
		{
			App.Logger.WriteLine("Bootstrapper::CheckForUpdates", "No updates found. Current version is up-to-date.");
			return false;
		}
		if (Dialog != null)
		{
			Dialog.CancelEnabled = false;
		}
		string version = githubRelease.TagName;
		SetStatus(Strings.Bootstrapper_Status_UpgradingVoidstrap);
		try
		{
			GithubReleaseAsset githubReleaseAsset = githubRelease.Assets?.FirstOrDefault();
			if (githubReleaseAsset == null)
			{
				App.Logger.WriteLine("Bootstrapper::CheckForUpdates", "No assets found in the release information.");
				return false;
			}
			string downloadLocation = Path.Combine(Paths.TempUpdates, githubReleaseAsset.Name);
			Directory.CreateDirectory(Paths.TempUpdates);
			App.Logger.WriteLine("Bootstrapper::CheckForUpdates", "Downloading " + githubRelease.TagName + "...");
			if (!File.Exists(downloadLocation))
			{
				HttpResponseMessage httpResponseMessage = await App.HttpClient.GetAsync(githubReleaseAsset.BrowserDownloadUrl);
				if (!httpResponseMessage.IsSuccessStatusCode)
				{
					App.Logger.WriteLine("Bootstrapper::CheckForUpdates", $"Failed to download update: {httpResponseMessage.StatusCode}");
					return false;
				}
				await using FileStream fileStream = new FileStream(downloadLocation, FileMode.Create, FileAccess.Write);
				await httpResponseMessage.Content.CopyToAsync(fileStream);
			}
			App.Logger.WriteLine("Bootstrapper::CheckForUpdates", "Starting " + version + "...");
			ProcessStartInfo processStartInfo = new ProcessStartInfo
			{
				FileName = downloadLocation
			};
			processStartInfo.ArgumentList.Add("-upgrade");
			string[] args = App.LaunchSettings.Args;
			foreach (string item in args)
			{
				processStartInfo.ArgumentList.Add(item);
			}
			if (_launchMode == LaunchMode.Player && !processStartInfo.ArgumentList.Contains("-player"))
			{
				processStartInfo.ArgumentList.Add("-player");
			}
			else if (_launchMode == LaunchMode.Studio && !processStartInfo.ArgumentList.Contains("-studio"))
			{
				processStartInfo.ArgumentList.Add("-studio");
			}
			App.Settings.Save();
			new InterProcessLock("AutoUpdater");
			Process.Start(processStartInfo);
			return true;
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine("Bootstrapper::CheckForUpdates", "An exception occurred when running the auto-updater");
			App.Logger.WriteException("Bootstrapper::CheckForUpdates", ex);
			Frontend.ShowMessageBox(string.Format(Strings.Bootstrapper_AutoUpdateFailed, version), MessageBoxImage.Asterisk);
			Utilities.ShellExecute("https://github.com/voidstrap/Voidstrap/releases");
		}
		return false;
	}

	private void MigrateCompatibilityFlags()
	{
		string text = Path.Combine(Paths.Versions, AppData.State.VersionGuid, AppData.ExecutableName);
		string text2 = Path.Combine(_latestVersionDirectory, AppData.ExecutableName);
		using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\AppCompatFlags\\Layers");
		if (registryKey.GetValue(text) is string value)
		{
			App.Logger.WriteLine("Bootstrapper::MigrateCompatibilityFlags", $"Migrating app compatibility flags from {text} to {text2}...");
			registryKey.SetValueSafe(text2, value);
			registryKey.DeleteValueSafe(text);
		}
	}

	private static void KillRobloxPlayers()
	{
		List<Process> list = new List<Process>();
		list.AddRange(Process.GetProcessesByName("RobloxPlayerBeta"));
		list.AddRange(Process.GetProcessesByName("RobloxCrashHandler"));
		foreach (Process item in list)
		{
			try
			{
				item.Kill();
			}
			catch (Exception ex)
			{
				App.Logger.WriteLine("Bootstrapper::KillRobloxPlayers", $"Failed to close process {item.Id}");
				App.Logger.WriteException("Bootstrapper::KillRobloxPlayers", ex);
			}
		}
	}

	private void CleanupVersionsFolder()
	{
		try
		{
			string[] directories = Directory.GetDirectories(Paths.Versions);
			foreach (string text in directories)
			{
				string fileName = Path.GetFileName(text);
				if (fileName != App.State.Prop.Player.VersionGuid && fileName != App.State.Prop.Studio.VersionGuid)
				{
					try
					{
						Directory.Delete(text, recursive: true);
						App.Logger.WriteLine("Bootstrapper::CleanupVersionsFolder", "Deleted outdated version folder: " + text);
					}
					catch (Exception ex)
					{
						App.Logger.WriteLine("Bootstrapper::CleanupVersionsFolder", "Failed to delete " + text + ": " + ex.Message);
						App.Logger.WriteException("Bootstrapper::CleanupVersionsFolder", ex);
					}
				}
			}
		}
		catch (Exception ex2)
		{
			App.Logger.WriteLine("Bootstrapper::CleanupVersionsFolder", "Unexpected error during CleanupVersionsFolder.");
			App.Logger.WriteException("Bootstrapper::CleanupVersionsFolder", ex2);
		}
	}

	private async Task UpgradeRoblox()
	{
		if (!App.Settings.Prop.UpdateRoblox)
		{
			SetStatus(Strings.Bootstrapper_Status_CancelUpgrade);
			App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", "Upgrading disabled, cancelling the upgrade.");
			await Task.Delay(250);
			if (!Directory.Exists(_latestVersionDirectory))
			{
				Frontend.ShowMessageBox(Strings.Bootstrapper_Dialog_NoUpgradeWithoutClient, MessageBoxImage.Exclamation);
			}
			return;
		}
		SetStatus(string.IsNullOrEmpty(AppData.State.VersionGuid) ? Strings.Bootstrapper_Status_Installing : Strings.Bootstrapper_Status_Upgrading);
		Directory.CreateDirectory(Paths.Base);
		Directory.CreateDirectory(Paths.Downloads);
		Directory.CreateDirectory(Paths.Versions);
		List<string> cachedPackageHashes = Directory.GetFiles(Paths.Downloads).Select(Path.GetFileName).ToList();
		_isInstalling = true;
		if (!IsStudioLaunch)
		{
			await Task.Run((Action)KillRobloxPlayers);
		}
		if (Directory.Exists(_latestVersionDirectory))
		{
			try
			{
				Directory.Delete(_latestVersionDirectory, recursive: true);
			}
			catch (Exception ex)
			{
				App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", "Failed to delete latest version directory");
				App.Logger.WriteException("Bootstrapper::UpgradeRoblox", ex);
			}
		}
		Directory.CreateDirectory(_latestVersionDirectory);
		if (_versionPackageManifest == null || !_versionPackageManifest.Any())
		{
			App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", "Warning: _versionPackageManifest is null or empty. Skipping upgrade logic.");
			_isInstalling = false;
			return;
		}
		long num = ((IEnumerable<Package>)_versionPackageManifest).Sum((Func<Package, long>)((Package p) => p.PackedSize));
		long num2 = ((IEnumerable<Package>)_versionPackageManifest).Sum((Func<Package, long>)((Package p) => p.Size));
		long num3 = num + num2;
		if (Filesystem.GetFreeDiskSpace(Paths.Base) < num3)
		{
			Frontend.ShowMessageBox(Strings.Bootstrapper_NotEnoughSpace, MessageBoxImage.Hand);
			App.Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
			return;
		}
		if (Dialog != null)
		{
			Dialog.ProgressStyle = ProgressBarStyle.Continuous;
			Dialog.TaskbarProgressState = TaskbarItemProgressState.Normal;
			Dialog.ProgressMaximum = 10000;
			_progressIncrement = 10000.0 / (double)Math.Max(1L, num);
			_taskbarProgressMaximum = ((Dialog is WinFormsDialogBase) ? 100.0 : 1.0);
			_taskbarProgressIncrement = _taskbarProgressMaximum / (double)Math.Max(1L, num);
		}
		int totalPackages = _versionPackageManifest.Count;
		int packagesDownloaded = 0;
		long totalBytesToDownload = ((IEnumerable<Package>)_versionPackageManifest).Sum((Func<Package, long>)((Package p) => p.PackedSize));
		long totalBytesDownloaded = 0L;
		SemaphoreSlim throttler = new SemaphoreSlim(8);
		Stopwatch stopwatch = Stopwatch.StartNew();
		App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", $"Preparing to download {totalPackages} packages ({(double)totalBytesToDownload / 1048576.0:F2} MB total)");
		await Task.WhenAll(((IEnumerable<Package>)_versionPackageManifest).Select((Func<Package, Task>)async delegate(Package package)
		{
			await throttler.WaitAsync();
			try
			{
				await DownloadPackage(package);
				Interlocked.Add(ref totalBytesDownloaded, package.PackedSize);
				int value = Interlocked.Increment(ref packagesDownloaded);
				double num5 = Math.Max(0.5, stopwatch.Elapsed.TotalSeconds);
				double val = (double)totalBytesDownloaded / num5;
				string value2 = TimeSpan.FromSeconds((double)(totalBytesToDownload - totalBytesDownloaded) / Math.Max(val, 1.0)).ToString("hh\\:mm\\:ss");
				SetStatus($"Downloading packages... ({value}/{totalPackages}) | ETA: {value2}");
				_totalDownloadedBytes = totalBytesDownloaded;
				UpdateProgressBar();
			}
			catch (JsonException ex2)
			{
				App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", "Invalid JSON for package " + package.Name + ": " + ex2.Message);
				HandleConnectionError(ex2);
			}
			catch (HttpRequestException ex3)
			{
				App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", $"HTTP error downloading {package.Name}: {ex3.StatusCode} - {ex3.Message}");
				HandleConnectionError(ex3);
			}
			catch (Exception value3)
			{
				App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", $"Failed downloading package {package.Name}: {value3}");
			}
			finally
			{
				throttler.Release();
			}
		}).ToList());
		stopwatch.Stop();
		if (_cancelTokenSource.IsCancellationRequested)
		{
			return;
		}
		SetStatus("Checking packages...");
		await Task.WhenAll(((IEnumerable<Package>)_versionPackageManifest).Select((Func<Package, Task>)async delegate(Package package)
		{
			await throttler.WaitAsync();
			try
			{
				ExtractPackage(package);
			}
			catch (Exception value)
			{
				App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", $"Failed to extract {package.Name}: {value}");
			}
			finally
			{
				throttler.Release();
			}
		}).ToList());
		if (_cancelTokenSource.IsCancellationRequested)
		{
			return;
		}
		if (Dialog != null)
		{
			Dialog.ProgressStyle = ProgressBarStyle.Marquee;
			Dialog.TaskbarProgressState = TaskbarItemProgressState.Indeterminate;
			SetStatus(Strings.Bootstrapper_Status_Configuring);
		}
		App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", "Writing AppSettings.xml...");
		await File.WriteAllTextAsync(Path.Combine(_latestVersionDirectory, "AppSettings.xml"), "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n<Settings>\r\n\t<ContentFolder>content</ContentFolder>\r\n\t<BaseUrl>http://www.roblox.com</BaseUrl>\r\n</Settings>\r\n");
		if (_cancelTokenSource.IsCancellationRequested)
		{
			return;
		}
		MigrateCompatibilityFlags();
		AppData.State.VersionGuid = _latestVersionGuid;
		AppData.State.PackageHashes.Clear();
		foreach (Package item in _versionPackageManifest)
		{
			AppData.State.PackageHashes.Add(item.Name, item.Signature);
		}
		CleanupVersionsFolder();
		HashSet<string> allPackageHashes = App.State.Prop.Player.PackageHashes.Values.Concat(App.State.Prop.Studio.PackageHashes.Values).ToHashSet();
		await Task.WhenAll(cachedPackageHashes.Where((string hash) => !allPackageHashes.Contains(hash)).Select((Func<string, Task>)async delegate(string hash)
		{
			App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", "Deleting unused package " + hash);
			try
			{
				File.Delete(Path.Combine(Paths.Downloads, hash));
			}
			catch (Exception ex2)
			{
				App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", "Failed to delete " + hash + "!");
				App.Logger.WriteException("Bootstrapper::UpgradeRoblox", ex2);
			}
			await Task.Yield();
		}));
		App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", "Registering approximate program size...");
		int size = _versionPackageManifest.Sum((Package x) => x.Size + x.PackedSize) / 1024;
		AppData.State.Size = size;
		int num4 = App.State.Prop.Player.Size + App.State.Prop.Studio.Size;
		using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Voidstrap"))
		{
			registryKey?.SetValueSafe("EstimatedSize", num4);
		}
		App.Logger.WriteLine("Bootstrapper::UpgradeRoblox", $"Registered as {num4} KB");
		App.State.Save();
		_isInstalling = false;
	}

	private async Task ApplyModifications()
	{
		SetStatus(Strings.Bootstrapper_Status_ApplyingModifications);
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "ClientSettings");
		string ixpSettingsPath = Path.Combine(text, "IxpSettings.json");
		bool fastFlagBypass = App.Settings.Prop.FastFlagBypass;
		Dictionary<string, string> enforcedSettings = new Dictionary<string, string>
		{
			{ "FStringDebugLuaLogLevel", "trace" },
			{ "FStringDebugLuaLogPattern", "ExpChat/mountClientApp" },
			{ "FFlagPlayerLogsEnabled", "True" },
			{ "FFlagEnablePlayerLogging", "True" }
		};
		HashSet<string> blockedFlags = new HashSet<string>
		{
			"FFlagEnableCreatorSubtitleNavigation_v2_IXPValue", "FFlagCarouselUseNewUserTileWithPresenceIcon_IXPValue", "FFlagFilterPurchasePromptInputDispatch_IXPValue", "FFlagRemovePermissionsButtons_IXPValue", "FFlagPlayerListReduceRerenders_IXPValue", "FFlagAvatarEditorPromptsNoPromptNoRender_IXPValue", "FFlagPlayerListClosedNoRenderWithTenFoot_IXPValue", "FFlagUseUserProfileStore4_IXPValue", "FFlagPublishAssetPromptNoPromptNoRender_IXPValue", "FFlagUseNewPlayerList3_IXPValue",
			"FFlagFixLeaderboardCleanup_IXPValue", "FFlagMoveNewPlayerListDividers_IXPValue", "FFlagFixLeaderboardStatSortTypeMismatch_IXPValue", "FFlagFilterNewPlayerListValueStat_IXPValue", "FFlagUnreduxChatTransparencyV2_IXPValue", "FFlagExpChatRemoveMessagesFromAppContainer_IXPValue", "FFlagChatWindowOnlyRenderMessagesOnce_IXPValue", "FFlagUnreduxLastInputTypeChanged_IXPValue", "FFlagChatWindowSemiRoduxMessages_IXPValue", "FFlagInitializeAutocompleteOnlyIfEnabled_IXPValue",
			"FFlagChatWindowMessageRemoveState_IXPValue", "FFlagExpChatUseVoiceParticipantsStore2_IXPValue", "FFlagExpChatMemoBillboardGui_IXPValue", "FFlagExpChatRemoveBubbleChatAppUserMessagesState_IXPValue", "FFlagEnableLeaveGameUpsellEntrypoint_IXPValue", "FFlagExpChatUseAdorneeStoreV4_IXPValue", "FFlagEnableChatMicPerfBinding_IXPValue", "FFlagChatOptimizeCommandProcessing_IXPValue", "FFlagMemoizeChatReportingMenu_IXPValue", "FFlagMemoizeChatInputApp_IXPValue",
			"FFlagProfilePlatformEnableClickToCopyUsername_IXPValue", "FFlagAddNavigationToTryOnPageForCurrentlyWearing2_IXPValue", "FFlagAppChatRemoveUserProfileTitles2_IXPValue", "FFlagMacUnifyKeyCodeMapping_IXPValue", "FFlagAddPriceBelowCurrentlyWearing_IXPValue", "FFlagProfilePlatformEnableEditAvatar_IXPValue", "FFlagEnableNotApprovedPageV2_IXPValue", "FFlagEnableNapIxpLayerExposure_IXPValue"
		};
		try
		{
			Directory.CreateDirectory(text);
			Task.Run(delegate
			{
				Console.WriteLine("Bootstrapper::ApplyModifications Monitoring " + ixpSettingsPath + " continuously...");
				string text9 = string.Empty;
				while (true)
				{
					try
					{
						File.SetAttributes(ixpSettingsPath, FileAttributes.Normal);
						Dictionary<string, string> dictionary2 = new Dictionary<string, string>();
						if (fastFlagBypass)
						{
							string path5 = Path.Combine(Paths.Mods, "ClientSettings", "ClientAppSettings.json");
							if (File.Exists(path5))
							{
								foreach (KeyValuePair<string, object> item2 in JsonSerializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(path5)) ?? new Dictionary<string, object>())
								{
									if (!blockedFlags.Contains(item2.Key))
									{
										dictionary2[item2.Key] = item2.Value?.ToString() ?? "";
									}
								}
							}
						}
						foreach (KeyValuePair<string, string> item3 in enforcedSettings)
						{
							dictionary2[item3.Key] = item3.Value;
						}
						string text10 = JsonSerializer.Serialize(dictionary2, new JsonSerializerOptions
						{
							WriteIndented = true
						});
						if (text10 != text9)
						{
							File.WriteAllText(ixpSettingsPath, text10);
							File.SetAttributes(ixpSettingsPath, FileAttributes.ReadOnly);
							Console.WriteLine("Bootstrapper::ApplyModifications Updated " + ixpSettingsPath);
							text9 = text10;
						}
					}
					catch (Exception ex3)
					{
						Console.WriteLine("Bootstrapper::ApplyModifications Error while updating IxpSettings.json: " + ex3.Message);
					}
					Thread.Sleep(550);
				}
			});
			Console.WriteLine("Bootstrapper::ApplyModifications Program running. Press Ctrl+C to exit.");
			Console.ReadLine();
		}
		catch (Exception ex)
		{
			Console.WriteLine("Bootstrapper::ApplyModifications Unexpected error: " + ex.Message);
		}
		App.Logger.WriteLine("Bootstrapper::ApplyModifications", "Checking file mods...");
		File.Delete(Path.Combine(Paths.Base, "ModManifest.txt"));
		List<string> modFolderFiles = new List<string>();
		Directory.CreateDirectory(Paths.Mods);
		string text2 = Path.Combine(Paths.Mods, "content\\fonts\\families");
		string[] files;
		if (File.Exists(Paths.CustomFont))
		{
			App.Logger.WriteLine("Bootstrapper::ApplyModifications", "Begin font check");
			Directory.CreateDirectory(text2);
			string text3 = Path.Combine(_latestVersionDirectory, "content");
			Directory.CreateDirectory(text3);
			string text4 = Path.Combine(text3, "fonts");
			Directory.CreateDirectory(text4);
			string path = Path.Combine(text4, "families");
			Directory.CreateDirectory(path);
			files = Directory.GetFiles(path);
			foreach (string path2 in files)
			{
				string fileName = Path.GetFileName(path2);
				string path3 = Path.Combine(text2, fileName);
				if (File.Exists(path3))
				{
					continue;
				}
				App.Logger.WriteLine("Bootstrapper::ApplyModifications", "Setting font for " + fileName);
				FontFamily fontFamily = JsonSerializer.Deserialize<FontFamily>(File.ReadAllText(path2));
				if (fontFamily == null)
				{
					continue;
				}
				bool flag = false;
				foreach (FontFace face in fontFamily.Faces)
				{
					if (face.AssetId != "rbxasset://fonts/CustomFont.ttf")
					{
						face.AssetId = "rbxasset://fonts/CustomFont.ttf";
						flag = true;
					}
				}
				if (flag)
				{
					File.WriteAllText(path3, JsonSerializer.Serialize(fontFamily, new JsonSerializerOptions
					{
						WriteIndented = true
					}));
				}
			}
			App.Logger.WriteLine("Bootstrapper::ApplyModifications", "End font check");
		}
		else if (Directory.Exists(text2))
		{
			Directory.Delete(text2, recursive: true);
		}
		files = Directory.GetFiles(Paths.Mods, "*.*", SearchOption.AllDirectories);
		foreach (string text5 in files)
		{
			if (_cancelTokenSource.IsCancellationRequested)
			{
				return;
			}
			string text6 = text5.Substring(Paths.Mods.Length + 1);
			if (text6 == "README.txt")
			{
				File.Delete(text5);
			}
			else if ((App.Settings.Prop.UseFastFlagManager || !string.Equals(text6, "ClientSettings\\ClientAppSettings.json", StringComparison.OrdinalIgnoreCase)) && !text6.EndsWith(".lock"))
			{
				modFolderFiles.Add(text6);
				string text7 = Path.Combine(Paths.Mods, text6);
				string text8 = Path.Combine(_latestVersionDirectory, text6);
				if (File.Exists(text8) && MD5Hash.FromFile(text7) == MD5Hash.FromFile(text8))
				{
					App.Logger.WriteLine("Bootstrapper::ApplyModifications", text6 + " already exists in the version folder, and is a match");
					continue;
				}
				Directory.CreateDirectory(Path.GetDirectoryName(text8));
				Filesystem.AssertReadOnly(text8);
				File.Copy(text7, text8, overwrite: true);
				Filesystem.AssertReadOnly(text8);
				App.Logger.WriteLine("Bootstrapper::ApplyModifications", text6 + " has been copied to the version folder");
			}
		}
		Dictionary<string, List<string>> dictionary = new Dictionary<string, List<string>>();
		foreach (string fileLocation in App.State.Prop.ModManifest)
		{
			if (modFolderFiles.Contains(fileLocation))
			{
				continue;
			}
			KeyValuePair<string, string> keyValuePair = AppData.PackageDirectoryMap.SingleOrDefault<KeyValuePair<string, string>>((KeyValuePair<string, string> x) => !string.IsNullOrEmpty(x.Value) && fileLocation.StartsWith(x.Value));
			string key = keyValuePair.Key;
			if (string.IsNullOrEmpty(key))
			{
				App.Logger.WriteLine("Bootstrapper::ApplyModifications", fileLocation + " was removed as a mod but does not belong to a package");
				string path4 = Path.Combine(_latestVersionDirectory, fileLocation);
				if (File.Exists(path4))
				{
					File.Delete(path4);
				}
				continue;
			}
			string item = fileLocation.Substring(keyValuePair.Value.Length);
			if (!dictionary.ContainsKey(key))
			{
				dictionary[key] = new List<string>();
			}
			dictionary[key].Add(item);
			App.Logger.WriteLine("Bootstrapper::ApplyModifications", fileLocation + " was removed as a mod, restoring from " + key);
		}
		foreach (KeyValuePair<string, List<string>> entry in dictionary)
		{
			Package package = _versionPackageManifest.Find((Package x) => x.Name == entry.Key);
			if (package != null)
			{
				if (_cancelTokenSource.IsCancellationRequested)
				{
					return;
				}
				await DownloadPackage(package);
				ExtractPackage(package, entry.Value);
			}
		}
		App.State.Prop.ModManifest = modFolderFiles;
		App.State.Save();
		App.Logger.WriteLine("Bootstrapper::ApplyModifications", "Checking for eurotrucks2.exe toggle");
		try
		{
			bool flag2 = File.Exists(Path.Combine(_latestVersionDirectory, "eurotrucks2.exe"));
			if (App.Settings.Prop.RenameClientToEuroTrucks2)
			{
				if (!flag2)
				{
					File.Move(Path.Combine(_latestVersionDirectory, "RobloxPlayerBeta.exe"), Path.Combine(_latestVersionDirectory, "eurotrucks2.exe"));
				}
			}
			else if (flag2)
			{
				File.Move(Path.Combine(_latestVersionDirectory, "eurotrucks2.exe"), Path.Combine(_latestVersionDirectory, "RobloxPlayerBeta.exe"));
			}
		}
		catch (Exception ex2)
		{
			App.Logger.WriteLine("Bootstrapper::ApplyModifications", "Failed to update client! " + ex2.Message);
		}
		App.Logger.WriteLine("Bootstrapper::ApplyModifications", "Finished checking file mods");
	}

	private async Task DownloadPackage(Package package)
	{
		string LOG_IDENT = "Bootstrapper::DownloadPackage." + package.Name;
		bool isUpdating = !string.IsNullOrEmpty(AppData.State.VersionGuid);
		if (_cancelTokenSource.IsCancellationRequested)
		{
			return;
		}
		Directory.CreateDirectory(Paths.Downloads);
		string packageUrl = Deployment.GetLocation("/" + _latestVersionGuid + "-" + package.Name);
		if (!packageUrl.StartsWith("https://setup.rbxcdn.com", StringComparison.OrdinalIgnoreCase))
		{
			App.Logger.WriteLine(LOG_IDENT, "Warning: Deployment.GetLocation() returned unexpected URL '" + packageUrl + "'. Forcing setup.rbxcdn.com as base.");
			packageUrl = "https://setup.rbxcdn.com/" + _latestVersionGuid + "-" + package.Name;
		}
		string text = Path.Combine(Paths.LocalAppData, "Roblox", "Downloads", package.Signature);
		if (File.Exists(package.DownloadPath))
		{
			if (MD5Hash.FromFile(package.DownloadPath) == package.Signature)
			{
				App.Logger.WriteLine(LOG_IDENT, "Already downloaded, skipping...");
				_totalDownloadedBytes += package.PackedSize;
				UpdateProgressBar();
				return;
			}
			App.Logger.WriteLine(LOG_IDENT, "Corrupted file found, deleting...");
			File.Delete(package.DownloadPath);
		}
		else if (File.Exists(text))
		{
			try
			{
				File.Copy(text, package.DownloadPath, overwrite: true);
				_totalDownloadedBytes += package.PackedSize;
				UpdateProgressBar();
				return;
			}
			catch (Exception ex)
			{
				App.Logger.WriteLine(LOG_IDENT, "Failed to copy from Roblox cache: " + ex.Message);
			}
		}
		string tempFile = package.DownloadPath + ".part";
		if (File.Exists(tempFile))
		{
			File.Delete(tempFile);
		}
		App.Logger.WriteLine(LOG_IDENT, "Starting download from " + packageUrl);
		for (int attempt = 1; attempt <= 5; attempt++)
		{
			if (_cancelTokenSource.IsCancellationRequested)
			{
				break;
			}
			try
			{
				using (HttpResponseMessage response = await App.HttpClient.GetAsync(packageUrl, HttpCompletionOption.ResponseHeadersRead, _cancelTokenSource.Token))
				{
					if (response.IsSuccessStatusCode)
					{
						goto IL_046b;
					}
					App.Logger.WriteLine(LOG_IDENT, $"Download failed with HTTP {response.StatusCode} {response.ReasonPhrase}");
					if (response.StatusCode == HttpStatusCode.Forbidden)
					{
						App.Logger.WriteLine(LOG_IDENT, "Received 403 Forbidden — using setup.rbxcdn.com fallback.");
						packageUrl = "https://setup.rbxcdn.com/" + _latestVersionGuid + "-" + package.Name;
						continue;
					}
					response.EnsureSuccessStatusCode();
					goto IL_046b;
					IL_046b:
					await using Stream networkStream = await response.Content.ReadAsStreamAsync(_cancelTokenSource.Token);
					await using (FileStream fileStream = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 524288, useAsync: true))
					{
						byte[] buffer = ArrayPool<byte>.Shared.Rent(524288);
						Stopwatch sw = Stopwatch.StartNew();
						long totalRead = 0L;
						while (true)
						{
							int num;
							int read = (num = await networkStream.ReadAsync(buffer.AsMemory(0, 524288), _cancelTokenSource.Token));
							if (num <= 0)
							{
								break;
							}
							await fileStream.WriteAsync(buffer.AsMemory(0, read), _cancelTokenSource.Token);
							totalRead += read;
							_totalDownloadedBytes += read;
							if (sw.ElapsedMilliseconds > 400)
							{
								if (isUpdating)
								{
									UpdateProgressBar();
								}
								sw.Restart();
							}
						}
						ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
						await fileStream.FlushAsync(_cancelTokenSource.Token);
						fileStream.Close();
						string text2 = MD5Hash.FromFile(tempFile);
						if (!text2.Equals(package.Signature, StringComparison.OrdinalIgnoreCase))
						{
							throw new ChecksumFailedException($"Checksum mismatch for {package.Name}: expected {package.Signature}, got {text2}");
						}
						File.Move(tempFile, package.DownloadPath, overwrite: true);
						App.Logger.WriteLine(LOG_IDENT, $"Download complete ({totalRead:N0} bytes)");
					}
					break;
				}
				IL_0984:;
			}
			catch (ChecksumFailedException ex2)
			{
				App.Logger.WriteLine(LOG_IDENT, $"Checksum failed ({attempt}/{5}): {ex2.Message}");
				if (File.Exists(tempFile))
				{
					File.Delete(tempFile);
				}
				Frontend.ShowConnectivityDialog(Strings.Dialog_Connectivity_UnableToDownload, Strings.Dialog_Connectivity_UnableToDownloadReason.Replace("[link]", "https://github.com/bloxstraplabs/bloxstrap/wiki/Bloxstrap-is-unable-to-download-Roblox"), MessageBoxImage.Hand, ex2);
				App.Terminate(ErrorCode.ERROR_CANCELLED);
			}
			catch (TaskCanceledException)
			{
				App.Logger.WriteLine(LOG_IDENT, "Download cancelled by user");
				if (File.Exists(tempFile))
				{
					File.Delete(tempFile);
				}
				break;
			}
			catch (Exception ex4)
			{
				App.Logger.WriteLine(LOG_IDENT, $"Download failed ({attempt}/{5}): {ex4.Message}");
				if (File.Exists(tempFile))
				{
					File.Delete(tempFile);
				}
				await Task.Delay(Math.Min(2000 * attempt, 10000), _cancelTokenSource.Token);
				if (attempt == 5)
				{
					throw;
				}
			}
		}
	}

	private void ExtractPackage(Package package, List<string>? files = null)
	{
		string valueOrDefault = AppData.PackageDirectoryMap.GetValueOrDefault(package.Name);
		if (valueOrDefault == null)
		{
			App.Logger.WriteLine("Bootstrapper::ExtractPackage", "WARNING: " + package.Name + " was not found in the package map!");
			return;
		}
		string targetDirectory = Path.Combine(_latestVersionDirectory, valueOrDefault);
		string fileFilter = null;
		if (files != null)
		{
			List<string> list = new List<string>();
			foreach (string file in files)
			{
				list.Add("^" + file.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)") + "$");
			}
			fileFilter = string.Join(';', list);
		}
		App.Logger.WriteLine("Bootstrapper::ExtractPackage", "Extracting " + package.Name + "...");
		new FastZip(_fastZipEvents).ExtractZip(package.DownloadPath, targetDirectory, fileFilter);
		App.Logger.WriteLine("Bootstrapper::ExtractPackage", "Finished extracting " + package.Name);
	}
}
