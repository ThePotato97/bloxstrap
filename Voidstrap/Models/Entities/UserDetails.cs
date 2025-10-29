using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Voidstrap.Exceptions;
using Voidstrap.Models.APIs.Roblox;
using Voidstrap.Models.RobloxApi;
using Voidstrap.Utility;

namespace Voidstrap.Models.Entities;

public class UserDetails
{
	private static readonly List<UserDetails> _cache = new List<UserDetails>();

	private static readonly object _cacheLock = new object();

	public GetUserResponse Data { get; private set; }

	public ThumbnailResponse Thumbnail { get; private set; }

	public static async Task<UserDetails> Fetch(long id)
	{
		lock (_cacheLock)
		{
			UserDetails userDetails = _cache.FirstOrDefault(delegate(UserDetails x)
			{
				GetUserResponse data = x.Data;
				return data != null && data.Id == id;
			});
			if (userDetails != null)
			{
				return userDetails;
			}
		}
		GetUserResponse userResponse = (await Http.GetJson<GetUserResponse>($"https://users.roblox.com/v1/users/{id}")) ?? throw new InvalidHTTPResponseException($"Failed to fetch user details for ID {id}");
		ApiArrayResponse<ThumbnailResponse> apiArrayResponse = await Http.GetJson<ApiArrayResponse<ThumbnailResponse>>($"https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds={id}&size=180x180&format=Png&isCircular=false");
		if (apiArrayResponse?.Data == null || !apiArrayResponse.Data.Any())
		{
			throw new InvalidHTTPResponseException($"Failed to fetch avatar thumbnail for ID {id}");
		}
		UserDetails userDetails2 = new UserDetails
		{
			Data = userResponse,
			Thumbnail = apiArrayResponse.Data.First()
		};
		lock (_cacheLock)
		{
			_cache.Add(userDetails2);
		}
		return userDetails2;
	}
}
