using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Voidstrap.Enums;
using Voidstrap.Models.Entities;
using Voidstrap.Models.VoidstrapRPC;

namespace Voidstrap.Integrations;

public class ActivityWatcher : IDisposable
{
	private const string GameMessageEntry = "[FLog::Output] [VoidstrapRPC]";

	private const string GameJoiningEntry = "[FLog::Output] ! Joining game";

	private const string GameTeleportingEntry = "[FLog::GameJoinUtil] GameJoinUtil::initiateTeleportToPlace";

	private const string GameJoiningPrivateServerEntry = "[FLog::GameJoinUtil] GameJoinUtil::joinGamePostPrivateServer";

	private const string GameJoiningReservedServerEntry = "[FLog::GameJoinUtil] GameJoinUtil::initiateTeleportToReservedServer";

	private const string GameJoiningUniverseEntry = "[FLog::GameJoinLoadTime] Report game_join_loadtime:";

	private const string GameJoiningUDMUXEntry = "[FLog::Network] UDMUX Address = ";

	private const string GameJoinedEntry = "[FLog::Network] serverId:";

	private const string GameDisconnectedEntry = "[FLog::Network] Time to disconnect replication data:";

	private const string GameLeavingEntry = "[FLog::SingleSurfaceApp] leaveUGCGameInternal";

	private const string GamePlayerJoinLeaveEntry = "[ExpChat/mountClientApp (Trace)] - Player ";

	private const string GameMessageLogEntry = "[ExpChat/mountClientApp (Debug)] - Incoming MessageReceived Status: ";

	private const string GameJoiningEntryPattern = "! Joining game '([0-9a-f\\-]{36})' place ([0-9]+) at ([0-9\\.]+)";

	private const string GameJoiningPrivateServerPattern = "\"accessCode\":\"([0-9a-f\\-]{36})\"";

	private const string GameJoiningUniversePattern = "universeid:([0-9]+).*userid:([0-9]+)";

	private const string GameJoiningUDMUXPattern = "UDMUX Address = ([0-9\\.]+), Port = [0-9]+ \\| RCC Server Address = ([0-9\\.]+), Port = [0-9]+";

	private const string GameJoinedEntryPattern = "serverId:\\s*([0-9a-f\\-]{36})";

	private const string GameMessageEntryPattern = "\\[VoidstrapRPC\\] (.*)";

	private const string GamePlayerJoinLeavePattern = "(added|removed): (.*) (.*[0-9])";

	private const string GameMessageLogPattern = "Success Text: (.*)";

	private int _logEntriesRead;

	private bool _teleportMarker;

	private bool _reservedTeleportMarker;

	private DateTime LastRPCRequest;

	public string LogLocation;

	public bool InGame;

	public List<ActivityData> History = new List<ActivityData>();

	public bool IsDisposed;

	public ActivityData Data { get; private set; } = new ActivityData();

	public Dictionary<int, ActivityData.UserLog> PlayerLogs => Data.PlayerLogs;

	public Dictionary<int, ActivityData.UserMessage> MessageLogs => Data.MessageLogs;

	public event EventHandler<string>? OnLogEntry;

	public event EventHandler? OnGameJoin;

	public event EventHandler? OnGameLeave;

	public event EventHandler? OnLogOpen;

	public event EventHandler? OnAppClose;

	public event EventHandler<ActivityData.UserLog>? OnNewPlayerRequest;

	public event EventHandler<ActivityData.UserMessage>? OnNewMessageRequest;

	public event EventHandler<Message>? OnRPCMessage;

	public ActivityWatcher(string? logFile = null)
	{
		if (!string.IsNullOrEmpty(logFile))
		{
			LogLocation = logFile;
		}
	}

