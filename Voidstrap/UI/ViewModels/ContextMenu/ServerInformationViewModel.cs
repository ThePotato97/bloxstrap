using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Voidstrap.Extensions;
using Voidstrap.Integrations;
using Voidstrap.Models.Entities;

namespace Voidstrap.UI.ViewModels.ContextMenu;

internal class ServerInformationViewModel : NotifyPropertyChangedViewModel
{
	private readonly ActivityWatcher _activityWatcher;

	private string _serverLocation = Strings.Common_Loading;

	private string _username = Strings.Common_Loading;

	private string _playerCount = Strings.Common_Loading;

	private string _playersInGame = Strings.Common_Loading;

	private string _uptime = Strings.Common_Loading;

	private string _cpuUsage = Strings.Common_Loading;

	private string _memoryUsage = Strings.Common_Loading;

	private string _connectedServerId = "Unknown";

	private bool _betterRobloxFetched;

	public string InstanceId => _activityWatcher?.Data?.JobId ?? Strings.Common_NotAvailable;

	public string ServerType => _activityWatcher?.Data?.ServerType.ToTranslatedString() ?? Strings.Common_NotAvailable;

	public string ServerLocation
	{
		get
		{
			return _serverLocation;
		}
		private set
		{
			if (_serverLocation != value)
			{
				_serverLocation = value;
				OnPropertyChanged("ServerLocation");
			}
		}
	}

	public Visibility ServerLocationVisibility
	{
		get
		{
			if (!App.Settings.Prop.ShowServerDetails)
			{
				return Visibility.Collapsed;
			}
			return Visibility.Visible;
		}
	}

	public Visibility ServerUptimeVisibility
	{
		get
		{
			if (!App.Settings.Prop.ServerUptimeBetterBLOXcuzitsbetterXD)
			{
				return Visibility.Collapsed;
			}
			return Visibility.Visible;
		}
	}

	public string Username
	{
		get
		{
			return _username;
		}
		private set
		{
			if (_username != value)
			{
				_username = value;
				OnPropertyChanged("Username");
			}
		}
	}

	public string PlayerCount
	{
		get
		{
			return _playerCount;
		}
		private set
		{
			if (_playerCount != value)
			{
				_playerCount = value;
				OnPropertyChanged("PlayerCount");
			}
		}
	}

	public string PlayersInGame
	{
		get
		{
			return _playersInGame;
		}
		private set
		{
			if (_playersInGame != value)
			{
				_playersInGame = value;
				OnPropertyChanged("PlayersInGame");
			}
		}
	}

	public string Uptime
	{
		get
		{
			return _uptime;
		}
		private set
		{
			if (_uptime != value)
			{
				_uptime = value;
				OnPropertyChanged("Uptime");
			}
		}
	}

	public string CpuUsage
	{
		get
		{
			return _cpuUsage;
		}
		private set
		{
			if (_cpuUsage != value)
			{
				_cpuUsage = value;
				OnPropertyChanged("CpuUsage");
			}
		}
	}

	public string MemoryUsage
	{
		get
		{
			return _memoryUsage;
		}
		private set
		{
			if (_memoryUsage != value)
			{
				_memoryUsage = value;
				OnPropertyChanged("MemoryUsage");
			}
		}
	}

	public string ConnectedServerId
	{
		get
		{
			return _connectedServerId;
		}
		private set
		{
			if (_connectedServerId != value)
			{
				_connectedServerId = value;
				OnPropertyChanged("ConnectedServerId");
			}
		}
	}

	public ICommand CopyInstanceIdCommand { get; }

	public ICommand RefreshServerLocationCommand { get; }

	public ServerInformationViewModel(Watcher watcher)
	{
		_activityWatcher = watcher?.ActivityWatcher ?? throw new ArgumentNullException("watcher");
		RefreshServerLocationCommand = new AsyncRelayCommand(QueryServerLocationAsync);
		CopyInstanceIdCommand = new RelayCommand(CopyInstanceId);
		_activityWatcher.OnGameJoin += async delegate
		{
			await SafeUpdateMetricsAsync();
		};
		_activityWatcher.OnGameLeave += async delegate
		{
			await SafeUpdateMetricsAsync();
		};
		_activityWatcher.OnLogEntry += async delegate
		{
			await SafeUpdateMetricsAsync();
		};
		_activityWatcher.OnNewPlayerRequest += async delegate
		{
			await SafeUpdateMetricsAsync();
		};
		if (ServerLocationVisibility == Visibility.Visible)
		{
			QueryServerLocationAsync();
		}
		QueryServerMetricsAsync();
	}

	private async Task QueryServerLocationAsync(CancellationToken cancellationToken = default(CancellationToken))
	{
		ServerLocation = Strings.Common_Loading;
		try
		{
			if (_activityWatcher.Data == null)
			{
				ServerLocation = Strings.Common_NotAvailable;
				return;
			}
			string text = await _activityWatcher.Data.QueryServerLocation();
			ServerLocation = ((!string.IsNullOrWhiteSpace(text)) ? text : "Location not available");
		}
		catch (Exception ex)
		{
			ServerLocation = "Error fetching location: " + ex.Message;
		}
	}

	private async Task QueryServerMetricsAsync()
	{
		while (!_activityWatcher.IsDisposed)
		{
			await SafeUpdateMetricsAsync();
			await Task.Delay(2000);
		}
	}

