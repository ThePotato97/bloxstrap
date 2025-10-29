using System;

namespace Voidstrap.UI.ViewModels;

public sealed class BackupItem
{
	public string FileName { get; init; } = "";

	public string FullPath { get; init; } = "";

	public DateTime CreatedUtc { get; init; }

	public string Display => $"{FileName} — {CreatedUtc.ToLocalTime():g}";
}
