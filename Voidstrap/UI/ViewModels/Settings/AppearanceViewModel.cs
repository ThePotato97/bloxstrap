using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Input;
using ICSharpCode.SharpZipLib.Zip;
using Microsoft.Win32;
using Voidstrap.Enums;
using Voidstrap.Extensions;
using Voidstrap.Models;
using Voidstrap.Resources;
using Voidstrap.UI.Elements.Bootstrapper;
using Voidstrap.UI.Elements.Dialogs;
using Voidstrap.UI.Elements.Editor;
using Voidstrap.UI.Elements.Settings;

namespace Voidstrap.UI.ViewModels.Settings;

public class AppearanceViewModel : NotifyPropertyChangedViewModel
{
	public static class AudioEvents
	{
		public static event Action<string?>? StartupAudioChanged;

		public static void RaiseStartupAudioChanged(string? path)
		{
			AudioEvents.StartupAudioChanged?.Invoke(path);
		}
	}

	private readonly Page _page;

	private readonly MediaPlayer _audioPlayer = new MediaPlayer();

	public ICommand PreviewBootstrapperCommand => new RelayCommand(PreviewBootstrapper);

	public ICommand BrowseCustomIconLocationCommand => new RelayCommand(BrowseCustomIconLocation);

	public ICommand AddCustomThemeCommand => new RelayCommand(AddCustomTheme);

	public ICommand DeleteCustomThemeCommand => new RelayCommand(DeleteCustomTheme);

	public ICommand RenameCustomThemeCommand => new RelayCommand(RenameCustomTheme);

	public ICommand EditCustomThemeCommand => new RelayCommand(EditCustomTheme);

	public ICommand ExportCustomThemeCommand => new RelayCommand(ExportCustomTheme);

	public ICommand ImportBackgroundCommand { get; }

	public ICommand RemoveBackgroundCommand { get; }

	public ICommand ImportStartupAudioCommand { get; }

	public ICommand RemoveStartupAudioCommand { get; }

	public IEnumerable<Theme> Themes { get; } = Enum.GetValues(typeof(Theme)).Cast<Theme>();

	public Theme Theme
	{
		get
		{
			return App.Settings.Prop.Theme;
		}
		set
		{
			App.Settings.Prop.Theme = value;
			((MainWindow)Window.GetWindow(_page)).ApplyTheme();
		}
	}

	public static List<string> Languages => Locale.GetLanguages();

	public string SelectedLanguage
	{
		get
		{
			return Locale.SupportedLocales[App.Settings.Prop.Locale];
		}
		set
		{
			App.Settings.Prop.Locale = Locale.GetIdentifierFromName(value);
		}
	}

	public IEnumerable<BootstrapperStyle> Dialogs { get; } = BootstrapperStyleEx.Selections;

	public BootstrapperStyle Dialog
	{
		get
		{
			return App.Settings.Prop.BootstrapperStyle;
		}
		set
		{
			App.Settings.Prop.BootstrapperStyle = value;
			OnPropertyChanged("CustomThemesExpanded");
		}
	}

	public bool CustomThemesExpanded => App.Settings.Prop.BootstrapperStyle == BootstrapperStyle.CustomDialog;

	public ObservableCollection<BootstrapperIconEntry> Icons { get; set; } = new ObservableCollection<BootstrapperIconEntry>();

	public BootstrapperIcon Icon
	{
		get
		{
			return App.Settings.Prop.BootstrapperIcon;
		}
		set
		{
			App.Settings.Prop.BootstrapperIcon = value;
		}
	}

	public string Title
	{
		get
		{
			return App.Settings.Prop.BootstrapperTitle;
		}
		set
		{
			App.Settings.Prop.BootstrapperTitle = value;
		}
	}

	public string CustomIconLocation
	{
		get
		{
			return App.Settings.Prop.BootstrapperIconCustomLocation;
		}
		set
		{
			if (string.IsNullOrEmpty(value))
			{
				if (App.Settings.Prop.BootstrapperIcon == BootstrapperIcon.IconCustom)
				{
					App.Settings.Prop.BootstrapperIcon = BootstrapperIcon.IconVoidstrap;
				}
			}
			else
			{
				App.Settings.Prop.BootstrapperIcon = BootstrapperIcon.IconCustom;
			}
			App.Settings.Prop.BootstrapperIconCustomLocation = value;
			OnPropertyChanged("Icon");
			OnPropertyChanged("Icons");
		}
	}

	public string? SelectedCustomTheme
	{
		get
		{
			return App.Settings.Prop.SelectedCustomTheme;
		}
		set
		{
			App.Settings.Prop.SelectedCustomTheme = value;
			OnPropertyChanged("IsCustomThemeSelected");
		}
	}

	public string SelectedCustomThemeName { get; set; } = "";

	public int SelectedCustomThemeIndex { get; set; }

