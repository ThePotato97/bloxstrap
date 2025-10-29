using System;
using System.IO;

namespace Voidstrap.Utility;

internal static class Filesystem
{
	internal static long GetFreeDiskSpace(string path)
	{
		DriveInfo[] drives = DriveInfo.GetDrives();
		foreach (DriveInfo driveInfo in drives)
		{
			if (path.ToUpperInvariant().StartsWith(driveInfo.Name.ToUpperInvariant()))
			{
				return driveInfo.AvailableFreeSpace;
			}
		}
		return -1L;
	}

	internal static void AssertReadOnly(string filePath)
	{
		FileInfo fileInfo = new FileInfo(filePath);
		if (fileInfo.Exists && fileInfo.IsReadOnly)
		{
			fileInfo.IsReadOnly = false;
			App.Logger.WriteLine("Filesystem::AssertReadOnly", "The following file was set as read-only: " + filePath);
		}
	}

	internal static void AssertReadOnlyDirectory(string directoryPath)
	{
		DirectoryInfo directoryInfo = new DirectoryInfo(directoryPath);
		if (!directoryInfo.Exists)
		{
			return;
		}
		directoryInfo.Attributes = FileAttributes.Normal;
		FileSystemInfo[] fileSystemInfos = directoryInfo.GetFileSystemInfos("*", SearchOption.AllDirectories);
		foreach (FileSystemInfo fileSystemInfo in fileSystemInfos)
		{
			try
			{
				fileSystemInfo.Attributes = FileAttributes.Normal;
			}
			catch (Exception ex)
			{
				App.Logger.WriteLine("Filesystem::AssertReadOnlyDirectory", "Failed to change attributes for " + fileSystemInfo.FullName + ": " + ex.Message);
			}
		}
		App.Logger.WriteLine("Filesystem::AssertReadOnlyDirectory", "Removed read-only attributes from directory: " + directoryPath);
	}
}
