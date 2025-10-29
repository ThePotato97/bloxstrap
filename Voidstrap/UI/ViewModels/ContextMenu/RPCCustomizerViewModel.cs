using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using DiscordRPC;
using DiscordRPC.Logging;
using DiscordRPC.Message;

namespace Voidstrap.UI.ViewModels.ContextMenu;

public class RPCCustomizerViewModel : INotifyPropertyChanged
{
	private record RpcConfig(string ApplicationId, string AppName, string Details, string State, string LargeImageKey, string SmallImageKey, bool Button1Enabled, bool Button2Enabled, string Button1Label, string Button1Url, string Button2Label, string Button2Url, bool AutoStartRpc);

	private readonly SemaphoreSlim _opGate = new SemaphoreSlim(1, 1);

	private readonly object _rpcLock = new object();

	private DiscordRpcClient _client;

	private bool _isStarting;

	private bool _isStopping;

	private bool _rpcConnected;

	private bool _isLoadingConfig;

	private readonly string _configPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Voidstrap", "discord-rpc.json");

	private CancellationTokenSource _saveCts;

	private CancellationTokenSource _presenceCts;

	private readonly DispatcherTimer _reconnectTimer;

	private readonly Dispatcher _dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

	private string _applicationId;

	private string _appName = "Voidstrap";

	private string _details = "";

	private string _state = "";

	private string _largeImageKey = "large";

	private string _smallImageKey = "small";

	private bool _button1Enabled;

	private bool _button2Enabled;

	private string _button1Label = "Website";

	private string _button1Url = "https://example.com";

	private string _button2Label = "Join";

	private string _button2Url = "https://discord.gg/";

	private string _statusMessage = "Idle";

	private Brush _statusColor = Brushes.Gray;

	private bool _autoStartRpc;

	public RelayCommand StartRpcCommand { get; }

	public RelayCommand StopRpcCommand { get; }

	public RelayCommand CloseCommand { get; }

	public RelayCommand UpdatePresenceCommand { get; }

	public bool AutoStartRpc
	{
		get
		{
			return _autoStartRpc;
		}
		set
		{
			SetValue(ref _autoStartRpc, value, "AutoStartRpc");
		}
	}

	public string ApplicationId
	{
		get
		{
			return _applicationId;
		}
		set
		{
			if (SetField(ref _applicationId, value, "ApplicationId"))
			{
				DebouncedSave();
				UpdateCommands();
			}
		}
	}

	public string AppName
	{
		get
		{
			return _appName;
		}
		set
		{
			SetValue(ref _appName, value, "AppName");
		}
	}

	public string Details
	{
		get
		{
			return _details;
		}
		set
		{
			SetValue(ref _details, value, "Details");
		}
	}

	public string State
	{
		get
		{
			return _state;
		}
		set
		{
			SetValue(ref _state, value, "State");
		}
	}

	public string LargeImageKey
	{
		get
		{
			return _largeImageKey;
		}
		set
		{
			SetValue(ref _largeImageKey, value, "LargeImageKey");
		}
	}

	public string SmallImageKey
	{
		get
		{
			return _smallImageKey;
		}
		set
		{
			SetValue(ref _smallImageKey, value, "SmallImageKey");
		}
	}

	public bool Button1Enabled
	{
		get
		{
			return _button1Enabled;
		}
		set
		{
			SetValue(ref _button1Enabled, value, "Button1Enabled");
		}
	}

	public bool Button2Enabled
	{
		get
		{
			return _button2Enabled;
		}
		set
		{
			SetValue(ref _button2Enabled, value, "Button2Enabled");
		}
	}

	public string Button1Label
	{
		get
		{
			return _button1Label;
		}
		set
		{
			SetValue(ref _button1Label, value, "Button1Label");
		}
	}

	public string Button1Url
	{
		get
		{
			return _button1Url;
		}
		set
		{
			SetValue(ref _button1Url, value, "Button1Url");
		}
	}

	public string Button2Label
	{
		get
		{
			return _button2Label;
		}
		set
		{
			SetValue(ref _button2Label, value, "Button2Label");
		}
	}

	public string Button2Url
	{
		get
		{
			return _button2Url;
		}
		set
		{
			SetValue(ref _button2Url, value, "Button2Url");
		}
	}

