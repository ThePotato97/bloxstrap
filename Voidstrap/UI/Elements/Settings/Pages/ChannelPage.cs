using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using Voidstrap.UI.Elements.Dialogs;
using Voidstrap.UI.ViewModels.Settings;
using Wpf.Ui.Controls;
using Wpf.Ui.Hardware;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class ChannelPage : UiPage, IComponentConnector
{
	public ChannelPage()
	{
		InitializeComponent();
		AutoUpdateRobloxVersionAsync();
		base.DataContext = new ChannelViewModel();
	}

	private void ToggleSwitch_Checked_1(object sender, RoutedEventArgs e)
	{
		HardwareAcceleration.DisableAllAnimations();
		HardwareAcceleration.FreeMemory();
		HardwareAcceleration.OptimizeVisualRendering();
		HardwareAcceleration.DisableTransparencyEffects();
		HardwareAcceleration.MinimizeMemoryFootprint();
	}

	private void ToggleSwitch_Unchecked_1(object sender, RoutedEventArgs e)
	{
		Frontend.ShowMessageBox("Please restart the application to re-enable animations.", MessageBoxImage.Exclamation);
	}

	private async Task AutoUpdateRobloxVersionAsync()
	{
		while (true)
		{
			try
			{
				await GetRobloxVersionAPPAsync();
			}
			catch (Exception)
			{
			}
			await Task.Delay(1000);
		}
	}

	private async Task GetRobloxVersionAPPAsync()
	{
		try
		{
			string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "LocalStorage");
			if (!Directory.Exists(path))
			{
				RobloxVersionAPP.Header = "Not Installed";
				return;
			}
			string[] files = Directory.GetFiles(path, "memProfStorage*.json", SearchOption.TopDirectoryOnly);
			if (files.Length == 0)
			{
				RobloxVersionAPP.Header = "Not Installed";
				return;
			}
			string version = null;
			string[] array = files;
			foreach (string path2 in array)
			{
				try
				{
					Match match = Regex.Match(await File.ReadAllTextAsync(path2), "\"AppVersion\"\\s*:\\s*\"([^\"]+)\"");
					if (match.Success)
					{
						version = match.Groups[1].Value;
						break;
					}
				}
				catch (IOException)
				{
				}
			}
			if (!string.IsNullOrWhiteSpace(version))
			{
				RobloxVersionAPP.Header = "Roblox " + version;
			}
			else
			{
				RobloxVersionAPP.Header = "Not Installed";
			}
		}
		catch (Exception ex2)
		{
			RobloxVersionAPP.Header = "Roblox Version Error: " + ex2.Message;
		}
	}

	private void ApplyNow_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			string path = Paths.Base;
			string sourcePath = Path.Combine(path, "AppSettings.json");
			string sourcePath2 = Path.Combine(path, "VoidstrapMods");
			foreach (string item in (from d in Directory.GetDirectories(folderPath)
				where d.EndsWith("strap", StringComparison.OrdinalIgnoreCase)
				select d).ToList())
			{
				string text = Path.Combine(item, "Settings.json");
				string text2 = Path.Combine(item, "Modifications");
				BackupIfExists(text);
				BackupIfExists(text2);
				SafeCopy(sourcePath, text);
				SafeCopy(sourcePath2, text2);
				Console.WriteLine("Updated: " + item);
			}
			Frontend.ShowMessageBox("Voidstrap data synchronized!");
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Error: " + ex.Message);
		}
	}

	private void SafeCopy(string sourcePath, string destPath)
	{
		if (File.Exists(sourcePath))
		{
			Directory.CreateDirectory(Path.GetDirectoryName(destPath));
			File.Copy(sourcePath, destPath, overwrite: true);
		}
		else if (Directory.Exists(sourcePath))
		{
			CopyDirectory(sourcePath, destPath);
		}
	}

	private void CopyDirectory(string sourceDir, string destDir)
	{
		Directory.CreateDirectory(destDir);
		string[] files = Directory.GetFiles(sourceDir);
		foreach (string text in files)
		{
			string destFileName = Path.Combine(destDir, Path.GetFileName(text));
			File.Copy(text, destFileName, overwrite: true);
		}
		files = Directory.GetDirectories(sourceDir);
		foreach (string text2 in files)
		{
			string destDir2 = Path.Combine(destDir, Path.GetFileName(text2));
			CopyDirectory(text2, destDir2);
		}
	}

	private void BackupIfExists(string path)
	{
		if (File.Exists(path))
		{
			File.Move(path, path + ".bak", overwrite: true);
		}
		else if (Directory.Exists(path))
		{
			string text = path + "_bak";
			if (Directory.Exists(text))
			{
				Directory.Delete(text, recursive: true);
			}
			Directory.Move(path, text);
		}
	}

	private async void Check_Click(object sender, RoutedEventArgs e)
	{
		_ = 2;
		try
		{
			string currentVersion = Assembly.GetExecutingAssembly().GetName().Version.ToString();
			string text = await GetLatestGitHubVersion();
			if (IsNewerVersion(text, currentVersion))
			{
				Frontend.ShowMessageBox("A new version (" + text + ") is available!");
				string requestUri = "https://github.com/voidstrap/Voidstrap/releases/latest/download/voidstrap.exe";
				string tempPath = Path.Combine(Path.GetTempPath(), "voidstrap_update.exe");
				using (HttpClient client = new HttpClient())
				{
					client.DefaultRequestHeaders.Add("User-Agent", "Voidstrap-Updater");
					await File.WriteAllBytesAsync(tempPath, await client.GetByteArrayAsync(requestUri));
				}
				Process.Start(new ProcessStartInfo
				{
					FileName = tempPath,
					UseShellExecute = true
				});
				Application.Current.Shutdown();
			}
			else
			{
				Frontend.ShowMessageBox("You are already running the latest version of Voidstrap.");
			}
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Error checking for updates:\n" + ex.Message);
		}
	}

	private async Task<string> GetLatestGitHubVersion()
	{
		using HttpClient client = new HttpClient();
		client.DefaultRequestHeaders.Add("User-Agent", "Voidstrap-Updater");
		string requestUri = "https://api.github.com/repos/voidstrap/Voidstrap/releases/latest";
		using JsonDocument jsonDocument = JsonDocument.Parse(await client.GetStringAsync(requestUri));
		return jsonDocument.RootElement.GetProperty("tag_name").GetString();
	}

	private bool IsNewerVersion(string latest, string current)
	{
		if (Version.TryParse(latest.TrimStart('v'), out Version result) && Version.TryParse(current, out Version result2))
		{
			return result > result2;
		}
		return false;
	}

	private void Button_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			string path = Path.Combine(Paths.Base, "AppSettings.json");
			if (File.Exists(path))
			{
				File.Delete(path);
			}
			Process.Start(Application.ResourceAssembly.Location);
			Application.Current.Shutdown();
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("An error occurred: " + ex.Message);
		}
	}

	private void OpenChannelListDialog_Click(object sender, RoutedEventArgs e)
	{
		ChannelListsDialog channelListsDialog = new ChannelListsDialog();
		channelListsDialog.Owner = Window.GetWindow(this);
		channelListsDialog.ShowDialog();
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
