using System;
using System.IO;
using System.Linq;
using System.Windows.Media;

namespace Voidstrap.UI.Elements.Bootstrapper;

public static class AudioPlayerHelper
{
	private static readonly MediaPlayer _player = new MediaPlayer();

	public static void PlayStartupAudio()
	{
		try
		{
			string text = Directory.GetFiles(Paths.Base, "startup_audio.*").FirstOrDefault();
			if (text != null)
			{
				_player.Stop();
				_player.Open(new Uri(text, UriKind.Absolute));
				_player.Volume = 0.3;
				_player.Play();
			}
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("AudioPlayerHelper::PlayStartupAudio", ex);
		}
	}

	public static void StopAudio()
	{
		try
		{
			_player.Stop();
			_player.Close();
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("AudioPlayerHelper::StopAudio", ex);
		}
	}
}
