using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DiscordRPC;
using DiscordRPC.Message;
using Voidstrap.Enums;
using Voidstrap.Models.Entities;
using Voidstrap.Models.VoidstrapRPC;

namespace Voidstrap.Integrations;

public class DiscordRichPresence : IDisposable
{
	private readonly DiscordRpcClient _rpcClient = new DiscordRpcClient("1005469189907173486");

	private readonly ActivityWatcher _activityWatcher;

	private readonly ConcurrentQueue<Message> _messageQueue = new ConcurrentQueue<Message>();

	private readonly SemaphoreSlim _updateLock = new SemaphoreSlim(1, 1);

	private DiscordRPC.RichPresence? _currentPresence;

	private DiscordRPC.RichPresence? _originalPresence;

	private bool _visible = true;

	private long? _previousPlaceId;

	private DateTime _lastPresenceUpdate = DateTime.MinValue;

	private readonly TimeSpan _updateCooldown = TimeSpan.FromSeconds(5.0);

	public DiscordRichPresence(ActivityWatcher activityWatcher)
	{
		_activityWatcher = activityWatcher;
		_activityWatcher.OnGameJoin += async delegate
		{
			await SetCurrentGameAsync();
		};
		_activityWatcher.OnGameLeave += async delegate
		{
			await SetCurrentGameAsync();
		};
		_activityWatcher.OnRPCMessage += delegate(object? _, Message message)
		{
			ProcessRPCMessage(message);
		};
		_rpcClient.OnReady += delegate(object _, ReadyMessage e)
		{
			App.Logger.WriteLine("DiscordRichPresence", $"Ready: {e.User} ({e.User.ID})");
		};
		_rpcClient.OnPresenceUpdate += delegate
		{
			App.Logger.WriteLine("DiscordRichPresence", "Presence updated");
		};
		_rpcClient.OnError += delegate(object _, ErrorMessage e)
		{
			App.Logger.WriteLine("DiscordRichPresence", "RPC Error: " + e.Message);
		};
		_rpcClient.OnConnectionEstablished += delegate
		{
			App.Logger.WriteLine("DiscordRichPresence", "Connected to Discord RPC");
		};
		_rpcClient.OnClose += delegate(object _, CloseMessage e)
		{
			App.Logger.WriteLine("DiscordRichPresence", $"Connection closed: {e.Reason} ({e.Code})");
			Task.Run(async delegate
			{
				await Task.Delay(3000);
				try
				{
					_rpcClient.Initialize();
					App.Logger.WriteLine("DiscordRichPresence", "Reinitialized Discord RPC after closure.");
				}
				catch (Exception ex)
				{
					App.Logger.WriteLine("DiscordRichPresence", "Failed to reinitialize RPC: " + ex.Message);
				}
			});
		};
		_rpcClient.Initialize();
	}

	public void ProcessRPCMessage(Message message, bool implicitUpdate = true)
	{
		if (message.Command != "SetRichPresence" && message.Command != "SetLaunchData")
		{
			return;
		}
		if (_currentPresence == null || _originalPresence == null)
		{
			_messageQueue.Enqueue(message);
			return;
		}
		if (message.Command == "SetLaunchData")
		{
			_currentPresence.Buttons = GetButtons();
		}
		else if (message.Command == "SetRichPresence")
		{
			if (!TryDeserializePresence(message.Data, out Voidstrap.Models.VoidstrapRPC.RichPresence presence))
			{
				return;
			}
			_currentPresence.Details = UpdateField(_currentPresence.Details, presence.Details, _originalPresence.Details, 128);
			_currentPresence.State = UpdateField(_currentPresence.State, presence.State, _originalPresence.State, 128);
			presence.TimestampStart = (_currentPresence.Timestamps.StartUnixMilliseconds.HasValue ? new ulong?(_currentPresence.Timestamps.StartUnixMilliseconds.Value) : ((ulong?)null));
			presence.TimestampEnd = (_currentPresence.Timestamps.EndUnixMilliseconds.HasValue ? new ulong?(_currentPresence.Timestamps.EndUnixMilliseconds.Value) : ((ulong?)null));
			UpdateAssets(_currentPresence.Assets, _originalPresence.Assets, presence.SmallImage, small: true);
			UpdateAssets(_currentPresence.Assets, _originalPresence.Assets, presence.LargeImage, small: false);
		}
		if (implicitUpdate)
		{
			UpdatePresence();
		}
	}