	public string StatusMessage
	{
		get
		{
			return _statusMessage;
		}
		set
		{
			SetField(ref _statusMessage, value, "StatusMessage");
		}
	}

	public Brush StatusColor
	{
		get
		{
			return _statusColor;
		}
		set
		{
			SetField(ref _statusColor, value, "StatusColor");
		}
	}

	public event PropertyChangedEventHandler PropertyChanged;

	public RPCCustomizerViewModel()
	{
		StartRpcCommand = new RelayCommand(delegate
		{
			SafeStartRpcAsync();
		}, CanStartRpc);
		StopRpcCommand = new RelayCommand(delegate
		{
			SafeStopRpcAsync();
		}, CanStopRpc);
		UpdatePresenceCommand = new RelayCommand((Action)delegate
		{
			SafeManualUpdateAsync();
		}, (Func<bool>?)null);
		CloseCommand = new RelayCommand((Action)async delegate
		{
			try
			{
				await SafeStopRpcAsync().ConfigureAwait(continueOnCapturedContext: false);
			}
			finally
			{
				(Application.Current?.Windows.OfType<Window>().FirstOrDefault((Window w) => w.IsActive))?.Close();
			}
		}, (Func<bool>?)null);
		_reconnectTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
		{
			Interval = TimeSpan.FromSeconds(10.0),
			IsEnabled = false
		};
		_reconnectTimer.Tick += async delegate
		{
			await CheckReconnectAsync().ConfigureAwait(continueOnCapturedContext: false);
		};
		LoadConfigInternal();
		AppDomain.CurrentDomain.ProcessExit += delegate
		{
			try
			{
				SaveConfigInternal();
			}
			catch
			{
			}
		};
	}

	private bool SetValue<T>(ref T field, T value, [CallerMemberName] string name = null)
	{
		if (!SetField(ref field, value, name))
		{
			return false;
		}
		DebouncedSave();
		SchedulePresenceUpdate();
		return true;
	}

	private void DebouncedSave()
	{
		if (!_isLoadingConfig)
		{
			_saveCts?.Cancel();
			_saveCts = new CancellationTokenSource();
			DebounceAsync(async delegate(CancellationToken ct)
			{
				SafeUpdateStatus("Saving pending...", Brushes.DarkGray);
				await Task.Delay(1000, ct).ConfigureAwait(continueOnCapturedContext: false);
				SaveConfigInternal();
			}, _saveCts.Token);
		}
	}

	private void SchedulePresenceUpdate()
	{
		if (!_isLoadingConfig && _client != null && _rpcConnected)
		{
			_presenceCts?.Cancel();
			_presenceCts = new CancellationTokenSource();
			DebounceAsync(async delegate(CancellationToken ct)
			{
				await Task.Delay(1500, ct).ConfigureAwait(continueOnCapturedContext: false);
				await _dispatcher.InvokeAsync(UpdatePresence, DispatcherPriority.Background);
			}, _presenceCts.Token);
		}
	}

