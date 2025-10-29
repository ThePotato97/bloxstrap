using System;
using System.Net.Http;
using System.Threading.Tasks;
using System.Timers;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Voidstrap.Enums;
using Voidstrap.Models;
using Voidstrap.Models.APIs.Roblox;
using Voidstrap.RobloxInterfaces;

namespace Voidstrap.UI.ViewModels.Installer;

public class CompletionViewModel : ObservableObject
{
	private readonly Timer _saveTimer = new Timer(5000.0);

	private bool _showLoadingError;

	private string _channelInfoLoadingText = "";

	private DeployInfo? _channelDeployInfo;

	private bool _showChannelWarning;

	private string _viewChannel;

	public ICommand LaunchSettingsCommand { get; }

	public ICommand LaunchRobloxCommand { get; }

	public bool ShowLoadingError
	{
		get
		{
			return _showLoadingError;
		}
		set
		{
			SetProperty(ref _showLoadingError, value, "ShowLoadingError");
		}
	}

	public string ChannelInfoLoadingText
	{
		get
		{
			return _channelInfoLoadingText;
		}
		set
		{
			SetProperty(ref _channelInfoLoadingText, value, "ChannelInfoLoadingText");
		}
	}

	public DeployInfo? ChannelDeployInfo
	{
		get
		{
			return _channelDeployInfo;
		}
		set
		{
			SetProperty(ref _channelDeployInfo, value, "ChannelDeployInfo");
		}
	}

	public bool ShowChannelWarning
	{
		get
		{
			return _showChannelWarning;
		}
		set
		{
			SetProperty(ref _showChannelWarning, value, "ShowChannelWarning");
		}
	}

	public string ViewChannel
	{
		get
		{
			return _viewChannel;
		}
		set
		{
			string text = value?.Trim() ?? "production";
			if (!(_viewChannel == text))
			{
				_viewChannel = text;
				OnPropertyChanged("ViewChannel");
				LoadChannelDeployInfoAsync(text);
				App.Settings.Prop.Channel = text;
				_saveTimer.Stop();
				_saveTimer.Start();
			}
		}
	}

	public event EventHandler<NextAction>? CloseWindowRequest;

	public CompletionViewModel()
	{
		LaunchSettingsCommand = new RelayCommand(delegate
		{
			this.CloseWindowRequest?.Invoke(this, NextAction.LaunchSettings);
		});
		LaunchRobloxCommand = new RelayCommand(delegate
		{
			this.CloseWindowRequest?.Invoke(this, NextAction.LaunchRoblox);
		});
		_viewChannel = App.Settings.Prop.Channel;
		LoadChannelDeployInfoAsync(App.Settings.Prop.Channel);
		_saveTimer.Elapsed += delegate
		{
			App.State.Save();
		};
		_saveTimer.AutoReset = false;
	}

	private async Task LoadChannelDeployInfoAsync(string channel)
	{
		try
		{
			ShowLoadingError = false;
			ChannelDeployInfo = null;
			ChannelInfoLoadingText = "Fetching latest deploy info, please wait...";
			OnPropertyChanged("ShowLoadingError");
			OnPropertyChanged("ChannelDeployInfo");
			OnPropertyChanged("ChannelInfoLoadingText");
			ClientVersion clientVersion = await Deployment.GetInfo(channel);
			ShowChannelWarning = clientVersion.IsBehindDefaultChannel;
			ChannelDeployInfo = new DeployInfo
			{
				Version = clientVersion.Version,
				VersionGuid = clientVersion.VersionGuid
			};
			App.State.Prop.IgnoreOutdatedChannel = true;
			OnPropertyChanged("ShowChannelWarning");
			OnPropertyChanged("ChannelDeployInfo");
		}
		catch (HttpRequestException)
		{
			ShowLoadingError = true;
			ChannelInfoLoadingText = "The channel is likely private or unreachable. Try using a version hash or change the channel.";
		}
		catch (TaskCanceledException)
		{
			ShowLoadingError = true;
			ChannelInfoLoadingText = "The request timed out. Please check your internet connection and try again.";
		}
		catch (Exception ex3)
		{
			ShowLoadingError = true;
			ChannelInfoLoadingText = "An unexpected error occurred: " + ex3.Message;
		}
		finally
		{
			OnPropertyChanged("ShowLoadingError");
			OnPropertyChanged("ChannelInfoLoadingText");
		}
	}
}