	private static bool TryDeserializePresence(JsonElement data, out Voidstrap.Models.VoidstrapRPC.RichPresence? presence)
	{
		try
		{
			presence = data.Deserialize<Voidstrap.Models.VoidstrapRPC.RichPresence>();
			return presence != null;
		}
		catch
		{
			presence = null;
			return false;
		}
	}

	private static string? UpdateField(string? current, string? newValue, string? original, int maxLength)
	{
		if (string.IsNullOrEmpty(newValue))
		{
			return current;
		}
		if (newValue == "<reset>")
		{
			return original;
		}
		if (newValue.Length > maxLength)
		{
			return current;
		}
		return newValue;
	}

	private void UpdateAssets(Assets current, Assets original, RichPresenceImage? data, bool small)
	{
		if (data == null)
		{
			return;
		}
		if (data.Clear)
		{
			if (small)
			{
				current.SmallImageKey = "";
			}
			else
			{
				current.LargeImageKey = "";
			}
			return;
		}
		if (data.Reset)
		{
			if (small)
			{
				current.SmallImageKey = original.SmallImageKey;
				current.SmallImageText = original.SmallImageText;
			}
			else
			{
				current.LargeImageKey = original.LargeImageKey;
				current.LargeImageText = original.LargeImageText;
			}
			return;
		}
		if (!string.IsNullOrEmpty(data.CustomKey))
		{
			if (small)
			{
				current.SmallImageKey = data.CustomKey;
			}
			else
			{
				current.LargeImageKey = data.CustomKey;
			}
			return;
		}
		if (data.AssetId.HasValue)
		{
			string text = $"https://assetdelivery.roblox.com/v1/asset/?id={data.AssetId.Value}";
			if (small)
			{
				current.SmallImageKey = text;
			}
			else
			{
				current.LargeImageKey = text;
			}
		}
		if (!string.IsNullOrEmpty(data.HoverText))
		{
			if (small)
			{
				current.SmallImageText = data.HoverText;
			}
			else
			{
				current.LargeImageText = data.HoverText;
			}
		}
	}

	public void SetVisibility(bool visible)
	{
		_visible = visible;
		if (_visible)
		{
			UpdatePresence();
		}
		else
		{
			_rpcClient.ClearPresence();
		}
	}

	private async Task SetCurrentGameAsync()
	{
		if (!(await _updateLock.WaitAsync(0)))
		{
			return;
		}
		try
		{
			await SetCurrentGame();
		}
		finally
		{
			_updateLock.Release();
		}
	}

