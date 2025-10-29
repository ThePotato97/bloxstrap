using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Windows;
using System.Windows.Markup;
using Voidstrap.Models.Persistable;
using Voidstrap.UI.ViewModels.Settings;
using Wpf.Ui.Controls;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class BehaviourPage : UiPage, IComponentConnector
{
	private readonly string instanceFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Voidstrap", "instance_id.txt");

	public BehaviourPage()
	{
		InitializeComponent();
		base.DataContext = new BehaviourViewModel();
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(instanceFilePath));
			if (File.Exists(instanceFilePath))
			{
				((BehaviourViewModel)base.DataContext).GameInstanceId = File.ReadAllText(instanceFilePath);
			}
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Failed to load saved settings.\n\nError: " + ex.Message);
		}
		JsonManager<State> state = App.State;
		if (state != null && state.Prop?.ShowBloxshadeWarning == true && AnselBanner != null)
		{
			AnselBanner.IsOpen = false;
		}
	}

	private async void BtnLaunchGame_Click(object sender, RoutedEventArgs e)
	{
		BehaviourViewModel obj = (BehaviourViewModel)base.DataContext;
		string text = obj.GameID?.Trim();
		string text2 = obj.GameInstanceId?.Trim();
		bool isPrivateServer = obj.IsPrivateServer;
		string text3 = obj.PrivateServerCode?.Trim();
		if (string.IsNullOrEmpty(text) && string.IsNullOrEmpty(text3))
		{
			Frontend.ShowMessageBox("Please enter a Game ID or a Private Server Link.");
			return;
		}
		try
		{
			if (!string.IsNullOrEmpty(text2))
			{
				Directory.CreateDirectory(Path.GetDirectoryName(instanceFilePath));
				File.WriteAllText(instanceFilePath, text2);
			}
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Failed to save Game Instance ID.\n\nError: " + ex.Message);
		}
		if (isPrivateServer && !string.IsNullOrEmpty(text3))
		{
			try
			{
				string text4 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Voidstrap");
				Directory.CreateDirectory(text4);
				File.WriteAllText(Path.Combine(text4, "PrivateServerCode.txt"), text3);
			}
			catch (Exception ex2)
			{
				Frontend.ShowMessageBox("Failed to save Private Server Code.\n\nError: " + ex2.Message);
			}
		}
		string text6;
		if (isPrivateServer)
		{
			if (string.IsNullOrEmpty(text3))
			{
				Frontend.ShowMessageBox("Please enter your Private Server Share Link or Code.");
				return;
			}
			string code = text3;
			string placeId = text;
			if (text3.StartsWith("https://www.roblox.com/share?", StringComparison.OrdinalIgnoreCase))
			{
				try
				{
					string text5 = HttpUtility.ParseQueryString(new Uri(text3).Query)["code"];
					if (!string.IsNullOrEmpty(text5))
					{
						code = text5;
					}
					using HttpClient client = new HttpClient(new HttpClientHandler
					{
						AllowAutoRedirect = false
					});
					HttpResponseMessage httpResponseMessage = await client.GetAsync(text3);
					if (httpResponseMessage.StatusCode == HttpStatusCode.Found && httpResponseMessage.Headers.Location != null)
					{
						Match match = Regex.Match(httpResponseMessage.Headers.Location.ToString(), "/games/(\\d+)/");
						if (match.Success)
						{
							placeId = match.Groups[1].Value;
						}
					}
				}
				catch (Exception ex3)
				{
					Frontend.ShowMessageBox("Failed to parse Roblox share link.\n\nError: " + ex3.Message);
					return;
				}
			}
			if (string.IsNullOrEmpty(placeId))
			{
				Frontend.ShowMessageBox("Could not detect Game ID from the share link.");
				return;
			}
			text6 = "https://www.roblox.com/share?code=" + Uri.EscapeDataString(code) + "&type=Server";
		}
		else
		{
			text6 = "https://www.roblox.com/games/start?placeId=" + text;
			if (!string.IsNullOrEmpty(text2))
			{
				text6 = text6 + "&gameInstanceId=" + Uri.EscapeDataString(text2);
			}
		}
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = text6,
				UseShellExecute = true
			});
			await Task.Run(delegate
			{
				Process process = null;
				while (process == null)
				{
					process = Process.GetProcessesByName("RobloxPlayerBeta").FirstOrDefault();
					Thread.Sleep(500);
				}
				Application.Current.Dispatcher.Invoke(delegate
				{
					Application.Current.Shutdown();
				});
			});
		}
		catch (Exception ex4)
		{
			Frontend.ShowMessageBox("Failed to launch the game.\n\nError: " + ex4.Message);
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