	public async void Start()
	{
		FileInfo fileInfo;
		if (string.IsNullOrEmpty(LogLocation))
		{
			string logDirectory = Path.Combine(Paths.LocalAppData, "Roblox\\logs");
			if (!Directory.Exists(logDirectory))
			{
				return;
			}
			App.Logger.WriteLine("ActivityWatcher::Start", "Opening Roblox log file...");
			while (true)
			{
				fileInfo = (from x in new DirectoryInfo(logDirectory).GetFiles()
					where x.Name.Contains("Player", StringComparison.OrdinalIgnoreCase) && x.CreationTime <= DateTime.Now
					orderby x.CreationTime descending
					select x).First();
				if (fileInfo.CreationTime.AddSeconds(15.0) > DateTime.Now)
				{
					break;
				}
				App.Logger.WriteLine("ActivityWatcher::Start", "Could not find recent enough log file, waiting... (newest is " + fileInfo.Name + ")");
				await Task.Delay(750);
			}
			LogLocation = fileInfo.FullName;
		}
		else
		{
			fileInfo = new FileInfo(LogLocation);
		}
		this.OnLogOpen?.Invoke(this, EventArgs.Empty);
		FileStream stream = fileInfo.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		App.Logger.WriteLine("ActivityWatcher::Start", "Opened " + LogLocation);
		using StreamReader streamReader = new StreamReader(stream);
		while (!IsDisposed)
		{
			string text = await streamReader.ReadLineAsync();
			if (text == null)
			{
				await Task.Delay(700);
			}
			else
			{
				ReadLogEntry(text);
			}
		}
	}

