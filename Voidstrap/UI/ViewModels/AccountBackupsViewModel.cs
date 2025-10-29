using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Voidstrap.UI.ViewModels.ContextMenu;

namespace Voidstrap.UI.ViewModels;

public class AccountBackupsViewModel : INotifyPropertyChanged
{
	private readonly string _robloxCookiePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox\\\\LocalStorage\\\\RobloxCookies.dat");

	private readonly string _backupFolder = Path.Combine(Paths.Base, "ProfileBackupsAcc");

	private CancellationTokenSource? _cts;

	private BackupItem? _selected;

	private string _status = "Ready";

	private string _newBackupLabel = "";

	public ObservableCollection<BackupItem> Backups { get; } = new ObservableCollection<BackupItem>();

	public BackupItem? Selected
	{
		get
		{
			return _selected;
		}
		set
		{
			if (_selected != value)
			{
				_selected = value;
				OnPropertyChanged("Selected");
				CommandManager.InvalidateRequerySuggested();
			}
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

	public string NewBackupLabel
	{
		get
		{
			return _newBackupLabel;
		}
		set
		{
			_newBackupLabel = value;
			OnPropertyChanged("NewBackupLabel");
		}
	}

	public bool CookieDetected => File.Exists(_robloxCookiePath);

	public string CookiePath => _robloxCookiePath;

	public string BackupFolder => _backupFolder;

	public ICommand RefreshCommand { get; }

	public ICommand CreateBackupCommand { get; }

	public ICommand RestoreBackupCommand { get; }

	public ICommand DeleteBackupCommand { get; }

	public ICommand OpenBackupsFolderCommand { get; }

	public ICommand LogoutCommand { get; }

	public event PropertyChangedEventHandler? PropertyChanged;

	private void OnPropertyChanged(string n)
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
	}

	public AccountBackupsViewModel()
	{
		Directory.CreateDirectory(_backupFolder);
		RefreshCommand = new RelayCommand((Action<object?>)async delegate
		{
			await RefreshAsync();
		}, (Predicate<object?>?)null);
		CreateBackupCommand = new RelayCommand((Action<object?>)async delegate
		{
			await CreateBackupAsync();
		}, (Predicate<object?>?)null);
		RestoreBackupCommand = new RelayCommand(async delegate
		{
			await RestoreAsync();
		}, (object? _) => Selected != null);
		DeleteBackupCommand = new RelayCommand(delegate
		{
			DeleteSelected();
		}, (object? _) => Selected != null);
		OpenBackupsFolderCommand = new RelayCommand((Action<object?>)delegate
		{
			OpenBackupsFolder();
		}, (Predicate<object?>?)null);
		LogoutCommand = new RelayCommand((Action<object?>)delegate
		{
			Logout();
		}, (Predicate<object?>?)null);
		RefreshAsync();
	}

	private async Task RefreshAsync()
	{
		_cts?.Cancel();
		_cts = new CancellationTokenSource();
		CancellationToken token = _cts.Token;
		try
		{
			Status = "Scanning backups...";
			Backups.Clear();
			await Task.Run(delegate
			{
				DirectoryInfo directoryInfo = new DirectoryInfo(_backupFolder);
				if (directoryInfo.Exists)
				{
					List<BackupItem> items = (from f in directoryInfo.EnumerateFiles("*.dat", SearchOption.TopDirectoryOnly)
						orderby f.CreationTimeUtc descending
						select new BackupItem
						{
							FileName = f.Name,
							FullPath = f.FullName,
							CreatedUtc = f.CreationTimeUtc
						}).ToList();
					Application.Current.Dispatcher.Invoke(delegate
					{
						foreach (BackupItem item in items)
						{
							Backups.Add(item);
						}
					});
				}
			}, token);
			Status = $"Found {Backups.Count} backup(s).";
			OnPropertyChanged("CookieDetected");
			OnPropertyChanged("CookiePath");
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex2)
		{
			Status = "Error: " + ex2.Message;
		}
	}

	private async Task CreateBackupAsync()
	{
		_ = 1;
		try
		{
			if (!File.Exists(_robloxCookiePath))
			{
				Frontend.ShowMessageBox("RobloxCookies.dat not found.\nLog into Roblox at least once.");
				return;
			}
			EnsureRobloxClosed();
			Status = "Creating backup...";
			string text = Sanitize(_newBackupLabel);
			string fileName = (string.IsNullOrWhiteSpace(text) ? $"cookie_{DateTime.Now:yyyyMMdd_HHmmss_fff}.dat" : ("cookie_" + text + ".dat"));
			string dest = Path.Combine(_backupFolder, fileName);
			await CopyWithRetryAsync(_robloxCookiePath, dest);
			Status = "Backup created: " + fileName;
			_newBackupLabel = "";
			OnPropertyChanged("NewBackupLabel");
			await RefreshAsync();
		}
		catch (Exception ex)
		{
			Status = "Backup failed: " + ex.Message;
			Frontend.ShowMessageBox(ex.Message);
		}
	}

	private async Task RestoreAsync()
	{
		if (Selected == null)
		{
			return;
		}
		try
		{
			EnsureRobloxClosed();
			Status = "Switching account...";
			string dest = Path.Combine(_backupFolder, $"_auto_before_restore_{DateTime.Now:yyyyMMdd_HHmmss}.dat");
			if (File.Exists(_robloxCookiePath))
			{
				await CopyWithRetryAsync(_robloxCookiePath, dest);
			}
			await CopyWithRetryAsync(Selected.FullPath, _robloxCookiePath, overwrite: true);
			Status = "Switched to: " + Selected.FileName;
			Frontend.ShowMessageBox("Switched to backup:\n" + Selected.FileName);
		}
		catch (Exception ex)
		{
			Status = "Restore failed: " + ex.Message;
			Frontend.ShowMessageBox(ex.Message);
		}
	}

	private void DeleteSelected()
	{
		if (Selected == null)
		{
			return;
		}
		try
		{
			File.Delete(Selected.FullPath);
			Backups.Remove(Selected);
			Selected = null;
			Status = "Backup deleted.";
		}
		catch (Exception ex)
		{
			Status = "Delete failed: " + ex.Message;
		}
	}

	private void OpenBackupsFolder()
	{
		try
		{
			if (!Directory.Exists(_backupFolder))
			{
				Directory.CreateDirectory(_backupFolder);
			}
			Process.Start(new ProcessStartInfo
			{
				FileName = _backupFolder,
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			Status = "Failed to open folder: " + ex.Message;
		}
	}

	private void Logout()
	{
		try
		{
			if (File.Exists(CookiePath))
			{
				File.Delete(CookiePath);
				Status = "Logged out — Roblox cookie deleted.";
				OnPropertyChanged("CookieDetected");
			}
			else
			{
				Status = "No Roblox cookie found to remove.";
			}
		}
		catch (Exception ex)
		{
			Status = "Logout failed: " + ex.Message;
		}
	}

	private static async Task CopyWithRetryAsync(string src, string dest, bool overwrite = false, int retries = 5)
	{
		for (int i = 0; i < retries; i++)
		{
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(dest));
				using FileStream s = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read);
				using FileStream d = new FileStream(dest, (!overwrite) ? FileMode.CreateNew : FileMode.Create, FileAccess.Write, FileShare.None);
				await s.CopyToAsync(d);
				break;
			}
			catch (IOException) when (i < retries - 1)
			{
				await Task.Delay(150);
			}
		}
	}

	private static void EnsureRobloxClosed()
	{
		string[] array = new string[4] { "RobloxPlayerBeta", "RobloxStudioBeta", "RobloxPlayer", "Roblox" };
		for (int i = 0; i < array.Length; i++)
		{
			Process[] processesByName = Process.GetProcessesByName(array[i]);
			for (int j = 0; j < processesByName.Length; j++)
			{
				if (!processesByName[j].HasExited)
				{
					throw new IOException("Close all Roblox instances before switching accounts.");
				}
			}
		}
	}

	private static string Sanitize(string input)
	{
		if (string.IsNullOrWhiteSpace(input))
		{
			return string.Empty;
		}
		return Regex.Replace(Regex.Replace(input.Trim(), "[^A-Za-z0-9 _\\-]", ""), "\\s+", "_");
	}
}
