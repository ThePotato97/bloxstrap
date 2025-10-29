using System;
using System.IO;
using System.Security.Cryptography;
using Voidstrap.Models.SettingTasks.Base;
using Voidstrap.Utility;

namespace Voidstrap.Models.SettingTasks;

public class FontModPresetTask : StringBaseTask
{
	public FontModPresetTask()
		: base("ModPreset", "TextFont")
	{
		if (File.Exists(Paths.CustomFont))
		{
			OriginalState = Paths.CustomFont;
		}
	}

	public string? GetFileHash()
	{
		if (!File.Exists(Paths.CustomFont))
		{
			return null;
		}
		using FileStream inputStream = File.OpenRead(Paths.CustomFont);
		using MD5 mD = MD5.Create();
		return MD5Hash.Stringify(mD.ComputeHash(inputStream));
	}

	public override void Execute()
	{
		if (!string.IsNullOrEmpty(NewState) && !string.Equals(NewState, Paths.CustomFont, StringComparison.InvariantCultureIgnoreCase))
		{
			if (File.Exists(NewState))
			{
				string directoryName = Path.GetDirectoryName(Paths.CustomFont);
				if (directoryName != null)
				{
					Directory.CreateDirectory(directoryName);
				}
				Filesystem.AssertReadOnly(Paths.CustomFont);
				File.Copy(NewState, Paths.CustomFont, overwrite: true);
			}
		}
		else if (File.Exists(Paths.CustomFont))
		{
			Filesystem.AssertReadOnly(Paths.CustomFont);
			File.Delete(Paths.CustomFont);
		}
		OriginalState = NewState;
	}
}
