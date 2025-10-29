using System.Collections.Generic;

namespace Voidstrap.Models.Persistable;

public class State
{
	public bool TestModeWarningShown { get; set; }

	public bool ShowBloxshadeWarning { get; set; }

	public bool IgnoreOutdatedChannel { get; set; }

	public bool WatcherRunning { get; set; }

	public bool PromptWebView2Install { get; set; } = true;

	public int LastPage { get; set; }

	public AppState Player { get; set; } = new AppState();

	public AppState Studio { get; set; } = new AppState();

	public WindowState SettingsWindow { get; set; } = new WindowState();

	public List<string> ModManifest { get; set; } = new List<string>();
}
