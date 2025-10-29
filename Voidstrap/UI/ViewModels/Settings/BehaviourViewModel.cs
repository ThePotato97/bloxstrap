using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Web;
using Voidstrap.Enums;
using Voidstrap.Extensions;

namespace Voidstrap.UI.ViewModels.Settings;

public class BehaviourViewModel : NotifyPropertyChangedViewModel
{
	private static readonly HttpClient _httpClient = new HttpClient();

	private static readonly ConcurrentDictionary<string, (string Url, DateTime Expiry)> _gameIconCache = new ConcurrentDictionary<string, (string, DateTime)>();

	private static readonly ConcurrentDictionary<string, Task<string>> _ongoingRequests = new ConcurrentDictionary<string, Task<string>>();

	private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1.0);

	private bool _isPrivateServer;

	private string _privateServerCode;

	private string? _gameInstanceId;

	private string _gameID = App.Settings.Prop.LaunchGameID;

	private string _gameIconUrl;

	private bool _isIconVisible;

	private bool _isGameIconVisible;

	private string _displayGameName;

	private string _gameName;

	private List<string> CleanerItems;

	public bool IsPrivateServer
	{
		get
		{
			return _isPrivateServer;
		}
		set
		{
			if (_isPrivateServer != value)
			{
				_isPrivateServer = value;
				OnPropertyChanged("IsPrivateServer");
			}
		}
	}

	public string PrivateServerCode
	{
		get
		{
			return _privateServerCode;
		}
		set
		{
			if (_privateServerCode != value)
			{
				if (TryParseShareLink(value, out string code))
				{
					_privateServerCode = code;
				}
				else
				{
					_privateServerCode = value;
				}
				OnPropertyChanged("PrivateServerCode");
			}
		}
	}

	public bool MultiInstanceLaunchingEnabled
	{
		get
		{
			return App.Settings.Prop.MultiInstanceLaunching;
		}
		set
		{
			if (App.Settings.Prop.MultiInstanceLaunching != value)
			{
				App.Settings.Prop.MultiInstanceLaunching = value;
				OnPropertyChanged("MultiInstanceLaunchingEnabled");
				if (!value)
				{
					FixTeleportsEnabled = false;
				}
			}
		}
	}

	public bool FixTeleportsEnabled
	{
		get
		{
			return App.Settings.Prop.FixTeleports;
		}
		set
		{
			if (App.Settings.Prop.FixTeleports != value)
			{
				App.Settings.Prop.FixTeleports = value;
				OnPropertyChanged("FixTeleportsEnabled");
			}
		}
	}

	public bool disablecrashhandleryayyysocool
	{
		get
		{
			return App.Settings.Prop.DisableCrash;
		}
		set
		{
			if (App.Settings.Prop.DisableCrash != value)
			{
				App.Settings.Prop.DisableCrash = value;
				OnPropertyChanged("disablecrashhandleryayyysocool");
			}
		}
	}

	public string? GameInstanceId
	{
		get
		{
			return _gameInstanceId;
		}
		set
		{
			if (_gameInstanceId != value)
			{
				_gameInstanceId = value;
				OnPropertyChanged("GameInstanceId");
			}
		}
	}

	public bool ConfirmLaunches
	{
		get
		{
			return App.Settings.Prop.ConfirmLaunches;
		}
		set
		{
			App.Settings.Prop.ConfirmLaunches = value;
		}
	}

	public bool IsBetterServersEnabled
	{
		get
		{
			return App.Settings.Prop.IsBetterServersEnabled;
		}
		set
		{
			App.Settings.Prop.IsBetterServersEnabled = value;
		}
	}

	public bool OverClockCPU
	{
		get
		{
			return App.Settings.Prop.OverClockCPU;
		}
		set
		{
			App.Settings.Prop.OverClockCPU = value;
		}
	}

	public string GameID
	{
		get
		{
			return _gameID;
		}
		set
		{
			if (_gameID != value)
			{
				_gameID = value;
				App.Settings.Prop.LaunchGameID = value;
				OnPropertyChanged("GameID");
				LoadGameIconAsync(value);
			}
		}
	}

	public string GameIconUrl
	{
		get
		{
			return _gameIconUrl;
		}
		set
		{
			_gameIconUrl = value;
			OnPropertyChanged("GameIconUrl");
			IsIconVisible = !string.IsNullOrEmpty(_gameIconUrl);
		}
	}

	public bool IsIconVisible
	{
		get
		{
			return _isIconVisible;
		}
		set
		{
			_isIconVisible = value;
			OnPropertyChanged("IsIconVisible");
		}
	}

	public bool IsGameIconVisible
	{
		get
		{
			return _isGameIconVisible;
		}
		set
		{
			if (_isGameIconVisible != value)
			{
				_isGameIconVisible = value;
				OnPropertyChanged("IsGameIconVisible");
			}
		}
	}

	public string DisplayGameName
	{
		get
		{
			return _displayGameName;
		}
		set
		{
			_displayGameName = value;
			OnPropertyChanged("DisplayGameName");
		}
	}

	public string GameName
	{
		get
		{
			return _gameName;
		}
		set
		{
			_gameName = value;
			OnPropertyChanged("GameName");
		}
	}

	public bool IsGameEnabled
	{
		get
		{
			return App.Settings.Prop.IsGameEnabled;
		}
		set
		{
			App.Settings.Prop.IsGameEnabled = value;
		}
	}

	public bool OverClockGPU
	{
		get
		{
			return App.Settings.Prop.OverClockGPU;
		}
		set
		{
			App.Settings.Prop.OverClockGPU = value;
		}
	}

	public bool OptimizeRoblox
	{
		get
		{
			return App.Settings.Prop.OptimizeRoblox;
		}
		set
		{
			App.Settings.Prop.OptimizeRoblox = value;
		}
	}

	public bool MultiAccount
	{
		get
		{
			return App.Settings.Prop.MultiAccount;
		}
		set
		{
			App.Settings.Prop.MultiAccount = value;
		}
	}

	public bool DX12Likely
	{
		get
		{
			return App.Settings.Prop.DX12Like;
		}
		set
		{
			App.Settings.Prop.DX12Like = value;
		}
	}

	public bool ForceRobloxLanguage
	{
		get
		{
			return App.Settings.Prop.ForceRobloxLanguage;
		}
		set
		{
			App.Settings.Prop.ForceRobloxLanguage = value;
		}
	}

	public bool RenameClientToEurotrucks2
	{
		get
		{
			return App.Settings.Prop.RenameClientToEuroTrucks2;
		}
		set
		{
			App.Settings.Prop.RenameClientToEuroTrucks2 = value;
		}
	}

	public CleanerOptions SelectedCleanUpMode
	{
		get
		{
			return App.Settings.Prop.CleanerOptions;
		}
		set
		{
			App.Settings.Prop.CleanerOptions = value;
		}
	}

	public IEnumerable<CleanerOptions> CleanerOptions => CleanerOptionsEx.Selections;

	public CleanerOptions CleanerOption
	{
		get
		{
			return App.Settings.Prop.CleanerOptions;
		}
		set
		{
			App.Settings.Prop.CleanerOptions = value;
		}
	}

	public bool CleanerLogs
	{
		get
		{
			return CleanerItems.Contains("RobloxLogs");
		}
		set
		{
			if (value && !CleanerItems.Contains("RobloxLogs"))
			{
				CleanerItems.Add("RobloxLogs");
				UpdateCleanerItems();
			}
			else if (!value && CleanerItems.Contains("RobloxLogs"))
			{
				CleanerItems.Remove("RobloxLogs");
				UpdateCleanerItems();
			}
			OnPropertyChanged("CleanerLogs");
		}
	}

	public bool CleanerCache
	{
		get
		{
			return CleanerItems.Contains("RobloxCache");
		}
		set
		{
			if (value && !CleanerItems.Contains("RobloxCache"))
			{
				CleanerItems.Add("RobloxCache");
				UpdateCleanerItems();
			}
			else if (!value && CleanerItems.Contains("RobloxCache"))
			{
				CleanerItems.Remove("RobloxCache");
				UpdateCleanerItems();
			}
			OnPropertyChanged("CleanerCache");
		}
	}

	public bool CleanerVoidstrap
	{
		get
		{
			return CleanerItems.Contains("VoidstrapLogs");
		}
		set
		{
			if (value && !CleanerItems.Contains("VoidstrapLogs"))
			{
				CleanerItems.Add("VoidstrapLogs");
				UpdateCleanerItems();
			}
			else if (!value && CleanerItems.Contains("VoidstrapLogs"))
			{
				CleanerItems.Remove("VoidstrapLogs");
				UpdateCleanerItems();
			}
			OnPropertyChanged("CleanerVoidstrap");
		}
	}

	public BehaviourViewModel()
	{
		CleanerItems = new List<string>(App.Settings.Prop.CleanerDirectories);
		LoadGameIconAsync(GameID);
		LoadPrivateServerCode();
	}

	private bool TryParseShareLink(string input, out string code)
	{
		code = null;
		if (string.IsNullOrEmpty(input))
		{
			return false;
		}
		try
		{
			NameValueCollection nameValueCollection = HttpUtility.ParseQueryString(new Uri(input).Query);
			string a = nameValueCollection["type"];
			string text = nameValueCollection["code"];
			if (!string.IsNullOrEmpty(text) && string.Equals(a, "Server", StringComparison.OrdinalIgnoreCase))
			{
				code = text;
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	private void LoadPrivateServerCode()
	{
		try
		{
			string path = Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Voidstrap"), "PrivateServerCode.txt");
			if (File.Exists(path))
			{
				PrivateServerCode = File.ReadAllText(path).Trim();
			}
		}
		catch
		{
		}
	}

	private async Task LoadGameIconAsync(string gameId)
	{
		if (string.IsNullOrWhiteSpace(gameId))
		{
			GameIconUrl = null;
			GameName = null;
			IsGameIconVisible = false;
			return;
		}
		if (_gameIconCache.TryGetValue(gameId, out (string, DateTime) value))
		{
			if (value.Item2 > DateTime.UtcNow)
			{
				GameIconUrl = value.Item1;
				IsGameIconVisible = !string.IsNullOrEmpty(value.Item1);
				LoadGameNameAsync(gameId);
				return;
			}
			_gameIconCache.TryRemove(gameId, out (string, DateTime) _);
		}
		try
		{
			string text = await _ongoingRequests.GetOrAdd(gameId, (string _) => FetchGameIconAsync(gameId)).ConfigureAwait(continueOnCapturedContext: false);
			_ongoingRequests.TryRemove(gameId, out Task<string> _);
			_gameIconCache[gameId] = (text, DateTime.UtcNow.Add(CacheDuration));
			GameIconUrl = text;
			IsGameIconVisible = !string.IsNullOrEmpty(text);
			await LoadGameNameAsync(gameId);
		}
		catch
		{
			GameIconUrl = null;
			IsGameIconVisible = false;
			GameName = null;
		}
	}

	private async Task LoadGameNameAsync(string gameId)
	{
		if (string.IsNullOrWhiteSpace(gameId))
		{
			GameName = null;
			DisplayGameName = null;
			return;
		}
		try
		{
			string requestUri = "https://apis.roblox.com/universes/v1/places/" + gameId + "/universe";
			using JsonDocument lookupDoc = JsonDocument.Parse(await _httpClient.GetStringAsync(requestUri).ConfigureAwait(continueOnCapturedContext: false));
			if (!lookupDoc.RootElement.TryGetProperty("universeId", out var value))
			{
				GameName = "Unknown Game";
				DisplayGameName = "Unknown Game";
				return;
			}
			string text = value.GetRawText().Trim('"');
			string requestUri2 = "https://games.roblox.com/v1/games?universeIds=" + text;
			using JsonDocument universeDoc = JsonDocument.Parse(await _httpClient.GetStringAsync(requestUri2).ConfigureAwait(continueOnCapturedContext: false));
			JsonElement property = universeDoc.RootElement.GetProperty("data");
			if (property.GetArrayLength() == 0)
			{
				GameName = "Unknown Game";
				DisplayGameName = "Unknown Game";
				return;
			}
			JsonElement jsonElement = property[0];
			string universeName = jsonElement.GetProperty("name").GetString();
			string realName = null;
			if (jsonElement.TryGetProperty("rootPlaceId", out var value2))
			{
				string text2 = value2.GetRawText().Trim('"');
				try
				{
					string requestUri3 = "https://develop.roblox.com/v1/places/" + text2;
					using JsonDocument jsonDocument = JsonDocument.Parse(await _httpClient.GetStringAsync(requestUri3).ConfigureAwait(continueOnCapturedContext: false));
					if (jsonDocument.RootElement.TryGetProperty("name", out var value3))
					{
						realName = value3.GetString();
					}
				}
				catch
				{
				}
			}
			GameName = universeName;
			DisplayGameName = ((!string.IsNullOrEmpty(realName)) ? (universeName + " (" + realName + ")") : universeName);
		}
		catch
		{
			GameName = "Unknown Game";
			DisplayGameName = "Unknown Game";
		}
	}

	private async Task<string> FetchGameIconAsync(string gameId)
	{
		string requestUri = "https://thumbnails.roblox.com/v1/places/gameicons?placeIds=" + gameId + "&returnPolicy=PlaceHolder&size=150x150&format=Png&isCircular=false";
		using JsonDocument jsonDocument = JsonDocument.Parse(await _httpClient.GetStringAsync(requestUri).ConfigureAwait(continueOnCapturedContext: false));
		JsonElement property = jsonDocument.RootElement.GetProperty("data");
		if (property.GetArrayLength() > 0 && property[0].TryGetProperty("imageUrl", out var value))
		{
			return value.GetString();
		}
		return null;
	}

	private void UpdateCleanerItems()
	{
		App.Settings.Prop.CleanerDirectories = new List<string>(CleanerItems);
	}
}
