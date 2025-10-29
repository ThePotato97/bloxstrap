using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Voidstrap.UI.ViewModels.Settings;

public sealed class NewsViewModel : ObservableObject, IDisposable
{
	private readonly HttpClient _http;

	private readonly SemaphoreSlim _loadLock = new SemaphoreSlim(1, 1);

	private readonly DispatcherTimer _timer;

	private CancellationTokenSource _cts = new CancellationTokenSource();

	private const string FeedUrl = "https://raw.githubusercontent.com/KloBraticc/VoidstrapNews-/main/news.json";

	[ObservableProperty]
	private ObservableCollection<NewsItem> newsItems = new ObservableCollection<NewsItem>();

	[ObservableProperty]
	private string lastUpdatedText = "Loading...";

	[ObservableProperty]
	private bool isLoading = true;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	private RelayCommand<string?>? openUrlCommand;

	private static string BasePath => Paths.Base;

	private string CachePath => Path.Combine(BasePath, "news_cache.json");

	private string ETagPath => Path.Combine(BasePath, "news_cache.etag");

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public ObservableCollection<NewsItem> NewsItems
	{
		get
		{
			return newsItems;
		}
		[MemberNotNull("newsItems")]
		set
		{
			if (!EqualityComparer<ObservableCollection<NewsItem>>.Default.Equals(newsItems, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.NewsItems);
				newsItems = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.NewsItems);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string LastUpdatedText
	{
		get
		{
			return lastUpdatedText;
		}
		[MemberNotNull("lastUpdatedText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(lastUpdatedText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.LastUpdatedText);
				lastUpdatedText = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.LastUpdatedText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsLoading
	{
		get
		{
			return isLoading;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(isLoading, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsLoading);
				isLoading = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsLoading);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string?> OpenUrlCommand => openUrlCommand ?? (openUrlCommand = new RelayCommand<string>(OpenUrl));

	public NewsViewModel()
	{
		Directory.CreateDirectory(BasePath);
		HttpClientHandler handler = new HttpClientHandler
		{
			AutomaticDecompression = (DecompressionMethods.GZip | DecompressionMethods.Deflate)
		};
		_http = new HttpClient(handler)
		{
			Timeout = TimeSpan.FromSeconds(8.0)
		};
		_http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Voidstrap", "1.0"));
		SafeRefreshAsync();
		_timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(30.0)
		};
		_timer.Tick += async delegate
		{
			await SafeRefreshAsync();
		};
		_timer.Start();
	}

	[RelayCommand]
	private void OpenUrl(string? url)
	{
		if (string.IsNullOrWhiteSpace(url) || !Uri.IsWellFormedUriString(url, UriKind.Absolute))
		{
			return;
		}
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = url,
				UseShellExecute = true
			});
		}
		catch (Exception)
		{
		}
	}

	private async Task SafeRefreshAsync()
	{
		if (!(await _loadLock.WaitAsync(0)))
		{
			return;
		}
		_cts.Cancel();
		_cts.Dispose();
		_cts = new CancellationTokenSource();
		try
		{
			await LoadNewsAsync(_cts.Token);
		}
		catch (OperationCanceledException)
		{
		}
		finally
		{
			_loadLock.Release();
		}
	}

	private async Task LoadNewsAsync(CancellationToken ct)
	{
		try
		{
			await SetLoadingAsync(value: true, "Loading...");
			string json = null;
			bool fromCache = false;
			try
			{
				using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, "https://raw.githubusercontent.com/KloBraticc/VoidstrapNews-/main/news.json");
				if (File.Exists(ETagPath))
				{
					string text = await SafeReadAllTextAsync(ETagPath, ct);
					if (!string.IsNullOrWhiteSpace(text))
					{
						req.Headers.TryAddWithoutValidation("If-None-Match", text.Trim());
					}
				}
				using HttpResponseMessage resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
				if (resp.StatusCode == HttpStatusCode.NotModified && File.Exists(CachePath))
				{
					json = await SafeReadAllTextAsync(CachePath, ct);
					fromCache = true;
				}
				else
				{
					resp.EnsureSuccessStatusCode();
					json = await resp.Content.ReadAsStringAsync(ct);
					await SafeWriteAllTextAsync(CachePath, json, ct);
					if (resp.Headers.ETag != null)
					{
						await SafeWriteAllTextAsync(ETagPath, resp.Headers.ETag.ToString(), ct);
					}
				}
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception ex2)
			{
				_ = ex2;
				if (File.Exists(CachePath))
				{
					json = await SafeReadAllTextAsync(CachePath, ct);
					fromCache = true;
				}
			}
			if (string.IsNullOrWhiteSpace(json))
			{
				throw new InvalidOperationException("No news data available (network and cache unavailable).");
			}
			List<NewsItem> items = ParseNews(json);
			foreach (NewsItem item in items)
			{
				ct.ThrowIfCancellationRequested();
				if (string.IsNullOrWhiteSpace(item.ImageUrl) || !Uri.TryCreate(item.ImageUrl, UriKind.Absolute, out Uri result))
				{
					continue;
				}
				string path = SanitizeFileName(Path.GetFileName(result.LocalPath) ?? $"img_{Guid.NewGuid():N}.bin");
				string localPath = Path.Combine(BasePath, path);
				try
				{
					if (!File.Exists(localPath) && !fromCache)
					{
						await SafeWriteAllBytesAsync(localPath, await _http.GetByteArrayAsync(result, ct), ct);
					}
					if (File.Exists(localPath))
					{
						BitmapImage bitmapImage = LoadLocalImage(localPath);
						if (bitmapImage != null)
						{
							item.Image = bitmapImage;
						}
					}
				}
				catch (Exception)
				{
				}
			}
			await OnUiAsync(delegate
			{
				NewsItems.Clear();
				foreach (NewsItem item2 in items.OrderByDescending((NewsItem i) => i.Date))
				{
					NewsItems.Add(item2);
				}
				LastUpdatedText = $"Last updated: {DateTime.Now:G}";
				IsLoading = false;
			});
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex5)
		{
			Exception ex6 = ex5;
			await OnUiAsync(delegate
			{
				NewsItems.Clear();
				NewsItems.Add(new NewsItem
				{
					Title = "Failed to load news",
					Date = DateTime.Now,
					Content = ex6.Message
				});
				LastUpdatedText = $"Last checked: {DateTime.Now:G} (failed)";
				IsLoading = false;
			});
		}
	}

	private static List<NewsItem> ParseNews(string json)
	{
		try
		{
			JToken jToken = JToken.Parse(json);
			JArray jArray3;
			if (!(jToken is JArray jArray))
			{
				if (!(jToken is JObject jObject) || !jObject.TryGetValue("items", StringComparison.OrdinalIgnoreCase, out JToken value) || !(value is JArray jArray2))
				{
					throw new FormatException("Unexpected news format.");
				}
				jArray3 = jArray2;
			}
			else
			{
				jArray3 = jArray;
			}
			JArray jArray4 = jArray3;
			JsonSerializerSettings settings = new JsonSerializerSettings
			{
				MissingMemberHandling = MissingMemberHandling.Ignore,
				NullValueHandling = NullValueHandling.Ignore
			};
			return (jArray4.ToObject<NewsItemDto[]>(JsonSerializer.Create(settings)) ?? Array.Empty<NewsItemDto>()).Select((NewsItemDto d) => new NewsItem
			{
				Title = (d.Title?.Trim() ?? "Untitled"),
				Content = (d.Content?.Trim() ?? string.Empty),
				Date = ParseDate(d.Date),
				ImageUrl = (d.ImageUrl?.Trim() ?? string.Empty)
			}).ToList();
		}
		catch (Exception)
		{
			throw;
		}
		static DateTime ParseDate(string? s)
		{
			if (!DateTime.TryParse(s, null, DateTimeStyles.AdjustToUniversal, out var result))
			{
				return DateTime.MinValue;
			}
			return result.ToLocalTime();
		}
	}

	private static string SanitizeFileName(string fileName)
	{
		char[] invalid = Path.GetInvalidFileNameChars();
		return string.Concat(fileName.Select((char c) => (!invalid.Contains(c)) ? c : '_'));
	}

	private static async Task<string> SafeReadAllTextAsync(string path, CancellationToken ct)
	{
		using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		using StreamReader sr = new StreamReader(fs);
		ct.ThrowIfCancellationRequested();
		return await sr.ReadToEndAsync();
	}

	private static async Task SafeWriteAllTextAsync(string path, string content, CancellationToken ct)
	{
		using FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
		using StreamWriter sw = new StreamWriter(fs);
		ct.ThrowIfCancellationRequested();
		await sw.WriteAsync(content.AsMemory(), ct);
	}

	private static async Task SafeWriteAllBytesAsync(string path, byte[] content, CancellationToken ct)
	{
		using FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
		ct.ThrowIfCancellationRequested();
		await fs.WriteAsync(content.AsMemory(0, content.Length), ct);
	}

	private static BitmapImage? LoadLocalImage(string path)
	{
		try
		{
			using MemoryStream streamSource = new MemoryStream(File.ReadAllBytes(path));
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
			bitmapImage.StreamSource = streamSource;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			return bitmapImage;
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static Task OnUiAsync(Action action)
	{
		Dispatcher dispatcher = Application.Current?.Dispatcher;
		if (dispatcher != null)
		{
			return dispatcher.InvokeAsync(action).Task;
		}
		action();
		return Task.CompletedTask;
	}

	private Task SetLoadingAsync(bool value, string? text = null)
	{
		return OnUiAsync(delegate
		{
			IsLoading = value;
			if (!string.IsNullOrWhiteSpace(text))
			{
				LastUpdatedText = text;
			}
		});
	}

	public void Dispose()
	{
		try
		{
			_timer.Stop();
			_cts.Cancel();
			_http.Dispose();
			_cts.Dispose();
			_loadLock.Dispose();
		}
		catch (Exception)
		{
		}
	}
}
