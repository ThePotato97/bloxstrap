using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Voidstrap.Enums;

namespace Voidstrap.UI.ViewModels.ContextMenu;

internal class GamePassConsoleViewModel : NotifyPropertyChangedViewModel
{
	private readonly HttpClient _httpClient = new HttpClient();

	public EventHandler? RequestCloseEvent;

	public ObservableCollection<GamePassData> GamePassesCollection { get; } = new ObservableCollection<GamePassData>();

	public GenericTriState LoadState { get; private set; } = GenericTriState.Unknown;

	public string ErrorMessage { get; private set; } = string.Empty;

	public ICommand CloseWindowCommand => new RelayCommand(RequestClose);

	public ICommand LoadGamePassesCommand { get; }

	public GamePassConsoleViewModel()
	{
		LoadGamePassesCommand = new AsyncRelayCommand<long>(LoadGamePassesAsync);
	}

	private async Task LoadGamePassesAsync(long userId)
	{
		LoadState = GenericTriState.Unknown;
		OnPropertyChanged("LoadState");
		try
		{
			ErrorMessage = string.Empty;
			GamePassesCollection.Clear();
			string requestUri = $"https://apis.roblox.com/game-passes/v1/users/{userId}/game-passes?count=101";
			GamePassResponse gamePassResponse = await _httpClient.GetFromJsonAsync<GamePassResponse>(requestUri);
			if (gamePassResponse?.GamePasses == null || gamePassResponse.GamePasses.Count == 0)
			{
				ErrorMessage = "No gamepasses found for this user.";
				LoadState = GenericTriState.Failed;
				OnPropertyChanged("ErrorMessage");
				OnPropertyChanged("LoadState");
				return;
			}
			foreach (GamePassData gp in gamePassResponse.GamePasses)
			{
				if (string.IsNullOrWhiteSpace(gp.Description))
				{
					gp.Description = "No description";
				}
				if (!gp.IsForSale || !gp.Price.HasValue)
				{
					gp.DisplayPrice = "Not for sale";
				}
				else
				{
					gp.DisplayPrice = $"{gp.Price}";
				}
				GamePassData gamePassData = gp;
				gamePassData.IconUrl = await GetThumbnailUrlAsync(gp.IconAssetId);
				GamePassesCollection.Add(gp);
			}
			LoadState = GenericTriState.Successful;
		}
		catch (HttpRequestException ex)
		{
			ErrorMessage = "Failed to fetch gamepasses: " + ex.Message;
			LoadState = GenericTriState.Failed;
		}
		catch (Exception ex2)
		{
			ErrorMessage = "Unexpected error: " + ex2.Message;
			LoadState = GenericTriState.Failed;
		}
		finally
		{
			OnPropertyChanged("ErrorMessage");
			OnPropertyChanged("LoadState");
			OnPropertyChanged("GamePassesCollection");
		}
	}

	private async Task<string> GetThumbnailUrlAsync(long assetId)
	{
		_ = 2;
		try
		{
			if (assetId <= 0)
			{
				return "https://tr.rbxcdn.com/6b05f76e9c083963b25a7e4216c86c93/150/150/Image/Png";
			}
			string requestUri = $"https://thumbnails.roblox.com/v1/assets?assetIds={assetId}&size=150x150&format=Png&isCircular=false";
			using HttpResponseMessage response = await _httpClient.GetAsync(requestUri);
			response.EnsureSuccessStatusCode();
			using Stream stream = await response.Content.ReadAsStreamAsync();
			using JsonDocument jsonDocument = await JsonDocument.ParseAsync(stream);
			string text = jsonDocument.RootElement.GetProperty("data")[0].GetProperty("imageUrl").GetString();
			return string.IsNullOrWhiteSpace(text) ? "https://tr.rbxcdn.com/6b05f76e9c083963b25a7e4216c86c93/150/150/Image/Png" : text;
		}
		catch
		{
			return "https://tr.rbxcdn.com/6b05f76e9c083963b25a7e4216c86c93/150/150/Image/Png";
		}
	}

	private void RequestClose()
	{
		RequestCloseEvent?.Invoke(this, EventArgs.Empty);
	}
}
