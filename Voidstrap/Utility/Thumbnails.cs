using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Voidstrap.Exceptions;
using Voidstrap.Models.APIs.Roblox;

namespace Voidstrap.Utility;

internal static class Thumbnails
{
	private const int RETRIES = 5;

	private const int RETRY_TIME_INCREMENT = 500;

	public static async Task<string?[]> GetThumbnailUrlsAsync(List<ThumbnailRequest> requests, CancellationToken token)
	{
		string?[] urls = new string[requests.Count];
		for (int i = 0; i < requests.Count; i++)
		{
			requests[i].RequestId = i.ToString();
		}
		ThumbnailResponse[] response = null;
		for (int attempt = 1; attempt <= 5; attempt++)
		{
			ThumbnailBatchResponse thumbnailBatchResponse = await PostWithRetriesAsync<ThumbnailBatchResponse>("https://thumbnails.roblox.com/v1/batch", requests, token);
			if (thumbnailBatchResponse == null)
			{
				throw new InvalidHTTPResponseException("Deserialised ThumbnailBatchResponse is null");
			}
			response = thumbnailBatchResponse.Data;
			if (response.All((ThumbnailResponse x) => x.State != "Pending"))
			{
				break;
			}
			if (attempt == 5)
			{
				App.Logger.WriteLine("Thumbnails::GetThumbnailUrlsAsync", "Ran out of retries");
			}
			else
			{
				await Task.Delay(500 * attempt, token);
			}
		}
		ThumbnailResponse[] array = response;
		foreach (ThumbnailResponse thumbnailResponse in array)
		{
			if (thumbnailResponse.State == "Pending")
			{
				App.Logger.WriteLine("Thumbnails::GetThumbnailUrlsAsync", $"{thumbnailResponse.TargetId} is still pending");
			}
			else if (thumbnailResponse.State == "Error")
			{
				App.Logger.WriteLine("Thumbnails::GetThumbnailUrlsAsync", $"{thumbnailResponse.TargetId} got error code {thumbnailResponse.ErrorCode} ({thumbnailResponse.ErrorMessage})");
			}
			else if (thumbnailResponse.State != "Completed")
			{
				App.Logger.WriteLine("Thumbnails::GetThumbnailUrlsAsync", $"{thumbnailResponse.TargetId} got \"{thumbnailResponse.State}\"");
			}
			urls[int.Parse(thumbnailResponse.RequestId)] = thumbnailResponse.ImageUrl;
		}
		return urls;
	}

	public static async Task<string?> GetThumbnailUrlAsync(ThumbnailRequest request, CancellationToken token)
	{
		request.RequestId = "0";
		ThumbnailResponse response = null;
		for (int attempt = 1; attempt <= 5; attempt++)
		{
			ThumbnailBatchResponse thumbnailBatchResponse = await PostWithRetriesAsync<ThumbnailBatchResponse>("https://thumbnails.roblox.com/v1/batch", new ThumbnailRequest[1] { request }, token);
			if (thumbnailBatchResponse == null)
			{
				throw new InvalidHTTPResponseException("Deserialised ThumbnailBatchResponse is null");
			}
			response = thumbnailBatchResponse.Data[0];
			if (response.State != "Pending")
			{
				break;
			}
			if (attempt == 5)
			{
				App.Logger.WriteLine("Thumbnails::GetThumbnailUrlAsync", "Ran out of retries");
			}
			else
			{
				await Task.Delay(500 * attempt, token);
			}
		}
		if (response.State == "Pending")
		{
			App.Logger.WriteLine("Thumbnails::GetThumbnailUrlAsync", $"{response.TargetId} is still pending");
		}
		else if (response.State == "Error")
		{
			App.Logger.WriteLine("Thumbnails::GetThumbnailUrlAsync", $"{response.TargetId} got error code {response.ErrorCode} ({response.ErrorMessage})");
		}
		else if (response.State != "Completed")
		{
			App.Logger.WriteLine("Thumbnails::GetThumbnailUrlAsync", $"{response.TargetId} got \"{response.State}\"");
		}
		return response.ImageUrl;
	}

	private static async Task<T?> PostWithRetriesAsync<T>(string url, object payload, CancellationToken token, int retries = 3)
	{
		for (int attempt = 1; attempt <= retries; attempt++)
		{
			try
			{
				HttpResponseMessage httpResponseMessage = await App.HttpClient.PostAsJsonAsync(url, payload, token);
				if (httpResponseMessage.IsSuccessStatusCode)
				{
					return await httpResponseMessage.Content.ReadFromJsonAsync<T>(token);
				}
			}
			catch (Exception ex)
			{
				App.Logger.WriteLine("Thumbnails::PostWithRetriesAsync", $"Attempt {attempt} failed: {ex.Message}");
			}
			await Task.Delay(500 * attempt, token);
		}
		return default(T);
	}
}
