using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WpfAnimatedGif;

namespace Voidstrap.UI.Elements.Bootstrapper;

public static class BackgroundManager
{
	private static MemoryStream? _gifStream;

	private const int MaxWidth = 1920;

	private const int MaxHeight = 1080;

	public static async Task SetBackgroundAsync(Image imageControl, string? customPath)
	{
		if (imageControl == null)
		{
			return;
		}
		if (string.IsNullOrWhiteSpace(customPath) || !File.Exists(customPath))
		{
			Console.WriteLine("[BackgroundManager] No valid custom background provided.");
			await ClearBackgroundAsync(imageControl);
			return;
		}
		bool isGif = Path.GetExtension(customPath).Equals(".gif", StringComparison.OrdinalIgnoreCase);
		try
		{
			await imageControl.Dispatcher.InvokeAsync(delegate
			{
				ImageBehavior.SetAnimatedSource(imageControl, null);
				imageControl.Source = null;
			}, DispatcherPriority.Render);
			if (!isGif)
			{
				await LoadStaticImageAsync(imageControl, customPath);
			}
			else
			{
				await LoadGifAsync(imageControl, customPath);
			}
		}
		catch (Exception ex)
		{
			Console.WriteLine("[BackgroundManager] Failed to load background: " + ex.Message);
			await ClearBackgroundAsync(imageControl);
		}
	}

	private static async Task LoadGifAsync(Image imageControl, string path)
	{
		try
		{
			byte[] gifData = await File.ReadAllBytesAsync(path).ConfigureAwait(continueOnCapturedContext: false);
			await imageControl.Dispatcher.InvokeAsync(delegate
			{
				_gifStream?.Dispose();
				_gifStream = new MemoryStream(gifData, writable: false);
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.StreamSource = _gifStream;
				bitmapImage.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
				bitmapImage.DecodePixelWidth = 1920;
				bitmapImage.DecodePixelHeight = 1080;
				bitmapImage.EndInit();
				bitmapImage.Freeze();
				ImageBehavior.SetAnimatedSource(imageControl, bitmapImage);
				ImageBehavior.SetRepeatBehavior(imageControl, RepeatBehavior.Forever);
			}, DispatcherPriority.Render);
		}
		catch (Exception ex)
		{
			Console.WriteLine("[BackgroundManager] GIF load failed: " + ex.Message);
			await ClearBackgroundAsync(imageControl);
		}
	}

	private static async Task LoadStaticImageAsync(Image imageControl, string path)
	{
		try
		{
			BitmapImage bitmap = await Task.Run(delegate
			{
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.UriSource = new Uri(path, UriKind.Absolute);
				bitmapImage.DecodePixelWidth = 1920;
				bitmapImage.DecodePixelHeight = 1080;
				bitmapImage.EndInit();
				bitmapImage.Freeze();
				return bitmapImage;
			}).ConfigureAwait(continueOnCapturedContext: false);
			await imageControl.Dispatcher.InvokeAsync(delegate
			{
				ImageBehavior.SetAnimatedSource(imageControl, null);
				imageControl.Source = bitmap;
			}, DispatcherPriority.Render);
		}
		catch (Exception ex)
		{
			Console.WriteLine("[BackgroundManager] Static image load failed: " + ex.Message);
			await ClearBackgroundAsync(imageControl);
		}
	}

	private static async Task ClearBackgroundAsync(Image imageControl)
	{
		await imageControl.Dispatcher.InvokeAsync(delegate
		{
			ImageBehavior.SetAnimatedSource(imageControl, null);
			imageControl.Source = null;
		}, DispatcherPriority.Render);
	}
}
