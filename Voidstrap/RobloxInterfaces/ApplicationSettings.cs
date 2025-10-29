using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Voidstrap.Models.APIs.Roblox;

namespace Voidstrap.RobloxInterfaces;

public class ApplicationSettings
{
	private readonly string _applicationName;

	private readonly string _channelName;

	private bool _initialised;

	private Dictionary<string, string>? _flags;

	private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);

	private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, Lazy<ApplicationSettings>>> _cache = new ConcurrentDictionary<string, ConcurrentDictionary<string, Lazy<ApplicationSettings>>>();

	public static ApplicationSettings PCDesktopClient => GetSettings("PCDesktopClient");

	public static ApplicationSettings PCClientBootstrapper => GetSettings("PCClientBootstrapper");

	private ApplicationSettings(string applicationName, string channelName)
	{
		_applicationName = applicationName;
		_channelName = channelName;
	}

	private async Task FetchAsync()
	{
		if (_initialised)
		{
			return;
		}
		await _semaphore.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (_initialised)
			{
				return;
			}
			string logIdent = "ApplicationSettings::Fetch." + _applicationName + "." + _channelName;
			App.Logger.WriteLine(logIdent, "Fetching fast flags...");
			string path = "/v2/settings/application/" + _applicationName;
			if (!string.Equals(_channelName, "production", StringComparison.OrdinalIgnoreCase))
			{
				path = path + "/bucket/" + _channelName;
			}
			HttpResponseMessage response = null;
			string[] array = new string[3] { "https://clientsettingscdn.roblox.com", "https://clientsettings.roblox.com", "https://setup.rbxcdn.com" };
			Exception lastError = null;
			string[] array2 = array;
			foreach (string baseUrl in array2)
			{
				string text = baseUrl + path;
				try
				{
					App.Logger.WriteLine(logIdent, "Trying " + text);
					response = await App.HttpClient.GetAsync(text).ConfigureAwait(continueOnCapturedContext: false);
					if ((response.StatusCode == HttpStatusCode.BadRequest || response.StatusCode == HttpStatusCode.NotFound) && (await response.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false)).Contains("bucket name is invalid", StringComparison.OrdinalIgnoreCase))
					{
						App.Logger.WriteLine(logIdent, "Invalid bucket '" + _channelName + "'. Falling back to default channel...");
						path = "/v2/settings/application/" + _applicationName;
						continue;
					}
					response.EnsureSuccessStatusCode();
				}
				catch (HttpRequestException ex)
				{
					lastError = ex;
					App.Logger.WriteLine(logIdent, "Error contacting " + baseUrl + ": " + ex.Message);
					continue;
				}
				break;
			}
			if (response == null)
			{
				throw new Exception("All configuration sources failed.", lastError);
			}
			using (response)
			{
				string obj = await response.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false);
				if (string.IsNullOrWhiteSpace(obj))
				{
					throw new Exception("Empty response from configuration endpoint.");
				}
				ClientFlagSettings clientFlagSettings = JsonSerializer.Deserialize<ClientFlagSettings>(obj);
				if (clientFlagSettings?.ApplicationSettings == null)
				{
					throw new Exception("Deserialized ApplicationSettings is null!");
				}
				_flags = clientFlagSettings.ApplicationSettings;
				_initialised = true;
				App.Logger.WriteLine(logIdent, $"Fetched {_flags.Count} fast flags successfully.");
			}
		}
		finally
		{
			_semaphore.Release();
		}
	}

	public async Task<T?> GetAsync<T>(string name)
	{
		await FetchAsync().ConfigureAwait(continueOnCapturedContext: false);
		if (_flags == null || !_flags.TryGetValue(name, out string value))
		{
			return default(T);
		}
		try
		{
			TypeConverter converter = TypeDescriptor.GetConverter(typeof(T));
			if (converter != null && converter.CanConvertFrom(typeof(string)))
			{
				return (T)converter.ConvertFromInvariantString(value);
			}
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ApplicationSettings::GetAsync", ex);
		}
		return default(T);
	}

	public T? Get<T>(string name)
	{
		return GetAsync<T>(name).ConfigureAwait(continueOnCapturedContext: false).GetAwaiter().GetResult();
	}

	public static ApplicationSettings GetSettings(string applicationName, string channelName = "production", bool shouldCache = true)
	{
		channelName = channelName.ToLowerInvariant();
		if (!shouldCache)
		{
			return new ApplicationSettings(applicationName, channelName);
		}
		return _cache.GetOrAdd(applicationName, (string _) => new ConcurrentDictionary<string, Lazy<ApplicationSettings>>()).GetOrAdd(channelName, (string _) => new Lazy<ApplicationSettings>(() => new ApplicationSettings(applicationName, channelName))).Value;
	}
}
