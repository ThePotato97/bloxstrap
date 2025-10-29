using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using DiscordRPC;
using DiscordRPC.Message;
using Microsoft.Win32;

namespace Voidstrap.UI.ViewModels.ContextMenu;

public class MusicPlayerViewModel : INotifyPropertyChanged, IDisposable
{
	private static class NativeMethods
	{
		[DllImport("gdi32.dll")]
		public static extern bool DeleteObject(nint hObject);
	}

	private string _searchQuery = string.Empty;

	private static readonly MediaPlayer _player = new MediaPlayer();

	private static bool _playerInitialized;

	private readonly DispatcherTimer _timer;

	private double _positionSeconds;

	private double _durationSeconds;

	private double _volume = 1.0;

	private bool _isPlaying;

	private string _status = "Ready. | ";

	private bool _isLooping;

	private TrackItem? _selectedTrack;

	private readonly string _savePath = Path.Combine(Paths.Base, "music.json");

	private DiscordRpcClient? _rpcClient;

	private bool _rpcConnected;

	private DateTime _lastRpcRefreshUtc = DateTime.MinValue;

	private bool _isShuffling = true;

	private DateTime _lastSaveUtc = DateTime.MinValue;

	private static readonly Random _rng = new Random();

	public string SearchQuery
	{
		get
		{
			return _searchQuery;
		}
		set
		{
			if (_searchQuery != value)
			{
				_searchQuery = value;
				OnPropertyChanged("SearchQuery");
				UpdateFilteredLibrary();
			}
		}
	}

	public ObservableCollection<TrackItem> MusicLibrary { get; set; } = new ObservableCollection<TrackItem>();

	public ObservableCollection<TrackItem> FilteredMusicLibrary { get; set; } = new ObservableCollection<TrackItem>();

	public RelayCommand<TrackItem> DownloadCommand { get; }

	public TrackItem NowPlaying { get; private set; } = new TrackItem();

	public ObservableCollection<TrackItem> Tracks { get; } = new ObservableCollection<TrackItem>();

	public bool IsShuffling
	{
		get
		{
			return _isShuffling;
		}
		set
		{
			if (_isShuffling != value)
			{
				_isShuffling = value;
				OnPropertyChanged("IsShuffling");
				OnPropertyChanged("ShuffleLabel");
				Status = (IsShuffling ? "Shuffle On | " : "Shuffle Off | ");
			}
		}
	}

	public string ShuffleLabel
	{
		get
		{
			if (!IsShuffling)
			{
				return "Shuffle Off";
			}
			return "Shuffle On";
		}
	}

	public RelayCommand<TrackItem> RemoveTrackCommand { get; }

	public RelayCommand OpenFilesCommand { get; }

	public RelayCommand ConnectRpcCommand { get; }

	public RelayCommand PlayPauseCommand { get; }

	public RelayCommand NextCommand { get; }

	public RelayCommand PreviousCommand { get; }

	public RelayCommand StopCommand { get; }

	public RelayCommand ToggleLoopCommand { get; }

	public RelayCommand ToggleShuffleCommand { get; }

	public string RpcButtonLabel
	{
		get
		{
			if (!_rpcConnected)
			{
				return "Connect RPC";
			}
			return "Disconnect RPC";
		}
	}

	public TrackItem? SelectedTrack
	{
		get
		{
			return _selectedTrack;
		}
		set
		{
			_selectedTrack = value;
			OnPropertyChanged("SelectedTrack");
			if (value != null)
			{
				LoadAndPlay(value, autoPlay: true);
			}
			UpdateNowPlayingBindings();
		}
	}

	public double Volume
	{
		get
		{
			return _volume;
		}
		set
		{
			_volume = Math.Clamp(value, 0.0, 1.0);
			_player.Volume = _volume;
			OnPropertyChanged("Volume");
			SaveLibraryThrottled();
			UpdateRpcPresence();
		}
	}

	public bool IsLooping
	{
		get
		{
			return _isLooping;
		}
		set
		{
			_isLooping = value;
			OnPropertyChanged("IsLooping");
			OnPropertyChanged("LoopLabel");
		}
	}

	public string LoopLabel
	{
		get
		{
			if (!IsLooping)
			{
				return "Loop Off";
			}
			return "Loop On";
		}
	}

	public string PlayPauseLabel
	{
		get
		{
			if (!_isPlaying)
			{
				return "Play";
			}
			return "Pause";
		}
	}

	public string PositionString => FormatTime(PositionSeconds);

	public string DurationString => FormatTime(NowPlayingDurationSeconds);

