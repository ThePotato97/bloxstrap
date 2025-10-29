using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Voidstrap.AppData;
using Voidstrap.Enums;
using Voidstrap.Exceptions;
using Voidstrap.Extensions;
using Voidstrap.Models.APIs;
using Voidstrap.Resources;
using Voidstrap.UI;
using Voidstrap.Utility;

namespace Voidstrap.Models.Entities;

public class ActivityData
{
	public class UserLog
	{
		public string UserId { get; set; } = "Unknown";

		public string Username { get; set; } = "Unknown";

		public string Type { get; set; } = "Unknown";

		public DateTime Time { get; set; } = DateTime.Now;
	}

	public class UserMessage
	{
		public string Message { get; set; } = "Unknown";

		public DateTime Time { get; set; } = DateTime.Now;
	}

	private long _universeId;

	public ActivityData? RootActivity;

	private SemaphoreSlim serverQuerySemaphore = new SemaphoreSlim(1, 1);

	public long UniverseId
	{
		get
		{
			return _universeId;
		}
		set
		{
			_universeId = value;
			Voidstrap.Models.Entities.UniverseDetails.LoadFromCache(value);
		}
	}

	public string DisplayTimeJoined { get; private set; } = "Unknown";

	public string DisplayTimeLeft { get; private set; } = "Unknown";

	public string ServerStatus { get; private set; } = "Offline";

	public long PlaceId { get; set; }

	public string JobId { get; set; } = string.Empty;

	public string AccessCode { get; set; } = string.Empty;

	public long UserId { get; set; }

	public string MachineAddress { get; set; } = string.Empty;

	public bool MachineAddressValid
	{
		get
		{
			if (!string.IsNullOrEmpty(MachineAddress))
			{
				return !MachineAddress.StartsWith("10.");
			}
			return false;
		}
	}

	public bool IsTeleport { get; set; }

	public ServerType ServerType { get; set; }

	public DateTime TimeJoined { get; set; }

	public DateTime? TimeLeft { get; set; }

	public string RPCLaunchData { get; set; } = string.Empty;

	public UniverseDetails? UniverseDetails { get; set; }

	public string GameHistoryDescription
	{
		get
		{
			string text = string.Format("{0} • {1} {2} {3}", UniverseDetails?.Data.Creator.Name ?? "Unknown", TimeJoined.ToString("t"), Locale.CurrentCulture.Name.StartsWith("ja") ? '~' : '-', TimeLeft?.ToString("t") ?? "?");
			if (ServerType != ServerType.Public)
			{
				text = text + " • " + ServerType.ToTranslatedString();
			}
			return text;
		}
	}

	public ICommand RejoinServerCommand => new RelayCommand(RejoinServer);

	public Dictionary<int, UserLog> PlayerLogs { get; internal set; } = new Dictionary<int, UserLog>();

	public Dictionary<int, UserMessage> MessageLogs { get; internal set; } = new Dictionary<int, UserMessage>();

	public void ComputeDisplayTimes()
	{
		DisplayTimeJoined = ((TimeJoined != default(DateTime)) ? TimeJoined.ToString("yyyy-MM-dd HH:mm:ss") : "Unknown");
		bool flag = !TimeLeft.HasValue || (DateTime.Now - TimeLeft.Value).TotalHours < 24.0;
		DisplayTimeLeft = (TimeLeft.HasValue ? TimeLeft.Value.ToString("yyyy-MM-dd HH:mm:ss") : "Still Online");
		ServerStatus = (flag ? "Online" : "Offline");
	}

	public string GetInviteDeeplink(bool launchData = true)
	{
		string text = $"https://www.roblox.com/games/start?placeId={PlaceId}";
		text = ((ServerType != ServerType.Private) ? (text + "&gameInstanceId=" + JobId) : (text + "&accessCode=" + AccessCode));
		if (launchData && !string.IsNullOrEmpty(RPCLaunchData))
		{
			text = text + "&launchData=" + HttpUtility.UrlEncode(RPCLaunchData);
		}
		return text;
	}

	public async Task<string?> QueryServerLocation()
	{
		if (!MachineAddressValid)
		{
			throw new InvalidOperationException("Machine address is invalid (" + MachineAddress + ")");
		}
		await serverQuerySemaphore.WaitAsync();
		if (GlobalCache.ServerLocation.TryGetValue(MachineAddress, out string value))
		{
			serverQuerySemaphore.Release();
			return value;
		}
		string location = null;
		try
		{
			IPInfoResponse iPInfoResponse = await Http.GetJson<IPInfoResponse>("https://ipinfo.io/" + MachineAddress + "/json");
			if (string.IsNullOrEmpty(iPInfoResponse.Country))
			{
				throw new InvalidHTTPResponseException("Reported country was blank");
			}
			string text = CountryCodeToFlagEmoji(iPInfoResponse.Country);
			location = (string.IsNullOrEmpty(iPInfoResponse.City) ? (iPInfoResponse.Country + " " + text) : ((!(iPInfoResponse.City == iPInfoResponse.Region)) ? $"{iPInfoResponse.City}, {iPInfoResponse.Region}, {text}" : (iPInfoResponse.Region + ", " + text)));
			GlobalCache.ServerLocation[MachineAddress] = location;
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine("ActivityData::QueryServerLocation", "Failed to get server location for " + MachineAddress);
			App.Logger.WriteException("ActivityData::QueryServerLocation", ex);
			GlobalCache.ServerLocation[MachineAddress] = location;
			Frontend.ShowConnectivityDialog(string.Format(Strings.Dialog_Connectivity_UnableToConnect, "ipinfo.io"), Strings.ActivityWatcher_LocationQueryFailed, MessageBoxImage.Exclamation, ex);
		}
		finally
		{
			serverQuerySemaphore.Release();
		}
		return location;
	}

	private static string CountryCodeToFlagEmoji(string countryCode)
	{
		if (string.IsNullOrWhiteSpace(countryCode) || countryCode.Length != 2)
		{
			return string.Empty;
		}
		int offset = 127397;
		return string.Concat(from c in countryCode.ToUpper()
			select char.ConvertFromUtf32(c + offset));
	}

	public override string ToString()
	{
		return $"{PlaceId}/{JobId}";
	}

	private void RejoinServer()
	{
		Process.Start(new RobloxPlayerData().ExecutablePath, GetInviteDeeplink(launchData: false));
	}
}