	private void ReadLogEntry(string entry)
	{
		this.OnLogEntry?.Invoke(this, entry);
		_logEntriesRead++;
		if (_logEntriesRead <= 1000 && _logEntriesRead % 50 == 0)
		{
			App.Logger.WriteLine("ActivityWatcher::ReadLogEntry", $"Read {_logEntriesRead} log entries");
		}
		else if (_logEntriesRead % 100 == 0)
		{
			App.Logger.WriteLine("ActivityWatcher::ReadLogEntry", $"Read {_logEntriesRead} log entries");
		}
		if (entry.Contains("[FLog::SingleSurfaceApp] leaveUGCGameInternal"))
		{
			App.Logger.WriteLine("ActivityWatcher::ReadLogEntry", "User is back into the desktop app");
			this.OnAppClose?.Invoke(this, EventArgs.Empty);
			if (Data.PlaceId != 0L && !InGame)
			{
				App.Logger.WriteLine("ActivityWatcher::ReadLogEntry", "User appears to be leaving from a cancelled/errored join");
				Data = new ActivityData();
			}
		}
		if (!InGame && Data.PlaceId == 0L)
		{
			if (entry.Contains("[FLog::GameJoinUtil] GameJoinUtil::joinGamePostPrivateServer"))
			{
				Data.ServerType = ServerType.Private;
				Match match = Regex.Match(entry, "\"accessCode\":\"([0-9a-f\\-]{36})\"");
				if (match.Groups.Count == 2)
				{
					Data.AccessCode = match.Groups[1].Value;
				}
			}
			else
			{
				if (!entry.Contains("[FLog::Output] ! Joining game"))
				{
					return;
				}
				Match match2 = Regex.Match(entry, "! Joining game '([0-9a-f\\-]{36})' place ([0-9]+) at ([0-9\\.]+)");
				if (match2.Groups.Count == 4)
				{
					InGame = false;
					Data.PlaceId = long.Parse(match2.Groups[2].Value);
					Data.JobId = match2.Groups[1].Value;
					Data.MachineAddress = match2.Groups[3].Value;
					if (_teleportMarker)
					{
						Data.IsTeleport = true;
						_teleportMarker = false;
					}
					if (_reservedTeleportMarker)
					{
						Data.ServerType = ServerType.Reserved;
						_reservedTeleportMarker = false;
					}
					App.Logger.WriteLine("ActivityWatcher::ReadLogEntry", "Joining Game (" + Data.JobId + ")");
				}
			}
		}
		else if (!InGame && Data.PlaceId != 0L)
		{
			if (entry.Contains("[FLog::GameJoinLoadTime] Report game_join_loadtime:"))
			{
				Match match3 = Regex.Match(entry, "universeid:([0-9]+).*userid:([0-9]+)");
				if (match3.Groups.Count != 3)
				{
					return;
				}
				Data.UniverseId = long.Parse(match3.Groups[1].Value);
				Data.UserId = long.Parse(match3.Groups[2].Value);
				if (History.Any())
				{
					ActivityData activityData = History.First();
					if (Data.UniverseId == activityData.UniverseId && Data.IsTeleport)
					{
						Data.RootActivity = activityData.RootActivity ?? activityData;
					}
				}
			}
			else if (entry.Contains("[FLog::Network] UDMUX Address = "))
			{
				Match match4 = Regex.Match(entry, "UDMUX Address = ([0-9\\.]+), Port = [0-9]+ \\| RCC Server Address = ([0-9\\.]+), Port = [0-9]+");
				if (match4.Groups.Count == 3)
				{
					Data.MachineAddress = match4.Groups[1].Value;
					App.Logger.WriteLine("ActivityWatcher::ReadLogEntry", "Server is UDMUX protected (" + Data.MachineAddress + ")");
				}
			}
			else if (entry.Contains("[FLog::Network] serverId:"))
			{
				App.Logger.WriteLine("ActivityWatcher::ReadLogEntry", "Confirmed game join (JobId = " + Data.JobId + ")");
				InGame = true;
				Data.TimeJoined = DateTime.Now;
				this.OnGameJoin?.Invoke(this, EventArgs.Empty);
			}
		}
		else
		{
			if (!InGame || Data.PlaceId == 0L)
			{
				return;
			}
			if (entry.Contains("[FLog::Network] Time to disconnect replication data:"))
			{
				App.Logger.WriteLine("ActivityWatcher::ReadLogEntry", "Disconnected from Game (" + Data.JobId + ")");
				Data.TimeLeft = DateTime.Now;
				History.Insert(0, Data);
				InGame = false;
				Data = new ActivityData();
				this.OnGameLeave?.Invoke(this, EventArgs.Empty);
			}
			else if (entry.Contains("[FLog::GameJoinUtil] GameJoinUtil::initiateTeleportToPlace"))
			{
				_teleportMarker = true;
				App.Logger.WriteLine("ActivityWatcher::ReadLogEntry", "Initiating teleport (" + Data.JobId + ")");
			}
			else if (entry.Contains("[FLog::GameJoinUtil] GameJoinUtil::initiateTeleportToReservedServer"))
			{
				_teleportMarker = true;
				_reservedTeleportMarker = true;
			}
			else if (entry.Contains("[FLog::Output] [VoidstrapRPC]"))
			{
				Match match5 = Regex.Match(entry, "\\[VoidstrapRPC\\] (.*)");
				if (match5.Groups.Count != 2)
				{
					return;
				}
				string value = match5.Groups[1].Value;
				if ((DateTime.Now - LastRPCRequest).TotalSeconds <= 1.0)
				{
					return;
				}
				Message message;
				try
				{
					message = JsonSerializer.Deserialize<Message>(value);
				}
				catch
				{
					return;
				}
				if (message?.Command == "SetLaunchData")
				{
					string text = message.Data.Deserialize<string>();
					if (text != null && text.Length <= 200)
					{
						Data.RPCLaunchData = text;
					}
				}
				this.OnRPCMessage?.Invoke(this, message);
				LastRPCRequest = DateTime.Now;
			}
			else if (entry.Contains("[ExpChat/mountClientApp (Trace)] - Player "))
			{
				Match match6 = Regex.Match(entry, "(added|removed): (.*) (.*[0-9])");
				if (match6.Groups.Count == 4)
				{
					ActivityData.UserLog userLog = new ActivityData.UserLog
					{
						Type = match6.Groups[1].Value,
						Username = match6.Groups[2].Value,
						UserId = match6.Groups[3].Value,
						Time = DateTime.Now
					};
					Data.PlayerLogs[Data.PlayerLogs.Count] = userLog;
					this.OnNewPlayerRequest?.Invoke(this, userLog);
				}
			}
			else if (entry.Contains("[ExpChat/mountClientApp (Debug)] - Incoming MessageReceived Status: "))
			{
				Match match7 = Regex.Match(entry, "Success Text: (.*)");
				if (match7.Groups.Count == 2)
				{
					ActivityData.UserMessage userMessage = new ActivityData.UserMessage
					{
						Message = match7.Groups[1].Value,
						Time = DateTime.Now
					};
					Data.MessageLogs[Data.MessageLogs.Count] = userMessage;
					this.OnNewMessageRequest?.Invoke(this, userMessage);
				}
			}
		}
	}

	public void Dispose()
	{
		IsDisposed = true;
		GC.SuppressFinalize(this);
	}
}