	private static async Task DebounceAsync(Func<CancellationToken, Task> work, CancellationToken ct)
	{
		try
		{
			await work(ct).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (OperationCanceledException)
		{
		}
		catch (ObjectDisposedException)
		{
		}
	}

	private void DispatcherInvokeSafe(Action action)
	{
		try
		{
			if (_dispatcher != null && !_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished)
			{
				if (_dispatcher.CheckAccess())
				{
					action();
				}
				else
				{
					_dispatcher.BeginInvoke(action, DispatcherPriority.Background);
				}
			}
		}
		catch
		{
		}
	}

	private void SafeUpdateStatus(string msg, Brush color)
	{
		DispatcherInvokeSafe(delegate
		{
			StatusMessage = msg;
			StatusColor = color;
		});
	}

	private void UpdateCommands()
	{
		DispatcherInvokeSafe(delegate
		{
			StartRpcCommand.RaiseCanExecuteChanged();
			StopRpcCommand.RaiseCanExecuteChanged();
		});
	}

	private bool CanStartRpc()
	{
		if (!_isStarting && !_isStopping)
		{
			return !string.IsNullOrWhiteSpace(ApplicationId);
		}
		return false;
	}

	private bool CanStopRpc()
	{
		if (!_isStopping)
		{
			return _client != null;
		}
		return false;
	}

	private async Task SafeStartRpcAsync()
	{
		if (!CanStartRpc())
		{
			return;
		}
		await _opGate.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			_isStarting = true;
			UpdateCommands();
			SafeUpdateStatus("Starting Discord RPC...", Brushes.Orange);
			StopClientIfRunning();
			if (string.IsNullOrWhiteSpace(ApplicationId))
			{
				SafeUpdateStatus("Missing Application ID", Brushes.Red);
				return;
			}
			_rpcConnected = false;
			DiscordRpcClient discordRpcClient = new DiscordRpcClient(ApplicationId)
			{
				Logger = new ConsoleLogger
				{
					Level = LogLevel.Warning
				}
			};
			discordRpcClient.OnReady += delegate(object _, ReadyMessage e)
			{
				_rpcConnected = true;
				SafeUpdateStatus("Connected as " + e.User.Username, Brushes.LimeGreen);
				DispatcherInvokeSafe(UpdatePresence);
			};
			discordRpcClient.OnClose += delegate
			{
				_rpcConnected = false;
				SafeUpdateStatus("Disconnected from Discord", Brushes.OrangeRed);
			};
			discordRpcClient.OnError += delegate(object _, ErrorMessage e)
			{
				_rpcConnected = false;
				SafeUpdateStatus("Error: " + e.Message, Brushes.Red);
			};
			bool flag;
			try
			{
				flag = discordRpcClient.Initialize();
			}
			catch (Exception ex)
			{
				SafeUpdateStatus("Failed to initialize RPC client: " + ex.Message, Brushes.Red);
				discordRpcClient.Dispose();
				return;
			}
			if (!flag)
			{
				SafeUpdateStatus("Failed to initialize RPC client", Brushes.Red);
				discordRpcClient.Dispose();
				return;
			}
			lock (_rpcLock)
			{
				_client = discordRpcClient;
			}
			_reconnectTimer.IsEnabled = true;
			SafeUpdateStatus("Discord RPC running", Brushes.DeepSkyBlue);
		}
		finally
		{
			_isStarting = false;
			UpdateCommands();
			_opGate.Release();
		}
	}

