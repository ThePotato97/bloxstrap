using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Voidstrap.Integrations;
using Voidstrap.Models;
using Voidstrap.Resources;
using Voidstrap.UI.Elements.ContextMenu;

namespace Voidstrap.UI.ViewModels.Settings;

public class IntegrationsViewModel : NotifyPropertyChangedViewModel
{
	private readonly ActivityWatcher _watcher;

	public ICommand AddIntegrationCommand => new RelayCommand(AddIntegration);

	public ICommand DeleteIntegrationCommand => new RelayCommand(DeleteIntegration);

	public ICommand BrowseIntegrationLocationCommand => new RelayCommand(BrowseIntegrationLocation);

	public ICommand OpenHistoryWindowCommand { get; }

	public ICommand MusicWindowCommand { get; }

	public ICommand RPCWindowCommand { get; }

	public bool ActivityTrackingEnabled
	{
		get
		{
			return App.Settings.Prop.EnableActivityTracking;
		}
		set
		{
			App.Settings.Prop.EnableActivityTracking = value;
			if (!value)
			{
				ShowServerDetailsEnabled = value;
				DisableAppPatchEnabled = value;
				DiscordActivityEnabled = value;
				DiscordActivityJoinEnabled = value;
				OnPropertyChanged("ShowServerDetailsEnabled");
				OnPropertyChanged("DisableAppPatchEnabled");
				OnPropertyChanged("DiscordActivityEnabled");
				OnPropertyChanged("DiscordActivityJoinEnabled");
			}
		}
	}

	public bool ShowServerDetailsEnabled
	{
		get
		{
			return App.Settings.Prop.ShowServerDetails;
		}
		set
		{
			App.Settings.Prop.ShowServerDetails = value;
		}
	}

	public bool exitondissy
	{
		get
		{
			return App.Settings.Prop.exitondissy;
		}
		set
		{
			App.Settings.Prop.exitondissy = value;
		}
	}

	public string gamename
	{
		get
		{
			return App.Settings.Prop.CustomGameName;
		}
		set
		{
			App.Settings.Prop.CustomGameName = value;
		}
	}

	public bool ServerUptimeBetterBLOXcuzitsbetterXD
	{
		get
		{
			return App.Settings.Prop.ServerUptimeBetterBLOXcuzitsbetterXD;
		}
		set
		{
			App.Settings.Prop.ServerUptimeBetterBLOXcuzitsbetterXD = value;
		}
	}

	public string gameimage
	{
		get
		{
			return App.Settings.Prop.UseCustomIcon;
		}
		set
		{
			App.Settings.Prop.UseCustomIcon = value;
		}
	}

	public bool PlayerLogsEnabled
	{
		get
		{
			return App.FastFlags.GetPreset("Players.LogLevel") == "trace";
		}
		set
		{
			App.FastFlags.SetPreset("Players.LogLevel", value ? "trace" : null);
			App.FastFlags.SetPreset("Players.LogPattern", value ? "ExpChat/mountClientApp" : null);
		}
	}

	public bool DiscordActivityEnabled
	{
		get
		{
			return App.Settings.Prop.UseDiscordRichPresence;
		}
		set
		{
			App.Settings.Prop.UseDiscordRichPresence = value;
			if (!value)
			{
				DiscordActivityJoinEnabled = value;
				DiscordAccountOnProfile = value;
				GameIconChecked = value;
				ServerLocationGame = value;
				OnPropertyChanged("DiscordActivityJoinEnabled");
				OnPropertyChanged("DiscordAccountOnProfile");
				OnPropertyChanged("GameIconChecked");
				OnPropertyChanged("ServerLocationGame");
			}
		}
	}

	public bool UncapFPS
	{
		get
		{
			return RobloxSettings.IsUncapped();
		}
		set
		{
			RobloxSettings.SetUncapped(value);
		}
	}

	public bool DiscordActivityJoinEnabled
	{
		get
		{
			return !App.Settings.Prop.HideRPCButtons;
		}
		set
		{
			App.Settings.Prop.HideRPCButtons = !value;
		}
	}