	public ObservableCollection<string> CustomThemes { get; set; } = new ObservableCollection<string>();

	public bool IsCustomThemeSelected => SelectedCustomTheme != null;

	public AppearanceViewModel(Page page)
	{
		ImportBackgroundCommand = new RelayCommand(ImportBackground);
		RemoveBackgroundCommand = new RelayCommand(RemoveBackground);
		ImportStartupAudioCommand = new RelayCommand(ImportStartupAudio);
		RemoveStartupAudioCommand = new RelayCommand(RemoveStartupAudio);
		_page = page;
		foreach (BootstrapperIcon selection in BootstrapperIconEx.Selections)
		{
			Icons.Add(new BootstrapperIconEntry
			{
				IconType = selection
			});
		}
		PopulateCustomThemes();
	}

	private void PreviewBootstrapper()
	{
		IBootstrapperDialog bootstrapperDialog = App.Settings.Prop.BootstrapperStyle.GetNew();
		bootstrapperDialog.Message = ((App.Settings.Prop.BootstrapperStyle == BootstrapperStyle.ByfronDialog) ? Strings.Bootstrapper_StylePreview_ImageCancel : Strings.Bootstrapper_StylePreview_TextCancel);
		bootstrapperDialog.CancelEnabled = true;
		AudioPlayerHelper.PlayStartupAudio();
		if (bootstrapperDialog is Window window)
		{
			window.Closed += delegate
			{
				AudioPlayerHelper.StopAudio();
			};
		}
		bootstrapperDialog.ShowBootstrapper();
	}