	private async Task SafeUpdateMetricsAsync()
	{
		_ = 1;
		try
		{
			await UpdateMetricsAsync();
			await UpdateConnectedServerIdAsync();
		}
		catch (Exception value)
		{
			Username = Strings.Common_NotAvailable;
			PlayerCount = Strings.Common_ErrorFetchingPlayerCount;
			PlayersInGame = Strings.Common_NotAvailable;
			ServerInformationViewModel serverInformationViewModel = this;
			ServerInformationViewModel serverInformationViewModel2 = this;
			ServerInformationViewModel serverInformationViewModel3 = this;
			string text = (ConnectedServerId = "Error fetching metrics");
			string text3 = (serverInformationViewModel3.MemoryUsage = text);
			string uptime = (serverInformationViewModel2.CpuUsage = text3);
			serverInformationViewModel.Uptime = uptime;
			Console.WriteLine($"ServerInformationViewModel: Error updating metrics: {value}");
		}
	}

	private Task UpdateMetricsAsync()
	{
		if (_activityWatcher.Data == null)
		{
			Username = Strings.Common_NotAvailable;
			PlayerCount = "0";
			PlayersInGame = Strings.Common_NotAvailable;
			string text = (MemoryUsage = Strings.Common_NotAvailable);
			string uptime = (CpuUsage = text);
			Uptime = uptime;
			return Task.CompletedTask;
		}
		try
		{
			Dictionary<int, ActivityData.UserLog>.ValueCollection valueCollection = _activityWatcher.Data.PlayerLogs?.Values;
			if (valueCollection != null && valueCollection.Any())
			{
				PlayerCount = (from p in valueCollection
					where p != null
					group p by p.UserId?.Trim() ?? "" into g
					select g.OrderByDescending((ActivityData.UserLog x) => x.Time).First()).Count((ActivityData.UserLog u) => string.Equals(u.Type, "added", StringComparison.OrdinalIgnoreCase)).ToString();
				List<string> list = (from p in valueCollection
					where !string.IsNullOrWhiteSpace(p?.Username)
					select p.Username).Distinct().ToList();
				PlayersInGame = ((list.Count > 0) ? string.Join(", ", list) : Strings.Common_NotAvailable);
				Username = (from u in valueCollection
					where (u.UserId?.Trim() ?? "") == _activityWatcher.Data.UserId.ToString()
					orderby u.Time descending
					select u).FirstOrDefault()?.Username ?? list.FirstOrDefault() ?? Strings.Common_NotAvailable;
			}
			else
			{
				PlayerCount = "0";
				PlayersInGame = Strings.Common_NotAvailable;
				Username = Strings.Common_NotAvailable;
			}
			Uptime = ((_activityWatcher.Data.TimeJoined != default(DateTime)) ? (DateTime.Now - _activityWatcher.Data.TimeJoined).ToString("hh\\:mm\\:ss") : Strings.Common_NotAvailable);
			CpuUsage = "N/A";
			MemoryUsage = "N/A";
		}
		catch (Exception)
		{
			PlayerCount = "0";
			PlayersInGame = Strings.Common_NotAvailable;
			Username = Strings.Common_NotAvailable;
			string text = (MemoryUsage = "Error fetching metrics");
			string uptime = (CpuUsage = text);
			Uptime = uptime;
		}
		return Task.CompletedTask;
	}

	private async Task UpdateConnectedServerIdAsync()
	{
		_ = 1;
		try
		{
			if (_betterRobloxFetched)
			{
				return;
			}
			_betterRobloxFetched = true;
			string text = _activityWatcher.Data?.JobId?.Trim() ?? "Unknown";
			if (string.IsNullOrEmpty(text) || text == "Unknown")
			{
				ConnectedServerId = "No server ID found";
				Uptime = "Not Available";
				return;
			}
			string requestUri = "https://api.betterroblox.com/servers/server/" + text;
			using HttpClient http = new HttpClient();
			using JsonDocument jsonDocument = JsonDocument.Parse(await (await http.GetAsync(requestUri)).Content.ReadAsStringAsync());
			JsonElement rootElement = jsonDocument.RootElement;
			if (!rootElement.TryGetProperty("success", out var value) || !value.GetBoolean())
			{
				JsonElement value2;
				string text2 = (rootElement.TryGetProperty("error", out value2) ? value2.GetString() : "Unknown error");
				ConnectedServerId = text2 ?? "Server not found In database";
				Uptime = "Not Available";
				return;
			}
			JsonElement property = rootElement.GetProperty("server");
			JsonElement value3;
			string text3 = (property.TryGetProperty("serverAge", out value3) ? value3.GetString() : null);
			JsonElement value4;
			string s = (property.TryGetProperty("firstSeen", out value4) ? value4.GetString() : null);
			string text4;
			DateTime result;
			if (!string.IsNullOrEmpty(text3))
			{
				text4 = text3;
			}
			else if (DateTime.TryParse(s, out result))
			{
				TimeSpan timeSpan = DateTime.UtcNow - result;
				text4 = $"{(int)timeSpan.TotalHours}h {timeSpan.Minutes}m";
			}
			else
			{
				text4 = "Unknown";
			}
			Uptime = text4;
			ConnectedServerId = text4;
		}
		catch (JsonException)
		{
			ConnectedServerId = "Invalid JSON response";
			Uptime = "Unknown";
		}
		catch (HttpRequestException ex2)
		{
			ConnectedServerId = "Network error (" + ex2.Message + ")";
			Uptime = "Unknown";
		}
		catch (Exception ex3)
		{
			ConnectedServerId = "Error (" + ex3.Message + ")";
			Uptime = "Error fetching uptime";
		}
	}

	private void CopyInstanceId()
	{
		try
		{
			Clipboard.SetDataObject(InstanceId);
		}
		catch (Exception ex)
		{
			MessageBox.Show("Error copying instance ID: " + ex.Message, "Clipboard Error", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
	}
}