	public bool DiscordAccountOnProfile
	{
		get
		{
			return App.Settings.Prop.ShowAccountOnRichPresence;
		}
		set
		{
			App.Settings.Prop.ShowAccountOnRichPresence = value;
		}
	}

	public bool GameIconChecked
	{
		get
		{
			return App.Settings.Prop.GameIconChecked;
		}
		set
		{
			App.Settings.Prop.GameIconChecked = value;
		}
	}

	public bool GameNameChecked
	{
		get
		{
			return App.Settings.Prop.GameNameChecked;
		}
		set
		{
			App.Settings.Prop.GameNameChecked = value;
		}
	}

	public bool GameCreatorChecked
	{
		get
		{
			return App.Settings.Prop.GameCreatorChecked;
		}
		set
		{
			App.Settings.Prop.GameCreatorChecked = value;
		}
	}

	public bool GameStatusChecked
	{
		get
		{
			return App.Settings.Prop.GameStatusChecked;
		}
		set
		{
			App.Settings.Prop.GameStatusChecked = value;
		}
	}

	public bool ServerLocationGame
	{
		get
		{
			return App.Settings.Prop.ServerLocationGame;
		}
		set
		{
			App.Settings.Prop.ServerLocationGame = value;
		}
	}

	public bool DisableAppPatchEnabled
	{
		get
		{
			return App.Settings.Prop.UseDisableAppPatch;
		}
		set
		{
			App.Settings.Prop.UseDisableAppPatch = value;
		}
	}

	public ObservableCollection<CustomIntegration> CustomIntegrations
	{
		get
		{
			return App.Settings.Prop.CustomIntegrations;
		}
		set
		{
			App.Settings.Prop.CustomIntegrations = value;
		}
	}

	public CustomIntegration? SelectedCustomIntegration { get; set; }

	public int SelectedCustomIntegrationIndex { get; set; }

	public bool IsCustomIntegrationSelected => SelectedCustomIntegration != null;

	public IntegrationsViewModel(ActivityWatcher watcher)
	{
		_watcher = watcher;
		OpenHistoryWindowCommand = new RelayCommand(OpenHistoryWindow);
		MusicWindowCommand = new RelayCommand(MusicPlayerWindow);
		RPCWindowCommand = new RelayCommand(RPCUIWindow);
	}

	private void AddIntegration()
	{
		CustomIntegrations.Add(new CustomIntegration
		{
			Name = Strings.Menu_Integrations_Custom_NewIntegration
		});
		SelectedCustomIntegrationIndex = CustomIntegrations.Count - 1;
		OnPropertyChanged("SelectedCustomIntegrationIndex");
		OnPropertyChanged("IsCustomIntegrationSelected");
	}

	private void OpenHistoryWindow()
	{
		new ServerHistory(_watcher).Show();
	}

	private void MusicPlayerWindow()
	{
		new MusicPlayer(_watcher).Show();
	}

	private void RPCUIWindow()
	{
		new RPCWindow().Show();
	}

	private void DeleteIntegration()
	{
		if (SelectedCustomIntegration != null)
		{
			CustomIntegrations.Remove(SelectedCustomIntegration);
			if (CustomIntegrations.Count > 0)
			{
				SelectedCustomIntegrationIndex = CustomIntegrations.Count - 1;
				OnPropertyChanged("SelectedCustomIntegrationIndex");
			}
			OnPropertyChanged("IsCustomIntegrationSelected");
		}
	}

	private void BrowseIntegrationLocation()
	{
		if (SelectedCustomIntegration != null)
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Filter = Strings.Menu_AllFiles + "|*.*"
			};
			if (openFileDialog.ShowDialog() == true)
			{
				SelectedCustomIntegration.Name = openFileDialog.SafeFileName;
				SelectedCustomIntegration.Location = openFileDialog.FileName;
				OnPropertyChanged("SelectedCustomIntegration");
			}
		}
	}
}