	private async Task SafeStopRpcAsync()
	{
		if (!CanStopRpc())
		{
			return;
		}
		await _opGate.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			_isStopping = true;
			UpdateCommands();
			SafeUpdateStatus("Stopping RPC...", Brushes.Orange);
			_reconnectTimer.IsEnabled = false;
			_presenceCts?.Cancel();
			_saveCts?.Cancel();
			StopClientIfRunning();
			_client = null;
			_rpcConnected = false;
			SafeUpdateStatus("RPC Stopped", Brushes.Gray);
		}
		finally
		{
			_isStopping = false;
			UpdateCommands();
			_opGate.Release();
		}
	}

	private void StopClientIfRunning()
	{
		lock (_rpcLock)
		{
			if (_client == null)
			{
				return;
			}
			try
			{
				_client.ClearPresence();
			}
			catch
			{
			}
			try
			{
				_client.Dispose();
			}
			catch
			{
			}
		}
	}

	private async Task SafeManualUpdateAsync()
	{
		if (_client != null && _rpcConnected)
		{
			SafeUpdateStatus("Manually updating presence...", Brushes.Orange);
			await _dispatcher.InvokeAsync(UpdatePresence, DispatcherPriority.Background);
		}
	}

	private void UpdatePresence()
	{
		if (_client == null || !_rpcConnected)
		{
			return;
		}
		try
		{
			RichPresence richPresence = new RichPresence
			{
				Details = (string.IsNullOrWhiteSpace(Details) ? "Using Voidstrap" : Details),
				State = State,
				Assets = new Assets
				{
					LargeImageKey = (string.IsNullOrWhiteSpace(LargeImageKey) ? null : LargeImageKey),
					LargeImageText = AppName,
					SmallImageKey = (string.IsNullOrWhiteSpace(SmallImageKey) ? null : SmallImageKey),
					SmallImageText = "Voidstrap RPC"
				}
			};
			List<Button> list = BuildValidButtons();
			if (list.Count > 0)
			{
				richPresence.Buttons = list.ToArray();
			}
			lock (_rpcLock)
			{
				_client?.SetPresence(richPresence);
			}
			SafeUpdateStatus("Presence updated successfully", Brushes.LightSkyBlue);
		}
		catch (Exception ex)
		{
			SafeUpdateStatus("Presence update failed: " + ex.Message, Brushes.Red);
		}
	}

	private List<Button> BuildValidButtons()
	{
		List<Button> list = new List<Button>();
		if (Button1Enabled && Valid(Button1Url))
		{
			list.Add(new Button
			{
				Label = (string.IsNullOrWhiteSpace(Button1Label) ? "Link" : Button1Label),
				Url = Button1Url
			});
		}
		if (Button2Enabled && Valid(Button2Url))
		{
			list.Add(new Button
			{
				Label = (string.IsNullOrWhiteSpace(Button2Label) ? "Link" : Button2Label),
				Url = Button2Url
			});
		}
		return list;
		static bool Valid(string url)
		{
			if (string.IsNullOrWhiteSpace(url))
			{
				return false;
			}
			if (!Uri.TryCreate(url, UriKind.Absolute, out Uri result))
			{
				return false;
			}
			if (!(result.Scheme == Uri.UriSchemeHttps))
			{
				return result.Scheme == Uri.UriSchemeHttp;
			}
			return true;
		}
	}

	private async Task CheckReconnectAsync()
	{
		if (_isStopping || _isStarting)
		{
			return;
		}
		bool flag = false;
		lock (_rpcLock)
		{
			if (_client == null)
			{
				flag = true;
			}
		}
		if (flag || !_rpcConnected)
		{
			SafeUpdateStatus("Attempting reconnect...", Brushes.Orange);
			await SafeStartRpcAsync().ConfigureAwait(continueOnCapturedContext: false);
		}
	}

	private void SaveConfigInternal()
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(_configPath));
			string contents = JsonSerializer.Serialize(new RpcConfig(_applicationId, _appName, _details, _state, _largeImageKey, _smallImageKey, _button1Enabled, _button2Enabled, _button1Label, _button1Url, _button2Label, _button2Url, _autoStartRpc), new JsonSerializerOptions
			{
				WriteIndented = true
			});
			File.WriteAllText(_configPath, contents);
			SafeUpdateStatus("Config Saved", Brushes.LightGreen);
		}
		catch (Exception ex)
		{
			SafeUpdateStatus("Save Failed: " + ex.Message, Brushes.Red);
		}
	}

	private void LoadConfigInternal()
	{
		if (!File.Exists(_configPath))
		{
			UpdateCommands();
			return;
		}
		try
		{
			_isLoadingConfig = true;
			RpcConfig rpcConfig = JsonSerializer.Deserialize<RpcConfig>(File.ReadAllText(_configPath));
			if (!(rpcConfig == null))
			{
				ApplicationId = rpcConfig.ApplicationId;
				AppName = rpcConfig.AppName;
				Details = rpcConfig.Details;
				State = rpcConfig.State;
				LargeImageKey = rpcConfig.LargeImageKey;
				SmallImageKey = rpcConfig.SmallImageKey;
				Button1Enabled = rpcConfig.Button1Enabled;
				Button2Enabled = rpcConfig.Button2Enabled;
				Button1Label = rpcConfig.Button1Label;
				Button1Url = rpcConfig.Button1Url;
				Button2Label = rpcConfig.Button2Label;
				Button2Url = rpcConfig.Button2Url;
				AutoStartRpc = rpcConfig.AutoStartRpc;
				DispatcherInvokeSafe(delegate
				{
					this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
				});
				UpdateCommands();
				SafeUpdateStatus("Config Loaded", Brushes.LightBlue);
				if (AutoStartRpc && !string.IsNullOrWhiteSpace(ApplicationId))
				{
					SafeUpdateStatus("Auto-starting RPC...", Brushes.DarkOrange);
					SafeStartRpcAsync();
				}
			}
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Failed to load config: " + ex.Message);
		}
		finally
		{
			_isLoadingConfig = false;
		}
	}

	protected bool SetField<T>(ref T field, T value, [CallerMemberName] string name = null)
	{
		if (EqualityComparer<T>.Default.Equals(field, value))
		{
			return false;
		}
		field = value;
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
		return true;
	}
}