	public double PositionSeconds
	{
		get
		{
			return _positionSeconds;
		}
		set
		{
			if (Math.Abs(_positionSeconds - value) > 0.25)
			{
				_positionSeconds = value;
				try
				{
					_player.Position = TimeSpan.FromSeconds(Math.Max(0.0, _positionSeconds));
				}
				catch
				{
				}
				OnPropertyChanged("PositionSeconds");
				OnPropertyChanged("PositionString");
				if (_isPlaying)
				{
					UpdateRpcPresence(force: true);
				}
			}
		}
	}

	public double NowPlayingDurationSeconds
	{
		get
		{
			return _durationSeconds;
		}
		private set
		{
			_durationSeconds = value;
			OnPropertyChanged("NowPlayingDurationSeconds");
			OnPropertyChanged("DurationString");
		}
	}

	public string Status
	{
		get
		{
			return _status;
		}
		set
		{
			_status = value;
			OnPropertyChanged("Status");
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;

	private void OnDownload(TrackItem track)
	{
		if (track == null || string.IsNullOrEmpty(track.FilePath) || !File.Exists(track.FilePath))
		{
			Frontend.ShowMessageBox("File not found.");
			return;
		}
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Title = "Save a copy of " + track.Title,
			FileName = Path.GetFileName(track.FilePath),
			Filter = "Audio Files|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma|All Files|*.*"
		};
		if (saveFileDialog.ShowDialog() != true)
		{
			return;
		}
		try
		{
			File.Copy(track.FilePath, saveFileDialog.FileName, overwrite: true);
			Frontend.ShowMessageBox("Saved: " + saveFileDialog.FileName);
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Failed to save:\n" + ex.Message);
		}
	}

	private void UpdateFilteredLibrary()
	{
		string query = SearchQuery?.ToLower() ?? string.Empty;
		List<TrackItem> list = MusicLibrary.Where(delegate(TrackItem t)
		{
			string title = t.Title;
			return (title != null && title.ToLower().Contains(query)) || (t.Artist?.ToLower().Contains(query) ?? false);
		}).ToList();
		FilteredMusicLibrary.Clear();
		foreach (TrackItem item in list)
		{
			FilteredMusicLibrary.Add(item);
		}
	}

	private void SaveLibraryThrottled()
	{
		DateTime utcNow = DateTime.UtcNow;
		if (utcNow - _lastSaveUtc >= TimeSpan.FromSeconds(1.5))
		{
			_lastSaveUtc = utcNow;
			SaveLibrary();
		}
	}

	public MusicPlayerViewModel()
	{
		Directory.CreateDirectory(Paths.Base);
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
		if (!_playerInitialized)
		{
			_player.MediaOpened += Player_MediaOpened;
			_player.MediaEnded += Player_MediaEnded;
			_player.Volume = _volume;
			_playerInitialized = true;
		}
		_timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(250.0)
		};
		_timer.Tick += delegate
		{
			if (_player.NaturalDuration.HasTimeSpan)
			{
				NowPlayingDurationSeconds = _player.NaturalDuration.TimeSpan.TotalSeconds;
			}
			double totalSeconds = _player.Position.TotalSeconds;
			if (_isPlaying && Math.Abs(PositionSeconds - totalSeconds) > 0.25)
			{
				PositionSeconds = totalSeconds;
				SaveLibraryThrottled();
			}
			if (_isPlaying && _rpcConnected)
			{
				DiscordRpcClient? rpcClient = _rpcClient;
				if (rpcClient != null && rpcClient.IsInitialized && DateTime.UtcNow - _lastRpcRefreshUtc > TimeSpan.FromSeconds(8.0))
				{
					UpdateRpcPresence();
				}
			}
		};
		_timer.Start();
		OpenFilesCommand = new RelayCommand(OpenFiles);
		ConnectRpcCommand = new RelayCommand((Action)delegate
		{
			ConnectRpc();
		}, (Func<bool>?)null);
		PlayPauseCommand = new RelayCommand(PlayPause);
		NextCommand = new RelayCommand(Next);
		PreviousCommand = new RelayCommand(Previous);
		StopCommand = new RelayCommand(Stop);
		RemoveTrackCommand = new RelayCommand<TrackItem>(RemoveTrack);
		ToggleLoopCommand = new RelayCommand((Action)delegate
		{
			IsLooping = !IsLooping;
			Status = (IsLooping ? "Loop On | " : "Loop Off | ");
			UpdateRpcPresence(force: true);
			SaveLibraryThrottled();
		}, (Func<bool>?)null);
		ToggleShuffleCommand = new RelayCommand((Action)delegate
		{
			IsShuffling = !IsShuffling;
			UpdateRpcPresence(force: true);
			SaveLibraryThrottled();
		}, (Func<bool>?)null);
		LoadLibrary();
		foreach (TrackItem track in Tracks)
		{
			track.PropertyChanged += Track_PropertyChanged;
		}
		Tracks.CollectionChanged += Tracks_CollectionChanged;
		UpdateNowPlayingBindings();
		if (Tracks.Count > 0 && string.IsNullOrEmpty(NowPlaying.FilePath))
		{
			SelectedTrack = Tracks.First();
			LoadAndPlay(SelectedTrack, autoPlay: true);
		}
		MusicLibrary.Add(new TrackItem
		{
			Title = "\ud835\udd4a\ud835\udd5d\ud835\udd60\ud835\udd68\ud835\udd56\ud835\udd55 \ud835\udd41\ud835\udd66\ud835\udd5a\ud835\udd54\ud835\udd56 \ud835\udd4e\ud835\udd63\ud835\udd5d\ud835\udd55 \ud835\udd4a\ud835\udd60\ud835\udd5f\ud835\udd58\ud835\udd64 \ud835\udd65\ud835\udd60 \ud835\udd67\ud835\udd5a\ud835\udd53\ud835\udd56 \ud835\udd65\ud835\udd60 \ud835\udd52\ud835\udd65 \ud835\udfd9\ud835\udd38\ud835\udd44",
			Artist = "Juice WRLD - 999",
			FilePath = "https://drive.google.com/file/d/1_gnZeKti2DyomKTVyik3i7I_wpbT0mF_/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "LUA NA PRACA Super slowed & reverb 1 HOUR by Bratic",
			Artist = "Dj Samir",
			FilePath = "https://drive.google.com/file/d/1fS3uH9ExBdShOE8nUVuzlrJaHjIc-5pq/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "Juice WRLD - Come & Go (with Marshmello)",
			Artist = "Juice WRLD X Marshmello",
			FilePath = "https://drive.google.com/file/d/1jLx2E3O6fu7YHXkLzee9IL-sySHBXtaT/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "VICTIMiZED",
			Artist = "STYXVII",
			FilePath = "https://drive.google.com/file/d/1lvjXjTQcVbsMjEeYYhxJkLWbFkewcnzB/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "Fighting My Demons",
			Artist = "Ken Carson",
			FilePath = "https://drive.google.com/file/d/1Y8nQDh75YT1V28Up4gCKaHbMj2xP6STA/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "NUMBER",
			Artist = "TWERKNATION28 \ud83d\ude0f",
			FilePath = "https://drive.google.com/file/d/1sW9G6qGJpAiRxeJdPyQkkIQQQrtdmLsm/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "ITS NOT ME ITS YOU",
			Artist = "STYXVII",
			FilePath = "https://drive.google.com/file/d/1HiKzafmcEzSGYsjk_sdmyhbiUd-yxg_n/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "David Goggins Motivation!!!!",
			Artist = "No Artist",
			FilePath = "https://drive.google.com/file/d/1uayWptCKn_Jwwivj4cijIoOasFH9uFOJ/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "The Exaltation of Styx",
			Artist = "STYXVII",
			FilePath = "https://drive.google.com/file/d/1TFGAJ4JVR_nivenkCLNvNqwp80UZhZL9/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "Annamaria, What Have They Done To You",
			Artist = "STYXVII",
			FilePath = "https://drive.google.com/file/d/1s4HHI2wrDblV0mbgOjK8yqt0BuQU0_bs/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "BIRDBRAIN (w OK Glass) feat. Kasane Teto",
			Artist = "Jamie Paige / JamieP",
			FilePath = "https://drive.google.com/file/d/1b4YxZdDtoWJbh1EFYjLSx7aHTI0bFc1C/view?usp=sharing",
			Icon = null
		});
		MusicLibrary.Add(new TrackItem
		{
			Title = "Sugarcube Hailstorm - PaperKitty",
			Artist = "PaperKitty",
			FilePath = "https://drive.google.com/file/d/1ZspIeh1rinejQsKSF_4iIXKrqygxui5k/view?usp=sharing",
			Icon = null
		});
		Task.Run((Func<Task?>)DownloadLibraryTracksAsync);
		DownloadCommand = new RelayCommand<TrackItem>(OnDownload);
		UpdateFilteredLibrary();
	}

