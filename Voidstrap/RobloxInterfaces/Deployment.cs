using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Voidstrap.Enums;
using Voidstrap.Exceptions;
using Voidstrap.Models.APIs.Roblox;
using Voidstrap.Utility;

namespace Voidstrap.RobloxInterfaces;

public static class Deployment
{
	public const string DefaultChannel = "production";

	private const string VersionStudioHash = "version-012732894899482c";

	public static readonly HashSet<HttpStatusCode?> BadChannelCodes = new HashSet<HttpStatusCode?>
	{
		HttpStatusCode.Unauthorized,
		HttpStatusCode.Forbidden,
		HttpStatusCode.NotFound
	};

	private static readonly ConcurrentDictionary<string, ClientVersion> ClientVersionCache = new ConcurrentDictionary<string, ClientVersion>();

	private static readonly Dictionary<string, int> BaseUrls = new Dictionary<string, int>
	{
		{ "https://setup.rbxcdn.com", 0 },
		{ "https://setup-aws.rbxcdn.com", 2 },
		{ "https://setup-ak.rbxcdn.com", 2 },
		{ "https://roblox-setup.cachefly.net", 2 },
		{ "https://s3.amazonaws.com/setup.roblox.com", 4 }
	};

	public static string Channel { get; set; } = App.Settings.Prop.Channel;

	public static string BinaryType { get; set; } = "WindowsPlayer";

	public static bool IsDefaultChannel => string.Equals(Channel, "production", StringComparison.OrdinalIgnoreCase);

	public static string BaseUrl { get; private set; } = string.Empty;

	private static async Task<string?> TestConnection(string url, int delaySeconds, CancellationToken token)
	{
		string logIdent = "Deployment::TestConnection<" + url + ">";
		try
		{
			await Task.Delay(delaySeconds * 1000, token);
			App.Logger.WriteLine(logIdent, "Connecting...");
			using HttpResponseMessage response = await App.HttpClient.GetAsync(url + "/versionStudio", token);
			response.EnsureSuccessStatusCode();
			string text = await response.Content.ReadAsStringAsync(token);
			if (!string.Equals(text.Trim(), "version-012732894899482c", StringComparison.Ordinal))
			{
				throw new InvalidHTTPResponseException("Expected version-012732894899482c, got " + text);
			}
			return url;
		}
		catch (Exception ex) when (!(ex is OperationCanceledException))
		{
			App.Logger.WriteException(logIdent, ex);
			return null;
		}
	}

	public static async Task<Exception?> InitializeConnectivity()
	{
		CancellationTokenSource cts = new CancellationTokenSource();
		try
		{
			List<Task<string>> tasks = BaseUrls.Select<KeyValuePair<string, int>, Task<string>>((KeyValuePair<string, int> entry) => TestConnection(entry.Key, entry.Value, cts.Token)).ToList();
			App.Logger.WriteLine("Deployment::InitializeConnectivity", "Testing connectivity...");
			while (tasks.Any() && string.IsNullOrEmpty(BaseUrl))
			{
				Task<string> task = await Task.WhenAny(tasks);
				tasks.Remove(task);
				string text = await task;
				if (!string.IsNullOrEmpty(text))
				{
					BaseUrl = text;
					cts.Cancel();
				}
			}
			if (string.IsNullOrEmpty(BaseUrl))
			{
				return new Exception("Failed to connect to any setup mirrors.");
			}
			App.Logger.WriteLine("Deployment::InitializeConnectivity", "Using base URL: " + BaseUrl);
			return null;
		}
		finally
		{
			if (cts != null)
			{
				((IDisposable)cts).Dispose();
			}
		}
	}

	public static string GetLocation(string resource)
	{
		string text = BaseUrl;
		if (!IsDefaultChannel)
		{
			string text2 = (ApplicationSettings.GetSettings("PCClientBootstrapper", Channel).Get<bool>("FFlagReplaceChannelNameForDownload") ? "common" : Channel.ToLowerInvariant());
			text = text + "/channel/" + text2;
		}
		return text + resource;
	}

