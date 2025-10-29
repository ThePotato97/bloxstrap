using System.Collections.Generic;
using Microsoft.Win32;
using Voidstrap.Enums;

namespace Voidstrap.Extensions;

public static class ThemeEx
{
	public static IReadOnlyCollection<Theme> Selections => (IReadOnlyCollection<Theme>)(object)new Theme[14]
	{
		Theme.Default,
		Theme.Dark,
		Theme.Light,
		Theme.Voidstrap,
		Theme.UltraGray,
		Theme.Blue,
		Theme.Cyan,
		Theme.Green,
		Theme.Orange,
		Theme.Pink,
		Theme.Purple,
		Theme.Berry,
		Theme.Red,
		Theme.Yellow
	};

	public static Theme GetFinal(this Theme dialogTheme)
	{
		if (dialogTheme != Theme.Default)
		{
			return dialogTheme;
		}
		using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
		object obj = registryKey?.GetValue("AppsUseLightTheme");
		if (obj is int && (int)obj == 0)
		{
			return Theme.Dark;
		}
		return Theme.Light;
	}
}
