using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Voidstrap.Exceptions;
using Voidstrap.Models.APIs.Roblox;
using Voidstrap.RobloxInterfaces;

namespace Voidstrap.UI.ViewModels.Dialogs;

public class ChannelListsViewModel : NotifyPropertyChangedViewModel
{
	private class CacheMeta
	{
		public DateTime LastUpdatedUtc { get; set; }
	}

	private static readonly string[] ChannelsJsonUrls = new string[2] { "https://raw.githubusercontent.com/SCR00M/gsagsssssssagdsgadgsgds/refs/heads/main/Channels.json", "https://raw.githubusercontent.com/KloBraticc/Voidstrap-Roblox-Channels/main/Channels.json" };

	private readonly Dictionary<string, ClientVersion> _channelInfoCache = new Dictionary<string, ClientVersion>();

	private static readonly string CacheFilePath = Path.Combine(Paths.Cache, "channelCache.json");

	private static readonly string CacheMetaFilePath = Path.Combine(Paths.Cache, "channelCacheMeta.json");

	private const int CacheExpiryHours = 24;

	private DateTime _lastCacheUpdate = DateTime.MinValue;

	private bool _isLoading;

	public ObservableCollection<DeployInfoDisplay> Channels { get; } = new ObservableCollection<DeployInfoDisplay>();

	public ICommand RefreshCommand { get; }

	public bool IsLoading
	{
		get
		{
			return _isLoading;
		}
		set
		{
			if (_isLoading != value)
			{
				_isLoading = value;
				OnPropertyChanged("IsLoading");
			}
		}
	}

	public ChannelListsViewModel()
	{
		RefreshCommand = new RelayCommand(async delegate
		{
			await ForceRefreshAsync();
		});
		InitializeAsync();
	}

	private async Task InitializeAsync()
	{
		await LoadCacheMetaAsync();
		await LoadCacheFromDiskAsync();
		Application.Current.Dispatcher.Invoke(delegate
		{
			Channels.Clear();
			foreach (KeyValuePair<string, ClientVersion> item in _channelInfoCache.OrderBy<KeyValuePair<string, ClientVersion>, string>((KeyValuePair<string, ClientVersion> k) => k.Key))
			{
				Channels.Add(new DeployInfoDisplay
				{
					ChannelName = item.Key,
					Version = item.Value.Version,
					VersionGuid = item.Value.VersionGuid
				});
			}
		});
		if (DateTime.UtcNow - _lastCacheUpdate > TimeSpan.FromHours(24.0))
		{
			await RefreshAsync();
		}
	}

	private async Task ForceRefreshAsync()
	{
		await RefreshAsync();
	}