	public static async Task<ClientVersion> GetInfo(string? inputChannel = null)
	{
		string text = (string.IsNullOrEmpty(inputChannel) ? Channel : inputChannel);
		bool isDefault = string.Equals(text, "production", StringComparison.OrdinalIgnoreCase);
		App.Logger.WriteLine("Deployment::GetInfo", "Fetching deploy info for channel " + text);
		string cacheKey = text + "-" + BinaryType;
		if (ClientVersionCache.TryGetValue(cacheKey, out ClientVersion value))
		{
			App.Logger.WriteLine("Deployment::GetInfo", "Using cached deploy info");
			return value;
		}
		string path = (isDefault ? ("/v2/client-version/" + BinaryType) : ("/v2/client-version/" + BinaryType + "/channel/" + text));
		ClientVersion clientVersion;
		try
		{
			clientVersion = await Http.GetJson<ClientVersion>("https://clientsettingscdn.roblox.com" + path);
		}
		catch (HttpRequestException ex) when (!isDefault && BadChannelCodes.Contains(ex.StatusCode))
		{
			throw new InvalidChannelException(ex.StatusCode);
		}
		catch (Exception ex2)
		{
			App.Logger.WriteLine("Deployment::GetInfo", "Fallback to clientsettings.roblox.com");
			App.Logger.WriteException("Deployment::GetInfo", ex2);
			try
			{
				clientVersion = await Http.GetJson<ClientVersion>("https://clientsettings.roblox.com" + path);
			}
			catch (HttpRequestException ex3) when (!isDefault && BadChannelCodes.Contains(ex3.StatusCode))
			{
				throw new InvalidChannelException(ex3.StatusCode);
			}
		}
		if (!isDefault)
		{
			ClientVersion clientVersion2 = await GetInfo("production");
			if (Utilities.CompareVersions(clientVersion.Version, clientVersion2.Version) == VersionComparison.LessThan)
			{
				clientVersion.IsBehindDefaultChannel = true;
			}
		}
		ClientVersionCache.TryAdd(cacheKey, clientVersion);
		return clientVersion;
	}

	public static async Task<(string luaPackagesZip, string extraTexturesZip, string contentTexturesZip, string versionHash, string version)> DownloadForModGenerator(bool overwrite = false)
	{
		try
		{
			ClientVersion clientVersion = await Http.GetJson<ClientVersion>("https://clientsettingscdn.roblox.com/v2/client-version/WindowsStudio64");
			if (string.IsNullOrEmpty(clientVersion.VersionGuid) || !clientVersion.VersionGuid.StartsWith("version-"))
			{
				throw new InvalidHTTPResponseException("Invalid clientVersionUpload from Roblox API.");
			}
			string versionHash = clientVersion.VersionGuid.Substring("version-".Length);
			string version = clientVersion.Version;
			string text = Path.Combine(Path.GetTempPath(), "Voidstrap");
			Directory.CreateDirectory(text);
			string url = "https://setup.rbxcdn.com/version-" + versionHash + "-extracontent-luapackages.zip";
			string extraTexturesUrl = "https://setup.rbxcdn.com/version-" + versionHash + "-extracontent-textures.zip";
			string contentTexturesUrl = "https://setup.rbxcdn.com/version-" + versionHash + "-content-textures2.zip";
			string luaPackagesZip = Path.Combine(text, "extracontent-luapackages-" + versionHash + ".zip");
			string extraTexturesZip = Path.Combine(text, "extracontent-textures-" + versionHash + ".zip");
			string contentTexturesZip = Path.Combine(text, "content-textures2-" + versionHash + ".zip");
			luaPackagesZip = await DownloadFile(url, luaPackagesZip);
			extraTexturesZip = await DownloadFile(extraTexturesUrl, extraTexturesZip);
			contentTexturesZip = await DownloadFile(contentTexturesUrl, contentTexturesZip);
			App.Logger.WriteLine("Deployment::DownloadForModGenerator", "Downloaded completed for version " + versionHash + ". Zip files were not deleted.");
			return (luaPackagesZip: luaPackagesZip, extraTexturesZip: extraTexturesZip, contentTexturesZip: contentTexturesZip, versionHash: versionHash, version: version);
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("Deployment::DownloadForModGenerator", ex);
			throw;
		}
		async Task<string> DownloadFile(string text2, string path)
		{
			if (File.Exists(path))
			{
				if (!overwrite)
				{
					try
					{
						if (new FileInfo(path).Length > 0)
						{
							App.Logger.WriteLine("Deployment::DownloadForModGenerator", "Zip already exists and will be reused: " + path);
							return path;
						}
						App.Logger.WriteLine("Deployment::DownloadForModGenerator", "Zip exists but is empty: " + path + ". Will re-download.");
						File.Delete(path);
					}
					catch (Exception ex2)
					{
						App.Logger.WriteException("Deployment::DownloadForModGenerator", ex2);
						try
						{
							File.Delete(path);
						}
						catch
						{
						}
					}
				}
				else
				{
					try
					{
						App.Logger.WriteLine("Deployment::DownloadForModGenerator", "Overwrite requested — deleting existing zip: " + path);
						File.Delete(path);
					}
					catch (Exception ex3)
					{
						App.Logger.WriteException("Deployment::DownloadForModGenerator", ex3);
					}
				}
			}
			App.Logger.WriteLine("Deployment::DownloadForModGenerator", "Downloading " + text2 + " -> " + path);
			using (HttpClient httpClient = new HttpClient
			{
				Timeout = TimeSpan.FromMinutes(5.0)
			})
			{
				using HttpResponseMessage response = await httpClient.GetAsync(text2, HttpCompletionOption.ResponseHeadersRead);
				response.EnsureSuccessStatusCode();
				using FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
				await response.Content.CopyToAsync(fs);
			}
			App.Logger.WriteLine("Deployment::DownloadForModGenerator", "Saved file to " + path);
			return path;
		}
	}
}