	private void Tracks_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (e.NewItems != null)
		{
			foreach (TrackItem newItem in e.NewItems)
			{
				newItem.PropertyChanged += Track_PropertyChanged;
			}
		}
		if (e.OldItems != null)
		{
			foreach (TrackItem oldItem in e.OldItems)
			{
				oldItem.PropertyChanged -= Track_PropertyChanged;
			}
		}
		SaveLibraryThrottled();
	}

	private void Track_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == "Title" || e.PropertyName == "Artist")
		{
			Status = "Updated: " + ((sender as TrackItem)?.Title ?? "Unknown") + " | ";
			SaveLibraryThrottled();
		}
	}

	private void OpenFiles()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "Import audio or video files (audio-only playback)",
			Filter = "Audio/Video files (*.mp3;*.wav;*.wma;*.aac;*.m4a;*.flac;*.mp4;*.mkv;*.mov;*.avi)|*.mp3;*.wav;*.wma;*.aac;*.m4a;*.flac;*.mp4;*.mkv;*.mov;*.avi|All files (*.*)|*.*",
			Multiselect = true
		};
		if (openFileDialog.ShowDialog() != true)
		{
			return;
		}
		string[] fileNames = openFileDialog.FileNames;
		foreach (string path in fileNames)
		{
			if (!Tracks.Any((TrackItem t) => string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase)))
			{
				string text = Path.GetExtension(path).Trim('.').ToUpperInvariant();
				bool flag = new string[5] { "MP4", "MKV", "MOV", "AVI", "WEBM" }.Contains(text);
				TrackItem item = new TrackItem
				{
					FilePath = path,
					Title = Path.GetFileNameWithoutExtension(path),
					FileType = (flag ? "VIDEO (AUDIO ONLY)" : text),
					Icon = GetFileIcon(path)
				};
				TryProbeDuration(item);
				Tracks.Add(item);
			}
		}
		if (Tracks.Count > 0 && string.IsNullOrEmpty(NowPlaying.FilePath))
		{
			SelectedTrack = Tracks.First();
			LoadAndPlay(SelectedTrack, autoPlay: true);
		}
		SaveLibraryThrottled();
		UpdateRpcPresence(force: true);
	}

	private void RemoveTrack(TrackItem? track)
	{
		if (track != null)
		{
			bool num = !string.IsNullOrEmpty(NowPlaying.FilePath) && string.Equals(NowPlaying.FilePath, track.FilePath, StringComparison.OrdinalIgnoreCase);
			Tracks.Remove(track);
			if (num)
			{
				Stop();
				NowPlaying = new TrackItem();
				UpdateNowPlayingBindings();
			}
			Status = "Removed: " + track.Title + " | ";
			SaveLibraryThrottled();
			UpdateRpcPresence(force: true);
		}
	}

	private void PlayPause()
	{
		try
		{
			if (string.IsNullOrEmpty(NowPlaying.FilePath) || !File.Exists(NowPlaying.FilePath))
			{
				if (Tracks.Count > 0)
				{
					SelectedTrack = Tracks.First();
					LoadAndPlay(SelectedTrack, autoPlay: true);
				}
				else
				{
					Status = "No track selected. | ";
				}
				return;
			}
			if (_isPlaying)
			{
				_player.Pause();
				_isPlaying = false;
				Status = "Paused. | ";
			}
			else
			{
				_player.Play();
				_isPlaying = true;
				Status = "Playing: " + NowPlaying.Title + " | ";
			}
			RefreshUI();
			SaveLibraryThrottled();
			UpdateRpcPresence(force: true);
		}
		catch (Exception ex)
		{
			Status = "Play failed: " + ex.Message + " | ";
		}
	}

	private void LoadAndPlay(TrackItem item, bool autoPlay)
	{
		try
		{
			_player.Stop();
			if (string.IsNullOrEmpty(item.FilePath) || !File.Exists(item.FilePath))
			{
				Status = "File not found. | ";
				return;
			}
			Uri result;
			Uri source = (Uri.TryCreate(item.FilePath, UriKind.Absolute, out result) ? result : new Uri(item.FilePath, UriKind.Absolute));
			_player.Open(source);
			NowPlaying = item;
			UpdateNowPlayingBindings();
			EventHandler opened = null;
			opened = delegate
			{
				try
				{
					if (autoPlay)
					{
						_isPlaying = true;
						_player.Play();
						Status = "Playing: " + item.Title + " | ";
					}
					else
					{
						_isPlaying = false;
						Status = "Ready: " + item.Title + " | ";
					}
					RefreshUI();
					SaveLibraryThrottled();
					UpdateRpcPresence(force: true);
				}
				finally
				{
					_player.MediaOpened -= opened;
				}
			};
			_player.MediaOpened += opened;
		}
		catch (Exception ex)
		{
			Status = $"Failed to load: {item.Title} ({ex.Message}) | ";
		}
	}

	private void Next()
	{
		if (Tracks.Count == 0)
		{
			return;
		}
		int index;
		if (IsShuffling)
		{
			if (Tracks.Count == 1)
			{
				_player.Position = TimeSpan.Zero;
				_player.Play();
				_isPlaying = true;
				Status = "Playing: " + NowPlaying?.Title + " | ";
				RefreshUI();
				return;
			}
			do
			{
				index = _rng.Next(Tracks.Count);
			}
			while (Tracks[index] == SelectedTrack);
		}
		else
		{
			index = (((SelectedTrack != null) ? Tracks.IndexOf(SelectedTrack) : (-1)) + 1) % Tracks.Count;
		}
		SelectedTrack = Tracks[index];
		NowPlaying = SelectedTrack;
		LoadAndPlay(NowPlaying, autoPlay: true);
		UpdateNowPlayingBindings();
		RefreshUI();
		SaveLibraryThrottled();
		UpdateRpcPresence(force: true);
	}

	private void Previous()
	{
		if (Tracks.Count != 0)
		{
			int num = ((SelectedTrack != null) ? Tracks.IndexOf(SelectedTrack) : 0);
			num = (num - 1 + Tracks.Count) % Tracks.Count;
			SelectedTrack = Tracks[num];
			LoadAndPlay(SelectedTrack, autoPlay: true);
		}
	}

	private void Stop()
	{
		try
		{
			_player.Stop();
		}
		catch
		{
		}
		_isPlaying = false;
		PositionSeconds = 0.0;
		Status = "Stopped. | ";
		RefreshUI();
		SaveLibraryThrottled();
		UpdateRpcPresence(force: true);
	}

	private void ConnectRpc(bool isAutoReconnect = false)
	{
		try
		{
			if (_rpcConnected && _rpcClient != null)
			{
				try
				{
					_rpcClient.ClearPresence();
				}
				catch
				{
				}
				_rpcClient.Dispose();
				_rpcClient = null;
				_rpcConnected = false;
				Status = "RPC Disconnected. | ";
				OnPropertyChanged("RpcButtonLabel");
				Frontend.ShowMessageBox("Discord RPC disconnected.");
				return;
			}
			Status = "Connecting to RPC... | ";
			_rpcClient?.Dispose();
			_rpcConnected = false;
			_rpcClient = new DiscordRpcClient("1375529225230094507");
			_rpcClient.OnReady += delegate(object sender, ReadyMessage e)
			{
				_rpcConnected = true;
				Application.Current.Dispatcher.Invoke(delegate
				{
					Status = "RPC Connected as " + e.User.Username + " | ";
					OnPropertyChanged("RpcButtonLabel");
					if (!isAutoReconnect)
					{
						Frontend.ShowMessageBox("Discord RPC connected as " + e.User.Username + ".\nThis makes Roblox RPC not display on your Profile!");
					}
					UpdateRpcPresence(force: true);
				});
			};
			_rpcClient.OnError += delegate(object sender, ErrorMessage e)
			{
				Application.Current.Dispatcher.Invoke(delegate
				{
					_rpcConnected = false;
					Status = "RPC Error: " + e.Message + " | ";
					OnPropertyChanged("RpcButtonLabel");
					Frontend.ShowMessageBox("RPC Error: " + e.Message);
				});
			};
			_rpcClient.Initialize();
			UpdateRpcPresence(force: true);
		}
		catch (Exception ex)
		{
			_rpcConnected = false;
			Status = "Failed to connect RPC: " + ex.Message + " | ";
			OnPropertyChanged("RpcButtonLabel");
			Frontend.ShowMessageBox("Failed to connect to RPC:\n" + ex.Message);
		}
	}

	private void UpdateRpcPresence(bool force = false)
	{
		if (!_rpcConnected || _rpcClient == null || !_rpcClient.IsInitialized)
		{
			return;
		}
		if (!force)
		{
			DateTime utcNow = DateTime.UtcNow;
			if (utcNow - _lastRpcRefreshUtc < TimeSpan.FromSeconds(3.0))
			{
				return;
			}
			_lastRpcRefreshUtc = utcNow;
		}
		else
		{
			_lastRpcRefreshUtc = DateTime.UtcNow;
		}
		RichPresence richPresence;
		if (NowPlaying == null || string.IsNullOrWhiteSpace(NowPlaying.Title))
		{
			richPresence = new RichPresence
			{
				Details = "Idle",
				State = "Voidstrap Music Player",
				Assets = new Assets
				{
					LargeImageKey = "voidstrap_logo",
					LargeImageText = "Voidstrap Music Player"
				}
			};
		}
		else
		{
			string value = (IsLooping ? " (Loop)" : string.Empty);
			string smallImageKey = (_isPlaying ? "play_icon" : "pause_icon");
			double num = Math.Max(0.0, PositionSeconds);
			double num2 = Math.Max(1.0, NowPlaying.Duration.TotalSeconds);
			double value2 = Math.Max(0.0, num2 - num);
			string value3 = FormatTime(num);
			string value4 = FormatTime(num2);
			string state = $"{(NowPlaying.FileType ?? "FILE").ToUpperInvariant()} • {value3} / {value4} • {(_isPlaying ? "Playing" : "Paused")} in Voidstrap{value}";
			richPresence = new RichPresence
			{
				Details = (_isPlaying ? ("\ud83c\udfb5 " + NowPlaying.Title) : ("⏸\ufe0f " + NowPlaying.Title)),
				State = state,
				Assets = new Assets
				{
					LargeImageKey = "voidstrap_logo",
					LargeImageText = "Voidstrap Music Player",
					SmallImageKey = smallImageKey,
					SmallImageText = (_isPlaying ? "Playing" : "Paused")
				}
			};
			if (_isPlaying && num2 > 1.0)
			{
				DateTime utcNow2 = DateTime.UtcNow;
				richPresence.Timestamps = new Timestamps
				{
					Start = utcNow2 - TimeSpan.FromSeconds(num),
					End = utcNow2 + TimeSpan.FromSeconds(value2)
				};
			}
		}
		try
		{
			_rpcClient.SetPresence(richPresence);
		}
		catch
		{
		}
	}

	private void Player_MediaOpened(object? sender, EventArgs e)
	{
		if (_player.NaturalDuration.HasTimeSpan)
		{
			NowPlaying.Duration = _player.NaturalDuration.TimeSpan;
			NowPlayingDurationSeconds = NowPlaying.Duration.TotalSeconds;
			RefreshUI();
			UpdateRpcPresence(force: true);
		}
	}

	private void Player_MediaEnded(object? sender, EventArgs e)
	{
		try
		{
			if (IsLooping)
			{
				_player.Position = TimeSpan.Zero;
				_player.Play();
				_isPlaying = true;
				Status = "Looping: " + NowPlaying.Title + " | ";
				RefreshUI();
				UpdateRpcPresence(force: true);
			}
			else
			{
				Next();
			}
		}
		catch (Exception ex)
		{
			Status = "Error advancing track: " + ex.Message + " | ";
		}
	}

	private void RefreshUI()
	{
		OnPropertyChanged("PlayPauseLabel");
		OnPropertyChanged("PositionString");
		OnPropertyChanged("DurationString");
	}

	private void TryProbeDuration(TrackItem item)
	{
		try
		{
			MediaPlayer probe = new MediaPlayer();
			EventHandler onOpened = null;
			onOpened = delegate
			{
				try
				{
					if (probe.NaturalDuration.HasTimeSpan)
					{
						Application.Current.Dispatcher.Invoke(delegate
						{
							item.Duration = probe.NaturalDuration.TimeSpan;
						});
					}
				}
				finally
				{
					probe.MediaOpened -= onOpened;
					try
					{
						probe.Close();
					}
					catch
					{
					}
				}
			};
			probe.MediaOpened += onOpened;
			probe.Open(new Uri(item.FilePath));
		}
		catch
		{
		}
	}

	private static ImageSource? GetFileIcon(string path)
	{
		try
		{
			using Icon icon = Icon.ExtractAssociatedIcon(path);
			if (icon == null)
			{
				return null;
			}
			using Bitmap bitmap = icon.ToBitmap();
			nint hbitmap = bitmap.GetHbitmap();
			try
			{
				return Imaging.CreateBitmapSourceFromHBitmap(hbitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
			}
			finally
			{
				try
				{
					NativeMethods.DeleteObject(hbitmap);
				}
				catch
				{
				}
			}
		}
		catch
		{
			return null;
		}
	}

	private static string FormatTime(double seconds)
	{
		if (seconds < 0.5)
		{
			return "0:00";
		}
		TimeSpan timeSpan = TimeSpan.FromSeconds(seconds);
		if (timeSpan.TotalHours >= 1.0)
		{
			return $"{(int)timeSpan.TotalHours}:{timeSpan.Minutes:00}:{timeSpan.Seconds:00}";
		}
		return $"{timeSpan.Minutes}:{timeSpan.Seconds:00}";
	}

	private void UpdateNowPlayingBindings()
	{
		if (NowPlaying == null || string.IsNullOrEmpty(NowPlaying.FilePath))
		{
			NowPlaying = new TrackItem
			{
				Title = "—",
				FileType = "",
				FilePath = ""
			};
		}
		OnPropertyChanged("NowPlaying");
		OnPropertyChanged("NowPlayingDurationSeconds");
		OnPropertyChanged("DurationString");
		OnPropertyChanged("PositionString");
	}

	private void SaveLibrary()
	{
		try
		{
			string contents = JsonSerializer.Serialize(new
			{
				Tracks = Tracks.Select((TrackItem t) => new
				{
					Title = t.Title,
					Artist = t.Artist,
					FilePath = t.FilePath,
					FileType = t.FileType,
					Duration = Math.Max(0.0, t.Duration.TotalSeconds)
				}).ToList(),
				NowPlaying = (NowPlaying?.FilePath ?? ""),
				Volume = _volume,
				Position = Math.Max(0.0, _player?.Position.TotalSeconds ?? 0.0),
				Selected = (SelectedTrack?.FilePath ?? ""),
				Looping = IsLooping,
				WasPlaying = _isPlaying,
				RpcConnected = _rpcConnected
			}, new JsonSerializerOptions
			{
				WriteIndented = true
			});
			File.WriteAllText(_savePath, contents);
		}
		catch (Exception ex)
		{
			Status = "Failed to save library: " + ex.Message + " | ";
		}
	}

	private void LoadLibrary()
	{
		try
		{
			if (!File.Exists(_savePath))
			{
				return;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(_savePath));
			if (jsonDocument.RootElement.TryGetProperty("Tracks", out var value))
			{
				foreach (JsonElement item2 in value.EnumerateArray())
				{
					JsonElement value2;
					string text = (item2.TryGetProperty("FilePath", out value2) ? (value2.GetString() ?? "") : "");
					if (!string.IsNullOrEmpty(text) && File.Exists(text))
					{
						JsonElement value3;
						JsonElement value4;
						JsonElement value5;
						JsonElement value6;
						TrackItem item = new TrackItem
						{
							Title = (item2.TryGetProperty("Title", out value3) ? (value3.GetString() ?? Path.GetFileNameWithoutExtension(text)) : Path.GetFileNameWithoutExtension(text)),
							Artist = (item2.TryGetProperty("Artist", out value4) ? (value4.GetString() ?? "") : ""),
							FilePath = text,
							FileType = (item2.TryGetProperty("FileType", out value5) ? (value5.GetString() ?? "FILE") : "FILE"),
							Icon = GetFileIcon(text),
							Duration = TimeSpan.FromSeconds(item2.TryGetProperty("Duration", out value6) ? SafeGetDouble(value6) : 0.0)
						};
						Tracks.Add(item);
					}
				}
			}
			JsonElement value7;
			string selected = (jsonDocument.RootElement.TryGetProperty("Selected", out value7) ? value7.GetString() : null);
			JsonElement value8;
			string last = (jsonDocument.RootElement.TryGetProperty("NowPlaying", out value8) ? value8.GetString() : null);
			JsonElement value9;
			double pos = (jsonDocument.RootElement.TryGetProperty("Position", out value9) ? SafeGetDouble(value9) : 0.0);
			_volume = (jsonDocument.RootElement.TryGetProperty("Volume", out var value10) ? SafeGetDouble(value10) : 1.0);
			_player.Volume = _volume;
			_isLooping = jsonDocument.RootElement.TryGetProperty("Looping", out var value11) && value11.GetBoolean();
			JsonElement value12;
			bool wasPlaying = jsonDocument.RootElement.TryGetProperty("WasPlaying", out value12) && value12.GetBoolean();
			_rpcConnected = jsonDocument.RootElement.TryGetProperty("RpcConnected", out var value13) && value13.GetBoolean();
			if (!string.IsNullOrEmpty(selected))
			{
				TrackItem trackItem = Tracks.FirstOrDefault((TrackItem t) => string.Equals(t.FilePath, selected, StringComparison.OrdinalIgnoreCase));
				if (trackItem != null)
				{
					SelectedTrack = trackItem;
				}
			}
			if (!string.IsNullOrEmpty(last))
			{
				TrackItem found = Tracks.FirstOrDefault((TrackItem t) => string.Equals(t.FilePath, last, StringComparison.OrdinalIgnoreCase));
				if (found != null)
				{
					NowPlaying = found;
					UpdateNowPlayingBindings();
					_player.Open(new Uri(found.FilePath, UriKind.Absolute));
					EventHandler opened = null;
					opened = delegate
					{
						try
						{
							if (_player.NaturalDuration.HasTimeSpan)
							{
								double totalSeconds = _player.NaturalDuration.TimeSpan.TotalSeconds;
								double clamped = ((pos >= 0.0 && pos < totalSeconds) ? pos : 0.0);
								_player.Position = TimeSpan.FromSeconds(clamped);
								Application.Current.Dispatcher.Invoke(delegate
								{
									PositionSeconds = clamped;
								});
							}
							if (wasPlaying)
							{
								_player.Play();
								_isPlaying = true;
								Status = $"Resumed playing: {found.Title} at {FormatTime(PositionSeconds)} | ";
							}
							else
							{
								_isPlaying = false;
								Status = $"Ready: {found.Title} | Resumed at {FormatTime(PositionSeconds)} | ";
							}
							OnPropertyChanged("PlayPauseLabel");
							UpdateRpcPresence(force: true);
						}
						finally
						{
							_player.MediaOpened -= opened;
						}
					};
					_player.MediaOpened += opened;
				}
			}
			if (_rpcConnected)
			{
				ConnectRpc(isAutoReconnect: true);
			}
			Status = $"Loaded {Tracks.Count} tracks. | ";
		}
		catch (Exception ex)
		{
			Status = "Failed to load library: " + ex.Message + " | ";
		}
	}

	private static double SafeGetDouble(JsonElement el)
	{
		try
		{
			return el.GetDouble();
		}
		catch
		{
			return 0.0;
		}
	}

	private void OnPropertyChanged([CallerMemberName] string? name = null)
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
	}

	private static string NormalizeDownloadUrl(string url)
	{
		if (string.IsNullOrWhiteSpace(url))
		{
			return url;
		}
		try
		{
			if (url.Contains("drive.google.com", StringComparison.OrdinalIgnoreCase))
			{
				Match match = Regex.Match(url, "[-\\w]{25,}");
				if (match.Success)
				{
					string value = match.Value;
					return "https://drive.google.com/uc?export=download&id=" + value;
				}
			}
			if (url.Contains("dropbox.com", StringComparison.OrdinalIgnoreCase))
			{
				if (url.Contains("?dl=0"))
				{
					return url.Replace("?dl=0", "?dl=1");
				}
				if (url.Contains("www.dropbox.com"))
				{
					return url.Replace("www.dropbox.com", "dl.dropboxusercontent.com");
				}
			}
			if (url.Contains("1drv.ms", StringComparison.OrdinalIgnoreCase) && !url.Contains("download=1"))
			{
				return url.Contains("?") ? (url + "&download=1") : (url + "?download=1");
			}
			if (url.Contains("docs.google.com", StringComparison.OrdinalIgnoreCase) && url.Contains("/d/"))
			{
				Match match2 = Regex.Match(url, "/d/([a-zA-Z0-9_-]+)");
				if (match2.Success)
				{
					string value2 = match2.Groups[1].Value;
					return "https://drive.google.com/uc?export=download&id=" + value2;
				}
			}
			if (url.Contains("view?usp=", StringComparison.OrdinalIgnoreCase))
			{
				url = url.Replace("view?usp=", "uc?export=download&usp=");
			}
			return url;
		}
		catch
		{
			return url;
		}
	}

	private async Task DownloadLibraryTracksAsync()
	{
		_ = 4;
		try
		{
			string downloadsFolder = Path.Combine(Paths.Base, "MusicDownloads");
			Directory.CreateDirectory(downloadsFolder);
			HttpClientHandler handler = new HttpClientHandler
			{
				AllowAutoRedirect = true,
				UseCookies = true
			};
			using HttpClient client = new HttpClient(handler);
			foreach (TrackItem track in MusicLibrary.ToList())
			{
				if (string.IsNullOrWhiteSpace(track.FilePath))
				{
					continue;
				}
				string text = NormalizeDownloadUrl(track.FilePath);
				track.FilePath = text;
				string path = Regex.Replace(track.Title ?? "track", "[\\\\/:*?\"<>|]", "_") + ".mp3";
				string localPath = Path.Combine(downloadsFolder, path);
				if (File.Exists(localPath))
				{
					Application.Current.Dispatcher.Invoke(delegate
					{
						track.FilePath = localPath;
						track.Icon = GetFileIcon(localPath);
						Status = "Ready: " + track.Title + " | ";
					});
					continue;
				}
				try
				{
					Status = "Downloading " + track.Title + "...";
					OnPropertyChanged("Status");
					using HttpResponseMessage response = await client.GetAsync(text, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(continueOnCapturedContext: false);
					response.EnsureSuccessStatusCode();
					await using Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(continueOnCapturedContext: false);
					await using FileStream file = File.Create(localPath);
					await stream.CopyToAsync(file).ConfigureAwait(continueOnCapturedContext: false);
					Application.Current.Dispatcher.Invoke(delegate
					{
						track.FilePath = localPath;
						track.Icon = GetFileIcon(localPath);
						Status = "Downloaded: " + track.Title + " | ";
					});
				}
				catch (Exception ex)
				{
					Exception ex2 = ex;
					Exception ex3 = ex2;
					Application.Current.Dispatcher.Invoke(delegate
					{
						Status = $"Failed to download {track.Title}: {ex3.Message} | ";
					});
				}
			}
			Application.Current.Dispatcher.Invoke(delegate
			{
				SaveLibrary();
				UpdateFilteredLibrary();
			});
		}
		catch (Exception ex4)
		{
			Exception ex2 = ex4;
			Exception ex5 = ex2;
			Application.Current.Dispatcher.Invoke(delegate
			{
				Status = "Download failed: " + ex5.Message + " | ";
			});
		}
	}

	public void Dispose()
	{
		try
		{
			SaveLibrary();
			try
			{
				_player.Stop();
			}
			catch
			{
			}
			if (!_rpcConnected || _rpcClient == null)
			{
				return;
			}
			try
			{
				_rpcClient.ClearPresence();
				_rpcClient.Dispose();
			}
			catch (Exception ex)
			{
				Status = "Error disconnecting RPC: " + ex.Message + " | ";
			}
			finally
			{
				_rpcClient = null;
				_rpcConnected = false;
				Status = "RPC disconnected on app close. | ";
			}
		}
		catch (Exception ex2)
		{
			Status = "Error during cleanup: " + ex2.Message + " | ";
		}
	}
}
