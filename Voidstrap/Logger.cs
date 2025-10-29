using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Voidstrap.Resources;
using Voidstrap.UI;

namespace Voidstrap;

public class Logger : IDisposable
{
	private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);

	private FileStream? _fileStream;

	private const int MaxHistoryEntries = 150;

	public List<string> History { get; } = new List<string>();

	public bool Initialized { get; private set; }

	public bool NoWriteMode { get; private set; }

	public string? FileLocation { get; private set; }

	public string AsDocument => string.Join('\n', History);

	public void Initialize(bool useTempDir = false)
	{
		if (Initialized)
		{
			WriteLine("Logger::Initialize", "Logger is already initialized");
			return;
		}
		string text = (useTempDir ? Path.Combine(Paths.TempLogs) : Path.Combine(Paths.Base, "Logs"));
		Directory.CreateDirectory(text);
		string text2 = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");
		string path = "Voidstrap_" + text2 + ".log";
		string text3 = (FileLocation = Path.Combine(text, path));
		try
		{
			_fileStream = new FileStream(text3, FileMode.Create, FileAccess.Write, FileShare.Read, 4096, useAsync: true);
			Initialized = true;
			if (History.Count > 0)
			{
				WriteToLogAsync(string.Join("\r\n", History));
			}
			WriteLine("Logger::Initialize", "Logger initialized at " + text3);
			CleanupOldLogs(text);
		}
		catch (UnauthorizedAccessException)
		{
			if (!NoWriteMode)
			{
				WriteLine("Logger::Initialize", "No write access to " + text);
				Frontend.ShowMessageBox(string.Format(Strings.Logger_NoWriteMode, text), MessageBoxImage.Exclamation);
				NoWriteMode = true;
			}
		}
		catch (IOException ex2)
		{
			WriteLine("Logger::Initialize", "Failed to initialize due to IO exception: " + ex2.Message);
		}
	}

	private void CleanupOldLogs(string directory)
	{
		if (!Paths.Initialized || !Directory.Exists(directory))
		{
			return;
		}
		FileInfo[] files = new DirectoryInfo(directory).GetFiles();
		foreach (FileInfo fileInfo in files)
		{
			if (!(fileInfo.LastWriteTimeUtc.AddDays(7.0) > DateTime.UtcNow))
			{
				try
				{
					fileInfo.Delete();
					WriteLine("Logger::Cleanup", "Deleted old log file '" + fileInfo.Name + "'");
				}
				catch (Exception ex)
				{
					WriteLine("Logger::Cleanup", "Failed to delete log '" + fileInfo.Name + "'");
					WriteException("Logger::Cleanup", ex);
				}
			}
		}
	}

	private void WriteLine(string message)
	{
		string text = DateTime.UtcNow.ToString("s") + "Z";
		string text2 = message.Replace(Paths.UserProfile, "%UserProfile%", StringComparison.InvariantCultureIgnoreCase);
		string text3 = text + " " + text2;
		History.Add(text3);
		if (History.Count > 150)
		{
			History.RemoveAt(0);
		}
		WriteToLogAsync(text3);
	}

	public void WriteLine(string identifier, string message)
	{
		WriteLine("[" + identifier + "] " + message);
	}

	public void WriteException(string identifier, Exception ex)
	{
		string value = $"0x{ex.HResult:X8}";
		WriteLine($"[{identifier}] ({value}) {ex}");
	}

	private async Task WriteToLogAsync(string message)
	{
		if (!Initialized || _fileStream == null)
		{
			return;
		}
		byte[] buffer = Encoding.UTF8.GetBytes(message + "\r\n");
		try
		{
			await _semaphore.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
			await _fileStream.WriteAsync(buffer, 0, buffer.Length).ConfigureAwait(continueOnCapturedContext: false);
			await _fileStream.FlushAsync().ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (ObjectDisposedException)
		{
		}
		finally
		{
			_semaphore.Release();
		}
	}

	public void Dispose()
	{
		_fileStream?.Dispose();
		_semaphore.Dispose();
	}
}