	public async Task<bool> SetCurrentGame()
	{
		if (!_activityWatcher.InGame)
		{
			_currentPresence = (_originalPresence = null);
			_messageQueue.Clear();
			_previousPlaceId = null;
			UpdatePresence();
			App.Logger.WriteLine("DiscordRichPresence", "Not in game, cleared presence.");
			return true;
		}
		ActivityData activity = _activityWatcher.Data;
		DateTime timeStarted = activity.RootActivity?.TimeJoined ?? activity.TimeJoined;
		long placeId = activity.PlaceId;
		bool teleported = _previousPlaceId.HasValue && _previousPlaceId.Value != placeId;
		_previousPlaceId = placeId;
		if (activity.UniverseDetails == null)
		{
			try
			{
				await UniverseDetails.FetchSingle(activity.UniverseId);
				activity.UniverseDetails = UniverseDetails.LoadFromCache(activity.UniverseId);
				App.Logger.WriteLine("DiscordRichPresence", $"Fetched universe details for {activity.UniverseId}");
			}
			catch (Exception ex)
			{
				App.Logger.WriteLine("DiscordRichPresence", "Failed to fetch universe details: " + ex.Message);
				return false;
			}
		}
		UniverseDetails universe = activity.UniverseDetails;
		var (smallImage, smallText) = await GetSmallImageAsync(activity);
		if (!_activityWatcher.InGame || placeId != _activityWatcher.Data.PlaceId)
		{
			App.Logger.WriteLine("DiscordRichPresence", "Player left the game during setup.");
			return false;
		}
		string serverPrivacy = activity.ServerType switch
		{
			ServerType.Private => "Private Server", 
			ServerType.Reserved => "Reserved Server", 
			_ => "Public Server", 
		};
		App.Logger.WriteLine("DiscordRichPresence", "Server type detected: " + serverPrivacy);
		string universeName;
		if (!string.IsNullOrWhiteSpace(App.Settings.Prop.CustomGameName))
		{
			universeName = App.Settings.Prop.CustomGameName;
			App.Logger.WriteLine("DiscordRichPresence", "Using custom game name: " + universeName);
		}
		else
		{
			universeName = ((universe.Data.Name.Length < 2) ? (universe.Data.Name + "⠀⠀⠀") : universe.Data.Name);
		}
		if (teleported)
		{
			universeName = "Teleported to " + universeName;
			App.Logger.WriteLine("DiscordRichPresence", "Player teleported to a new place.");
		}
		string item = string.Empty;
		if (App.Settings.Prop.ServerLocationGame)
		{
			try
			{
				item = await activity.QueryServerLocation();
			}
			catch
			{
				item = "Unknown Location";
			}
		}
		List<string> list = new List<string>();
		if (App.Settings.Prop.GameNameChecked)
		{
			list.Add(universeName);
		}
		if (App.Settings.Prop.GameStatusChecked)
		{
			list.Add(serverPrivacy);
		}
		if (App.Settings.Prop.ServerLocationGame)
		{
			list.Add(item);
		}
		string text = string.Join(" • ", list);
		string state = (App.Settings.Prop.GameCreatorChecked ? ("by " + universe.Data.Creator.Name + (universe.Data.Creator.HasVerifiedBadge ? " ☑\ufe0f" : "")) : "");
		string largeImageKey = ((!string.IsNullOrWhiteSpace(App.Settings.Prop.UseCustomIcon)) ? App.Settings.Prop.UseCustomIcon : (App.Settings.Prop.GameIconChecked ? universe.Thumbnail.ImageUrl : ""));
		string largeImageText = ((!string.IsNullOrWhiteSpace(App.Settings.Prop.UseCustomIcon)) ? "" : ((App.Settings.Prop.GameIconChecked && App.Settings.Prop.GameNameChecked) ? universe.Data.Name : ""));
		_currentPresence = new DiscordRPC.RichPresence
		{
			Details = text,
			State = state,
			Timestamps = new Timestamps
			{
				Start = timeStarted.ToUniversalTime()
			},
			Buttons = GetButtons(),
			Assets = new Assets
			{
				LargeImageKey = largeImageKey,
				LargeImageText = largeImageText,
				SmallImageKey = smallImage,
				SmallImageText = smallText
			}
		};
		_originalPresence = _currentPresence;
		Message result;
		while (_messageQueue.TryDequeue(out result))
		{
			ProcessRPCMessage(result, implicitUpdate: false);
		}
		UpdatePresence();
		App.Logger.WriteLine("DiscordRichPresence", "Updated presence for " + text);
		return true;
	}

	private async Task<(string key, string text)> GetSmallImageAsync(ActivityData activity)
	{
		if (!App.Settings.Prop.ShowAccountOnRichPresence)
		{
			return (key: "roblox", text: "Roblox");
		}
		try
		{
			UserDetails userDetails = await UserDetails.Fetch(activity.UserId);
			return (key: userDetails.Thumbnail.ImageUrl, text: userDetails.Data.DisplayName + " (@" + userDetails.Data.Name + ")");
		}
		catch
		{
			return (key: "roblox", text: "Roblox");
		}
	}

	public Button[] GetButtons()
	{
		ActivityData data = _activityWatcher.Data;
		List<Button> list = new List<Button>();
		if (!App.Settings.Prop.HideRPCButtons)
		{
			string text = null;
			if (data.ServerType == ServerType.Public || (data.ServerType == ServerType.Reserved && !string.IsNullOrEmpty(data.RPCLaunchData)))
			{
				text = data.GetInviteDeeplink();
			}
			if (!string.IsNullOrEmpty(text))
			{
				list.Add(new Button
				{
					Label = "Join server",
					Url = text
				});
			}
		}
		list.Add(new Button
		{
			Label = "Game Page",
			Url = $"https://www.roblox.com/games/{data.PlaceId}"
		});
		return list.ToArray();
	}

	public void UpdatePresence()
	{
		if (_currentPresence == null)
		{
			_rpcClient.ClearPresence();
		}
		else if (_visible && !(DateTime.UtcNow - _lastPresenceUpdate < _updateCooldown))
		{
			_lastPresenceUpdate = DateTime.UtcNow;
			_rpcClient.SetPresence(_currentPresence);
		}
	}

	public void Dispose()
	{
		_rpcClient.ClearPresence();
		_rpcClient.Dispose();
		GC.SuppressFinalize(this);
	}
}
