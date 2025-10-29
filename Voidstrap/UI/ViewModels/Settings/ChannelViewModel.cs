using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using Voidstrap.Models;
using Voidstrap.Models.APIs.Roblox;
using Voidstrap.RobloxInterfaces;
using Voidstrap.UI.Elements.ContextMenu;

namespace Voidstrap.UI.ViewModels.Settings;

public class ChannelViewModel : INotifyPropertyChanged
{
	private string _oldPlayerVersionGuid = "";

	private string _oldStudioVersionGuid = "";

	private CancellationTokenSource? _loadChannelCts;

	private bool _showLoadingError;

	private bool _showChannelWarning;

	private DeployInfo? _channelDeployInfo;

	private string _channelInfoLoadingText = string.Empty;

	private bool _potatoQuality;

	private readonly string npiFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "NPI");

	private readonly DispatcherTimer _refreshTimer;

	private readonly string npiUrl = "https://github.com/Orbmu2k/nvidiaProfileInspector/releases/download/2.4.0.29/nvidiaProfileInspector.zip";

	private readonly string potatoUrl = "https://github.com/KloBraticc/nividaVoidstrap/raw/main/RobloxApply.nip";

	private readonly string defaultUrl = "https://github.com/KloBraticc/nividaVoidstrap/raw/main/RobloxRevert.nip";

	private string _selectedPriority;

	private string _viewChannel;

	private bool _networkStreamingEnabled;

	private readonly string _robloxLocalStorage = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "LocalStorage");

	public ObservableCollection<int> CpuLimitOptions { get; set; }

	private string npiPath => Path.Combine(npiFolder, "NVIDIAProfileInspector.exe");

	private string potatoProfilePath => Path.Combine(npiFolder, "RobloxApply.nip");

	private string defaultProfilePath => Path.Combine(npiFolder, "RobloxRevert.nip");

	private string settingsFile => Path.Combine(npiFolder, "settings.txt");

	public ICommand AccountWindowCommand { get; }

	public ObservableCollection<string> PriorityOptions { get; set; }

	public string SelectedPriority
	{
		get
		{
			return _selectedPriority;
		}
		set
		{
			if (_selectedPriority != value)
			{
				_selectedPriority = value;
				OnPropertyChanged("SelectedPriority");
				App.Settings.Prop.PriorityLimit = value;
			}
		}
	}

	public bool PotatoQuality
	{
		get
		{
			return _potatoQuality;
		}
		set
		{
			if (_potatoQuality != value)
			{
				_potatoQuality = value;
				OnPropertyChanged("PotatoQuality");
				SavePotatoQualitySetting();
				ApplyPotatoProfileAsync(_potatoQuality);
			}
		}
	}

	public int SelectedCpuLimit
	{
		get
		{
			return App.Settings.Prop.CpuCoreLimit;
		}
		set
		{
			if (App.Settings.Prop.CpuCoreLimit != value)
			{
				App.Settings.Prop.CpuCoreLimit = value;
				OnPropertyChanged("SelectedCpuLimit");
				App.Settings.Save();
				CpuCoreLimiter.SetCpuCoreLimit(value);
			}
		}
	}

	public bool UpdateCheckingEnabled
	{
		get
		{
			return App.Settings.Prop.CheckForUpdates;
		}
		set
		{
			App.Settings.Prop.CheckForUpdates = value;
		}
	}

	public bool IsChannelEnabled
	{
		get
		{
			return App.Settings.Prop.IsChannelEnabled;
		}
		set
		{
			if (App.Settings.Prop.IsChannelEnabled != value)
			{
				App.Settings.Prop.IsChannelEnabled = value;
				OnPropertyChanged("IsChannelEnabled");
			}
		}
	}

	public bool ShowLoadingError
	{
		get
		{
			return _showLoadingError;
		}
		private set
		{
			if (_showLoadingError != value)
			{
				_showLoadingError = value;
				OnPropertyChanged("ShowLoadingError");
			}
		}
	}

	public bool ShowChannelWarning
	{
		get
		{
			return _showChannelWarning;
		}
		private set
		{
			if (_showChannelWarning != value)
			{
				_showChannelWarning = value;
				OnPropertyChanged("ShowChannelWarning");
			}
		}
	}

	public DeployInfo? ChannelDeployInfo
	{
		get
		{
			return _channelDeployInfo;
		}
		private set
		{
			if (_channelDeployInfo != value)
			{
				_channelDeployInfo = value;
				OnPropertyChanged("ChannelDeployInfo");
			}
		}
	}

	public string ChannelInfoLoadingText
	{
		get
		{
			return _channelInfoLoadingText;
		}
		private set
		{
			if (_channelInfoLoadingText != value)
			{
				_channelInfoLoadingText = value;
				OnPropertyChanged("ChannelInfoLoadingText");
			}
		}
	}

	public string ViewChannel
	{
		get
		{
			return _viewChannel ?? App.Settings?.Prop?.Channel ?? "production";
		}
		set
		{
			string newValue = ((!string.IsNullOrWhiteSpace(value)) ? value.Trim().ToLowerInvariant() : (App.Settings?.Prop?.Channel ?? "production"));
			if (_viewChannel == newValue)
			{
				return;
			}
			_viewChannel = newValue;
			OnPropertyChanged("ViewChannel");
			try
			{
				if (App.Settings?.Prop != null)
				{
					App.Settings.Prop.Channel = newValue;
				}
			}
			catch (Exception)
			{
			}
			try
			{
				if (!string.IsNullOrEmpty(newValue) && Regex.IsMatch(newValue, "^[a-z0-9_-]+$"))
				{
					DeleteDirectorySafe(Paths.Versions);
					DeleteDirectorySafe(Paths.Downloads);
					DeleteRobloxLocalStorageFiles();
				}
			}
			catch (Exception)
			{
			}
			RunSafeAsync(() => LoadChannelDeployInfoAsync(newValue));
		}
	}

	public bool NetworkStreamingEnabled
	{
		get
		{
			return _networkStreamingEnabled;
		}
		set
		{
			if (_networkStreamingEnabled != value)
			{
				_networkStreamingEnabled = value;
				OnPropertyChanged("NetworkStreamingEnabled");
				SaveNetworkStreamingStateAsync(value);
			}
		}
	}

	public string ChannelHash
	{
		get
		{
			return App.Settings.Prop.ChannelHash;
		}
		set
		{
			if (string.IsNullOrEmpty(value) || Regex.IsMatch(value, "version-(.*)"))
			{
				App.Settings.Prop.ChannelHash = value;
			}
		}
	}

	public bool UpdateRoblox
	{
		get
		{
			return App.Settings.Prop.UpdateRoblox;
		}
		set
		{
			App.Settings.Prop.UpdateRoblox = value;
		}
	}

	public bool HWAccelEnabled
	{
		get
		{
			return !App.Settings.Prop.WPFSoftwareRender;
		}
		set
		{
			App.Settings.Prop.WPFSoftwareRender = !value;
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;

	protected void OnPropertyChanged(string propertyName)
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}

	public ChannelViewModel()
	{
		Directory.CreateDirectory(npiFolder);
		LoadPotatoQualitySetting();
		EnsureProfilesExistAsync();
		LoadNetworkStreamingStateAsync();
		AccountWindowCommand = new RelayCommand(AccountWindow);
		CpuLimitOptions = new ObservableCollection<int>();
		int processorCount = Environment.ProcessorCount;
		for (int i = 1; i <= processorCount; i++)
		{
			CpuLimitOptions.Add(i);
		}
		if (!CpuLimitOptions.Contains(App.Settings.Prop.CpuCoreLimit))
		{
			SelectedCpuLimit = processorCount;
		}
		PriorityOptions = new ObservableCollection<string> { "Realtime", "High", "Above Normal", "Normal", "Below Normal", "Low" };
		_selectedPriority = App.Settings.Prop.PriorityLimit ?? "Normal";
		LoadChannelDeployInfoSafeAsync(App.Settings.Prop.Channel);
	}

	private void SavePotatoQualitySetting()
	{
		File.WriteAllText(settingsFile, _potatoQuality ? "1" : "0");
	}

	private void LoadPotatoQualitySetting()
	{
		if (File.Exists(settingsFile))
		{
			string text = File.ReadAllText(settingsFile);
			_potatoQuality = text == "1";
		}
	}

	private async Task EnsureProfilesExistAsync()
	{
		using WebClient client = new WebClient();
		if (!File.Exists(potatoProfilePath))
		{
			await client.DownloadFileTaskAsync(new Uri(potatoUrl), potatoProfilePath);
		}
		if (!File.Exists(defaultProfilePath))
		{
			await client.DownloadFileTaskAsync(new Uri(defaultUrl), defaultProfilePath);
		}
	}

	private async Task EnsureNPIInstalledAsync()
	{
		if (File.Exists(npiPath))
		{
			return;
		}
		string tempZip = Path.Combine(npiFolder, "NPI.zip");
		using WebClient client = new WebClient();
		await client.DownloadFileTaskAsync(new Uri(npiUrl), tempZip);
		ZipFile.ExtractToDirectory(tempZip, npiFolder, overwriteFiles: true);
		File.Delete(tempZip);
		if (!File.Exists(npiPath))
		{
			throw new Exception("Failed to install NVIDIA Profile Inspector.");
		}
	}

	private async Task ApplyPotatoProfileAsync(bool enablePotato)
	{
		await EnsureNPIInstalledAsync();
		await EnsureProfilesExistAsync();
		string profilePath = (enablePotato ? potatoProfilePath : defaultProfilePath);
		await ImportNipByDragDrop(profilePath);
	}

	private async Task ImportNipByDragDrop(string profilePath)
	{
		if (!File.Exists(profilePath))
		{
			throw new FileNotFoundException("Profile not found", profilePath);
		}
		if (!File.Exists(npiPath))
		{
			throw new FileNotFoundException("NVIDIA Profile Inspector not found", npiPath);
		}
		ProcessStartInfo startInfo = new ProcessStartInfo
		{
			FileName = npiPath,
			Arguments = "\"" + profilePath + "\"",
			UseShellExecute = true,
			Verb = "runas",
			CreateNoWindow = true
		};
		try
		{
			Process process = Process.Start(startInfo);
			try
			{
				if (process != null)
				{
					await Task.Run(delegate
					{
						process.WaitForExit();
					});
				}
			}
			finally
			{
				if (process != null)
				{
					((IDisposable)process).Dispose();
				}
			}
		}
		catch (Exception ex)
		{
			MessageBox.Show("Failed to import profile into NVIDIA Profile Inspector.\n" + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
	}

	public async Task ApplyPotatoAsync()
	{
		await ApplyPotatoProfileAsync(enablePotato: true);
	}

	public async Task RevertPotatoAsync()
	{
		await ApplyPotatoProfileAsync(enablePotato: false);
	}

	private static void DeleteRobloxLocalStorageFiles()
	{
		try
		{
			string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "LocalStorage");
			if (!Directory.Exists(path))
			{
				return;
			}
			string[] files = Directory.GetFiles(path, "memProfStorage*.json", SearchOption.TopDirectoryOnly);
			foreach (string path2 in files)
			{
				try
				{
					File.Delete(path2);
				}
				catch (Exception)
				{
				}
			}
		}
		catch (Exception)
		{
		}
	}

	private static void DeleteDirectorySafe(string? path)
	{
		if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
		{
			return;
		}
		try
		{
			Directory.Delete(path, recursive: true);
		}
		catch (Exception)
		{
		}
	}

	private async Task LoadNetworkStreamingStateAsync()
	{
		try
		{
			if (!Directory.Exists(_robloxLocalStorage))
			{
				NetworkStreamingEnabled = false;
				return;
			}
			string[] files = Directory.GetFiles(_robloxLocalStorage, "memProfStorage*.json", SearchOption.TopDirectoryOnly);
			if (files.Length == 0)
			{
				NetworkStreamingEnabled = false;
				return;
			}
			bool? foundValue = null;
			string[] array = files;
			foreach (string path in array)
			{
				try
				{
					Match match = Regex.Match(await File.ReadAllTextAsync(path), "\"NetworkStreamingEnabled\"\\s*:\\s*\"?(\\d+)\"?");
					if (match.Success && int.TryParse(match.Groups[1].Value, out var result))
					{
						foundValue = result == 1;
						break;
					}
				}
				catch (IOException)
				{
				}
			}
			NetworkStreamingEnabled = foundValue == true;
		}
		catch (Exception)
		{
			NetworkStreamingEnabled = false;
		}
	}

	private async Task SaveNetworkStreamingStateAsync(bool isEnabled)
	{
		_ = 1;
		try
		{
			if (!Directory.Exists(_robloxLocalStorage))
			{
				return;
			}
			string[] files = Directory.GetFiles(_robloxLocalStorage, "memProfStorage*.json", SearchOption.TopDirectoryOnly);
			string[] array = files;
			foreach (string file in array)
			{
				try
				{
					string text = await File.ReadAllTextAsync(file);
					if (text.Contains("\"NetworkStreamingEnabled\""))
					{
						text = Regex.Replace(text, "\"NetworkStreamingEnabled\"\\s*:\\s*\"?\\d+\"?", $"\"NetworkStreamingEnabled\":\"{isEnabled}\"");
					}
					else
					{
						text = text.TrimEnd('}', ' ', '\n', '\r');
						text += $", \"NetworkStreamingEnabled\":\"{isEnabled}\" }}";
					}
					await File.WriteAllTextAsync(file, text);
				}
				catch (IOException)
				{
				}
			}
		}
		catch (Exception)
		{
		}
	}

	private async Task LoadChannelDeployInfoSafeAsync(string channel)
	{
		try
		{
			await LoadChannelDeployInfoAsync(channel);
		}
		catch (Exception)
		{
		}
	}

	private async Task LoadChannelDeployInfoAsync(string channel)
	{
		_loadChannelCts?.Cancel();
		_loadChannelCts = new CancellationTokenSource();
		CancellationToken token = _loadChannelCts.Token;
		ShowLoadingError = false;
		ChannelDeployInfo = null;
		ChannelInfoLoadingText = "Fetching latest deploy info, please wait...";
		ShowChannelWarning = false;
		try
		{
			ClientVersion clientVersion = await Deployment.GetInfo(channel).ConfigureAwait(continueOnCapturedContext: false);
			token.ThrowIfCancellationRequested();
			if (!token.IsCancellationRequested)
			{
				ShowChannelWarning = clientVersion.IsBehindDefaultChannel;
				ChannelDeployInfo = new DeployInfo
				{
					Version = clientVersion.Version,
					VersionGuid = clientVersion.VersionGuid
				};
				App.State.Prop.IgnoreOutdatedChannel = true;
			}
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex2)
		{
			if (!token.IsCancellationRequested)
			{
				ShowLoadingError = true;
				ChannelInfoLoadingText = "The channel is likely private. Please change the channel or try again later.\nError: " + ex2.Message;
			}
		}
	}

	private async void RunSafeAsync(Func<Task> asyncFunc)
	{
		try
		{
			await asyncFunc().ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (Exception value)
		{
			Console.Error.WriteLine($"Error in background task: {value}");
		}
	}

	private void AccountWindow()
	{
		new AccountManagerWindow().Show();
	}
}
