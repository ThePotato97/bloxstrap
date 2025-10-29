using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Voidstrap.Utility;

internal static class Http
{
	public static async Task<T> GetJson<T>(string url)
	{
		return await GetJson<T>(url, CancellationToken.None);
	}

	public static async Task<T> GetJson<T>(string url, CancellationToken token)
	{
		HttpResponseMessage obj = await App.HttpClient.GetAsync(url, token);
		obj.EnsureSuccessStatusCode();
		return JsonSerializer.Deserialize<T>(await obj.Content.ReadAsStringAsync(token));
	}

	public static async Task<T?> PostJson<T>(string url, object body, CancellationToken token = default(CancellationToken))
	{
		string content = JsonSerializer.Serialize(body);
		using StringContent content2 = new StringContent(content, Encoding.UTF8, "application/json");
		using HttpResponseMessage response = await App.HttpClient.PostAsync(url, content2, token);
		response.EnsureSuccessStatusCode();
		return JsonSerializer.Deserialize<T>(await response.Content.ReadAsStringAsync(token));
	}

	public static async Task<string> GetString(string url, CancellationToken token = default(CancellationToken))
	{
		HttpResponseMessage obj = await App.HttpClient.GetAsync(url, token);
		obj.EnsureSuccessStatusCode();
		return await obj.Content.ReadAsStringAsync(token);
	}
}
