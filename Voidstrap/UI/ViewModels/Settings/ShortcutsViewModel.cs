using Voidstrap.Models.SettingTasks;
using Voidstrap.Resources;

namespace Voidstrap.UI.ViewModels.Settings;

public class ShortcutsViewModel : NotifyPropertyChangedViewModel
{
	public bool IsStudioOptionVisible => App.IsStudioVisible;

	public ShortcutTask DesktopIconTask { get; } = new ShortcutTask("Desktop", Paths.Desktop, "Voidstrap.lnk");

	public ShortcutTask StartMenuIconTask { get; } = new ShortcutTask("StartMenu", Paths.WindowsStartMenu, "Voidstrap.lnk");

	public ShortcutTask PlayerIconTask { get; } = new ShortcutTask("RobloxPlayer", Paths.Desktop, Strings.LaunchMenu_LaunchRoblox + ".lnk", "-player");

	public ShortcutTask StudioIconTask { get; } = new ShortcutTask("RobloxStudio", Paths.Desktop, Strings.LaunchMenu_LaunchRobloxStudio + ".lnk", "-studio");

	public ShortcutTask SettingsIconTask { get; } = new ShortcutTask("Settings", Paths.Desktop, Strings.Menu_Title + ".lnk", "-settings");

	public ExtractIconsTask ExtractIconsTask { get; } = new ExtractIconsTask();
}
