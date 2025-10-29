using System;
using System.Collections.Generic;
using System.IO;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Voidstrap.UI.ViewModels.ContextMenu;

public sealed class PlaybackService : IDisposable
{
	private WasapiOut? _outputDevice;

	private MediaFoundationReader? _reader;

	private readonly Queue<TrackItem> _queue = new Queue<TrackItem>();

	private readonly Random _rng = new Random();

	private float _volume = 1f;

	public bool IsPlaying { get; private set; }

	public bool Shuffle { get; set; }

	public bool Repeat { get; set; }

	public double Volume
	{
		get
		{
			return _volume;
		}
		set
		{
			_volume = (float)Math.Clamp(value, 0.0, 1.0);
			if (_outputDevice != null)
			{
				_outputDevice.Volume = _volume;
			}
		}
	}

	public TimeSpan Position => _reader?.CurrentTime ?? TimeSpan.Zero;

	public TrackItem? Current { get; private set; }

	public event EventHandler<TrackItem>? TrackChanged;

	public event EventHandler? PlayStateChanged;

	public void Play(TrackItem track)
	{
		StopInternal();
		if (track == null || (!string.IsNullOrWhiteSpace(track.FilePath) && !File.Exists(track.FilePath)))
		{
			return;
		}
		try
		{
			_reader = new MediaFoundationReader(track.FilePath);
			track.Duration = _reader.TotalTime;
			_outputDevice = new WasapiOut(AudioClientShareMode.Shared, useEventSync: false, 200);
			_outputDevice.Init(_reader);
			_outputDevice.Volume = _volume;
			_outputDevice.PlaybackStopped += delegate(object? _, StoppedEventArgs e)
			{
				if (e.Exception == null)
				{
					HandleTrackFinished();
				}
			};
			_outputDevice.Play();
			IsPlaying = true;
			Current = track;
			this.TrackChanged?.Invoke(this, track);
			this.PlayStateChanged?.Invoke(this, EventArgs.Empty);
		}
		catch (Exception)
		{
			StopInternal();
		}
	}

	public void PlayPause()
	{
		if (_outputDevice != null)
		{
			if (IsPlaying)
			{
				_outputDevice.Pause();
				IsPlaying = false;
			}
			else
			{
				_outputDevice.Play();
				IsPlaying = true;
			}
			this.PlayStateChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	public void Next()
	{
		TrackItem nextTrack = GetNextTrack();
		if (nextTrack != null)
		{
			Play(nextTrack);
		}
		else
		{
			StopInternal();
		}
	}

	public void Previous()
	{
		if (Position > TimeSpan.FromSeconds(3.0))
		{
			Seek(TimeSpan.Zero);
		}
		else if (Current != null)
		{
			Play(Current);
		}
	}

	public void Seek(TimeSpan t)
	{
		if (_reader != null && t < _reader.TotalTime)
		{
			_reader.CurrentTime = t;
		}
	}

	public void Enqueue(TrackItem track)
	{
		if (track != null)
		{
			_queue.Enqueue(track);
		}
	}

	public void ClearQueue()
	{
		_queue.Clear();
	}

	private void HandleTrackFinished()
	{
		if (Repeat && Current != null)
		{
			Play(Current);
			return;
		}
		TrackItem nextTrack = GetNextTrack();
		if (nextTrack != null)
		{
			Play(nextTrack);
		}
		else
		{
			StopInternal();
		}
	}

	private TrackItem? GetNextTrack()
	{
		if (_queue.Count == 0)
		{
			return null;
		}
		if (Shuffle)
		{
			TrackItem[] array = _queue.ToArray();
			int num = _rng.Next(array.Length);
			TrackItem trackItem = array[num];
			_queue.Clear();
			TrackItem[] array2 = array;
			foreach (TrackItem trackItem2 in array2)
			{
				if (trackItem2 != trackItem)
				{
					_queue.Enqueue(trackItem2);
				}
			}
			return trackItem;
		}
		return _queue.Dequeue();
	}

	private void StopInternal()
	{
		try
		{
			_outputDevice?.Stop();
		}
		catch
		{
		}
		_outputDevice?.Dispose();
		_reader?.Dispose();
		_outputDevice = null;
		_reader = null;
		IsPlaying = false;
		this.PlayStateChanged?.Invoke(this, EventArgs.Empty);
	}

	public void Dispose()
	{
		StopInternal();
		GC.SuppressFinalize(this);
	}
}