	public async Task RefreshAsync()
	{
		if (IsLoading)
		{
			return;
		}
		IsLoading = true;
		try
		{
			using HttpClient client = new HttpClient();
			string json = null;
			string[] channelsJsonUrls = ChannelsJsonUrls;
			foreach (string url in channelsJsonUrls)
			{
				try
				{
					json = await client.GetStringAsync(url);
					if (!string.IsNullOrWhiteSpace(json))
					{
						App.Logger.WriteLine("ChannelListsViewModel::RefreshAsync", "Successfully fetched channel data from " + url);
						break;
					}
				}
				catch (HttpRequestException ex)
				{
					App.Logger.WriteLine("ChannelListsViewModel::RefreshAsync", "Failed to fetch from " + url + ": " + ex.Message);
				}
				catch (Exception ex2)
				{
					App.Logger.WriteLine("ChannelListsViewModel::RefreshAsync", "Unexpected error on " + url + ": " + ex2.Message);
				}
			}
			if (string.IsNullOrWhiteSpace(json))
			{
				App.Logger.WriteLine("ChannelListsViewModel::RefreshAsync", "All URLs failed to fetch channel data.");
				return;
			}
			string[] array = JsonSerializer.Deserialize<string[]>(json);
			if (array == null)
			{
				return;
			}
			SemaphoreSlim semaphore = new SemaphoreSlim(20);
			Dictionary<string, ClientVersion> tempCache = new Dictionary<string, ClientVersion>();
			List<Task> tasks = new List<Task>();
			channelsJsonUrls = array;
			foreach (string channel in channelsJsonUrls)
			{
				await semaphore.WaitAsync();
				Task item = Task.Run(async delegate
				{
					try
					{
						ClientVersion value = await Deployment.GetInfo(channel);
						lock (tempCache)
						{
							tempCache[channel] = value;
						}
					}
					catch (InvalidChannelException)
					{
					}
					catch
					{
					}
					finally
					{
						semaphore.Release();
					}
				});
				tasks.Add(item);
			}
			await Task.WhenAll(tasks);
			lock (_channelInfoCache)
			{
				_channelInfoCache.Clear();
				foreach (KeyValuePair<string, ClientVersion> item2 in tempCache)
				{
					_channelInfoCache[item2.Key] = item2.Value;
				}
			}
			Application.Current.Dispatcher.Invoke(delegate
			{
				Channels.Clear();
				foreach (KeyValuePair<string, ClientVersion> item3 in _channelInfoCache.OrderBy<KeyValuePair<string, ClientVersion>, string>((KeyValuePair<string, ClientVersion> k) => k.Key))
				{
					Channels.Add(new DeployInfoDisplay
					{
						ChannelName = item3.Key,
						Version = item3.Value.Version,
						VersionGuid = item3.Value.VersionGuid
					});
				}
			});
			_lastCacheUpdate = DateTime.UtcNow;
			await SaveCacheToDiskAsync();
			await SaveCacheMetaAsync();
		}
		catch (Exception ex3)
		{
			App.Logger.WriteLine("ChannelListsViewModel::RefreshAsync", "Failed to refresh channels: " + ex3.Message);
		}
		finally
		{
			IsLoading = false;
		}
	}

	private async Task SaveCacheToDiskAsync()
	{
		try
		{
			string directoryName = Path.GetDirectoryName(CacheFilePath);
			if (!Directory.Exists(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			string contents;
			lock (_channelInfoCache)
			{
				contents = JsonSerializer.Serialize(_channelInfoCache);
			}
			await File.WriteAllTextAsync(CacheFilePath, contents);
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine("ChannelListsViewModel::SaveCacheToDisk", "Failed to save cache: " + ex.Message);
		}
	}

	private async Task LoadCacheFromDiskAsync()
	{
		try
		{
			if (!File.Exists(CacheFilePath))
			{
				return;
			}
			Dictionary<string, ClientVersion> dictionary = JsonSerializer.Deserialize<Dictionary<string, ClientVersion>>(await File.ReadAllTextAsync(CacheFilePath));
			if (dictionary == null)
			{
				return;
			}
			lock (_channelInfoCache)
			{
				_channelInfoCache.Clear();
				foreach (KeyValuePair<string, ClientVersion> item in dictionary)
				{
					_channelInfoCache[item.Key] = item.Value;
				}
			}
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine("ChannelListsViewModel::LoadCacheFromDisk", "Failed to load cache: " + ex.Message);
		}
	}

	private async Task SaveCacheMetaAsync()
	{
		try
		{
			string directoryName = Path.GetDirectoryName(CacheMetaFilePath);
			if (!Directory.Exists(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			string contents = JsonSerializer.Serialize(new CacheMeta
			{
				LastUpdatedUtc = _lastCacheUpdate
			});
			await File.WriteAllTextAsync(CacheMetaFilePath, contents);
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine("ChannelListsViewModel::SaveCacheMeta", "Failed to save cache meta: " + ex.Message);
		}
	}

	private async Task LoadCacheMetaAsync()
	{
		try
		{
			if (File.Exists(CacheMetaFilePath))
			{
				CacheMeta cacheMeta = JsonSerializer.Deserialize<CacheMeta>(await File.ReadAllTextAsync(CacheMetaFilePath));
				if (cacheMeta != null)
				{
					_lastCacheUpdate = cacheMeta.LastUpdatedUtc;
				}
			}
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine("ChannelListsViewModel::LoadCacheMeta", "Failed to load cache meta: " + ex.Message);
		}
	}
}