	private void BrowseCustomIconLocation()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Filter = Strings.Menu_IconFiles + "|*.ico"
		};
		if (openFileDialog.ShowDialog() == true)
		{
			CustomIconLocation = openFileDialog.FileName;
		}
	}

	private void AddCustomTheme()
	{
		AddCustomThemeDialog addCustomThemeDialog = new AddCustomThemeDialog();
		addCustomThemeDialog.ShowDialog();
		if (addCustomThemeDialog.Created)
		{
			CustomThemes.Add(addCustomThemeDialog.ThemeName);
			SelectedCustomThemeIndex = CustomThemes.Count - 1;
			OnPropertyChanged("SelectedCustomThemeIndex");
			OnPropertyChanged("IsCustomThemeSelected");
			if (addCustomThemeDialog.OpenEditor)
			{
				EditCustomTheme();
			}
		}
	}

	private void ImportStartupAudio()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "Select a Startup Sound",
			Filter = "Audio Files|*.mp3;*.wav;*.ogg;*.flac;*.wma",
			InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)
		};
		if (openFileDialog.ShowDialog() != true)
		{
			return;
		}
		string fileName = openFileDialog.FileName;
		if (!File.Exists(fileName))
		{
			return;
		}
		try
		{
			Directory.CreateDirectory(Paths.Base);
			string[] files = Directory.GetFiles(Paths.Base, "startup_audio.*");
			foreach (string path in files)
			{
				try
				{
					File.Delete(path);
				}
				catch
				{
				}
			}
			string path2 = "startup_audio" + Path.GetExtension(fileName);
			string text = Path.Combine(Paths.Base, path2);
			File.Copy(fileName, text, overwrite: true);
			AudioEvents.RaiseStartupAudioChanged(text);
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("AppearanceViewModel::ImportStartupAudio", ex);
		}
	}

	private void RemoveStartupAudio()
	{
		try
		{
			string[] files = Directory.GetFiles(Paths.Base, "startup_audio.*");
			foreach (string path in files)
			{
				try
				{
					File.Delete(path);
				}
				catch
				{
				}
			}
			AudioEvents.RaiseStartupAudioChanged(null);
			_audioPlayer.Stop();
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("AppearanceViewModel::RemoveStartupAudio", ex);
		}
	}

	private void DeleteCustomTheme()
	{
		if (SelectedCustomTheme != null)
		{
			try
			{
				DeleteCustomThemeStructure(SelectedCustomTheme);
			}
			catch (Exception ex)
			{
				App.Logger.WriteException("AppearanceViewModel::DeleteCustomTheme", ex);
				Frontend.ShowMessageBox(string.Format(Strings.Menu_Appearance_CustomThemes_DeleteFailed, SelectedCustomTheme, ex.Message), MessageBoxImage.Hand);
				return;
			}
			CustomThemes.Remove(SelectedCustomTheme);
			if (CustomThemes.Any())
			{
				SelectedCustomThemeIndex = CustomThemes.Count - 1;
				OnPropertyChanged("SelectedCustomThemeIndex");
			}
			SelectedCustomTheme = null;
		}
	}

	private void RenameCustomTheme()
	{
		if (SelectedCustomTheme != null && !(SelectedCustomTheme == SelectedCustomThemeName))
		{
			try
			{
				RenameCustomThemeStructure(SelectedCustomTheme, SelectedCustomThemeName);
			}
			catch (Exception ex)
			{
				App.Logger.WriteException("AppearanceViewModel::RenameCustomTheme", ex);
				Frontend.ShowMessageBox(string.Format(Strings.Menu_Appearance_CustomThemes_RenameFailed, SelectedCustomTheme, ex.Message), MessageBoxImage.Hand);
				return;
			}
			int num = CustomThemes.IndexOf(SelectedCustomTheme);
			CustomThemes[num] = SelectedCustomThemeName;
			SelectedCustomThemeIndex = num;
			OnPropertyChanged("SelectedCustomThemeIndex");
		}
	}

	private void EditCustomTheme()
	{
		if (SelectedCustomTheme != null)
		{
			new BootstrapperEditorWindow(SelectedCustomTheme).ShowDialog();
		}
	}

	private void ExportCustomTheme()
	{
		if (SelectedCustomTheme == null)
		{
			return;
		}
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			FileName = SelectedCustomTheme + ".zip",
			Filter = Strings.FileTypes_ZipArchive + "|*.zip"
		};
		if (saveFileDialog.ShowDialog() != true)
		{
			return;
		}
		string text = Path.Combine(Paths.CustomThemes, SelectedCustomTheme);
		using MemoryStream memoryStream = new MemoryStream();
		using ZipOutputStream zipOutputStream = new ZipOutputStream(memoryStream)
		{
			IsStreamOwner = false
		};
		foreach (string item in Directory.EnumerateFiles(text, "*.*", SearchOption.AllDirectories))
		{
			ZipEntry entry = new ZipEntry(Path.GetRelativePath(text, item))
			{
				DateTime = DateTime.Now
			};
			zipOutputStream.PutNextEntry(entry);
			using FileStream fileStream = File.OpenRead(item);
			fileStream.CopyTo(zipOutputStream);
		}
		zipOutputStream.Finish();
		memoryStream.Position = 0L;
		using FileStream destination = File.OpenWrite(saveFileDialog.FileName);
		memoryStream.CopyTo(destination);
		Process.Start(new ProcessStartInfo
		{
			FileName = "explorer.exe",
			Arguments = "/select,\"" + saveFileDialog.FileName + "\"",
			UseShellExecute = true
		});
	}

	private void ImportBackground()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "Select a Background Image",
			Filter = "Image Files|*.png;*.jpg;*.jpeg;*.bmp;*.gif",
			InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
		};
		if (openFileDialog.ShowDialog() != true)
		{
			return;
		}
		string fileName = openFileDialog.FileName;
		if (!File.Exists(fileName))
		{
			return;
		}
		try
		{
			Directory.CreateDirectory(Paths.Base);
			string[] files = Directory.GetFiles(Paths.Base, "bootstrapper_bg.*");
			foreach (string path in files)
			{
				try
				{
					File.Delete(path);
				}
				catch
				{
				}
			}
			string path2 = "bootstrapper_bg" + Path.GetExtension(fileName);
			string text = Path.Combine(Paths.Base, path2);
			File.Copy(fileName, text, overwrite: true);
			BackgroundEvents.RaiseBackgroundChanged(text);
		}
		catch (Exception)
		{
		}
	}

	private void DeleteCustomThemeStructure(string name)
	{
		Directory.Delete(Path.Combine(Paths.CustomThemes, name), recursive: true);
	}

	private void RemoveBackground()
	{
		try
		{
			string[] files = Directory.GetFiles(Paths.Base, "bootstrapper_bg.*");
			foreach (string path in files)
			{
				try
				{
					File.Delete(path);
				}
				catch
				{
				}
			}
			BackgroundEvents.RaiseBackgroundChanged(null);
		}
		catch (Exception)
		{
		}
	}

	private void RenameCustomThemeStructure(string oldName, string newName)
	{
		string sourceDirName = Path.Combine(Paths.CustomThemes, oldName);
		string destDirName = Path.Combine(Paths.CustomThemes, newName);
		Directory.Move(sourceDirName, destDirName);
	}

	private void PopulateCustomThemes()
	{
		string selectedCustomTheme = App.Settings.Prop.SelectedCustomTheme;
		Directory.CreateDirectory(Paths.CustomThemes);
		string[] directories = Directory.GetDirectories(Paths.CustomThemes);
		foreach (string text in directories)
		{
			if (File.Exists(Path.Combine(text, "Theme.xml")))
			{
				string fileName = Path.GetFileName(text);
				CustomThemes.Add(fileName);
			}
		}
		if (selectedCustomTheme != null)
		{
			int num = CustomThemes.IndexOf(selectedCustomTheme);
			if (num != -1)
			{
				SelectedCustomThemeIndex = num;
				OnPropertyChanged("SelectedCustomThemeIndex");
			}
			else
			{
				SelectedCustomTheme = null;
			}
		}
	}
}
