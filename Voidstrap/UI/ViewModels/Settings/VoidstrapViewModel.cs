using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using ICSharpCode.SharpZipLib.Zip;
using Microsoft.Win32;
using Voidstrap.Resources;

namespace Voidstrap.UI.ViewModels.Settings;

public class VoidstrapViewModel : NotifyPropertyChangedViewModel
{
	public bool ShouldExportConfig { get; set; } = true;

	public bool HWAsselEnabled
	{
		get
		{
			return App.Settings.Prop.WPFSoftwareRender;
		}
		set
		{
			App.Settings.Prop.WPFSoftwareRender = value;
		}
	}

	public bool ShouldExportLogs { get; set; } = true;

	public ICommand ExportDataCommand => new RelayCommand(ExportData);

	private void ExportData()
	{
		string text = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			FileName = "Voidstrap-export-" + text + ".zip",
			Filter = Strings.FileTypes_ZipArchive + "|*.zip"
		};
		if (saveFileDialog.ShowDialog() != true)
		{
			return;
		}
		using MemoryStream memoryStream = new MemoryStream();
		using ZipOutputStream zipOutputStream = new ZipOutputStream(memoryStream);
		if (ShouldExportConfig)
		{
			List<string> files = new List<string>
			{
				App.Settings.FileLocation,
				App.State.FileLocation,
				App.FastFlags.FileLocation
			};
			AddFilesToZipStream(zipOutputStream, files, "Config/");
		}
		if (ShouldExportLogs && Directory.Exists(Paths.Logs))
		{
			IEnumerable<string> files2 = from x in Directory.GetFiles(Paths.Logs)
				where !x.Equals(App.Logger.FileLocation, StringComparison.OrdinalIgnoreCase)
				select x;
			AddFilesToZipStream(zipOutputStream, files2, "Logs/");
		}
		zipOutputStream.CloseEntry();
		zipOutputStream.Finish();
		memoryStream.Position = 0L;
		using FileStream destination = File.OpenWrite(saveFileDialog.FileName);
		memoryStream.CopyTo(destination);
		Process.Start("explorer.exe", "/select,\"" + saveFileDialog.FileName + "\"");
	}

	private void AddFilesToZipStream(ZipOutputStream zipStream, IEnumerable<string> files, string directory)
	{
		foreach (string file in files)
		{
			if (File.Exists(file))
			{
				ZipEntry zipEntry = new ZipEntry(directory + Path.GetFileName(file));
				zipEntry.DateTime = DateTime.Now;
				zipStream.PutNextEntry(zipEntry);
				using FileStream fileStream = File.OpenRead(file);
				fileStream.CopyTo(zipStream);
			}
		}
	}
}
