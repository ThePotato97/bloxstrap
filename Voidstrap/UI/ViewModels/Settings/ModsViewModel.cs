using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Input;
using ICSharpCode.SharpZipLib.Zip;
using Microsoft.Win32;
using Voidstrap.AppData;
using Voidstrap.Enums;
using Voidstrap.Models;
using Voidstrap.Models.SettingTasks;
using Voidstrap.Resources;
using Voidstrap.UI.Elements.Settings.Pages;
using Voidstrap.Utility;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace Voidstrap.UI.ViewModels.Settings;

public class ModsViewModel : NotifyPropertyChangedViewModel
{
	private static readonly Dictionary<string, byte[]> FontHeaders = new Dictionary<string, byte[]>
	{
		{
			"ttf",
			new byte[4] { 0, 1, 0, 0 }
		},
		{
			"otf",
			new byte[4] { 79, 84, 84, 79 }
		},
		{
			"ttc",
			new byte[4] { 116, 116, 99, 102 }
		}
	};

	private int _selectedCustomCursorSetIndex;

	private string _selectedCustomCursorSetName = string.Empty;

	private string _shiftlockCursorSelectedPath = "";

	private string _arrowCursorSelectedPath = "";

	private string _arrowFarCursorSelectedPath = "";

	private string _iBeamCursorSelectedPath = "";

	private ImageSource? _shiftlockCursorPreview;

	private ImageSource? _arrowCursorPreview;

	private ImageSource? _arrowFarCursorPreview;

	private ImageSource? _iBeamCursorPreview;

	public ICommand OpenModsFolderCommand => new RelayCommand(OpenModsFolder);

	public ICommand AddCustomCursorModCommand => new RelayCommand(AddCustomCursorMod);

	public ICommand RemoveCustomCursorModCommand => new RelayCommand(RemoveCustomCursorMod);

	public ICommand AddCustomShiftlockModCommand => new RelayCommand(AddCustomShiftlockMod);

	public ICommand RemoveCustomShiftlockModCommand => new RelayCommand(RemoveCustomShiftlockMod);

	public ICommand AddCustomDeathSoundCommand => new RelayCommand(AddCustomDeathSound);

	public ICommand RemoveCustomDeathSoundCommand => new RelayCommand(RemoveCustomDeathSound);

	public ICommand ClearTexturesCommand => new RelayCommand(delegate
	{
		ApplyDarkTextures(enableDarkTextures: true);
	});

	public ICommand RestoreTexturesCommand => new RelayCommand(delegate
	{
		ApplyDarkTextures(enableDarkTextures: false);
	});

	public Visibility ChooseCustomFontVisibility
	{
		get
		{
			if (string.IsNullOrEmpty(TextFontTask.NewState))
			{
				return Visibility.Visible;
			}
			return Visibility.Collapsed;
		}
	}

	public Visibility DeleteCustomFontVisibility
	{
		get
		{
			if (string.IsNullOrEmpty(TextFontTask.NewState))
			{
				return Visibility.Collapsed;
			}
			return Visibility.Visible;
		}
	}

	public ICommand ManageCustomFontCommand => new RelayCommand(ManageCustomFont);

	public ICommand OpenCompatSettingsCommand => new RelayCommand(OpenCompatSettings);

	public ModPresetTask OldDeathSoundTask { get; } = new ModPresetTask("OldDeathSound", "content\\sounds\\oof.ogg", "Sounds.OldDeath.ogg");

	public ModPresetTask OldAvatarBackgroundTask { get; } = new ModPresetTask("OldAvatarBackground", "ExtraContent\\places\\Mobile.rbxl", "OldAvatarBackground.rbxl");

	public ModPresetTask OldCharacterSoundsTask { get; } = new ModPresetTask("OldCharacterSounds", new Dictionary<string, string>
	{
		{ "content\\sounds\\action_footsteps_plastic.mp3", "Sounds.OldWalk.mp3" },
		{ "content\\sounds\\action_jump.mp3", "Sounds.OldJump.mp3" },
		{ "content\\sounds\\action_get_up.mp3", "Sounds.OldGetUp.mp3" },
		{ "content\\sounds\\action_falling.mp3", "Sounds.Empty.mp3" },
		{ "content\\sounds\\action_jump_land.mp3", "Sounds.Empty.mp3" },
		{ "content\\sounds\\action_swim.mp3", "Sounds.Empty.mp3" },
		{ "content\\sounds\\impact_water.mp3", "Sounds.Empty.mp3" }
	});

	public EmojiModPresetTask EmojiFontTask { get; } = new EmojiModPresetTask();

	public EnumModPresetTask<Voidstrap.Enums.CursorType> CursorTypeTask { get; } = new EnumModPresetTask<Voidstrap.Enums.CursorType>("CursorType", new Dictionary<Voidstrap.Enums.CursorType, Dictionary<string, string>>
	{
		{
			Voidstrap.Enums.CursorType.DotCursor,
			new Dictionary<string, string>
			{
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursor.png", "Cursor.DotCursor.ArrowCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowFarCursor.png", "Cursor.DotCursor.ArrowFarCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursorDecalDrag.png", "Cursor.DotCursor.ArrowCursorDecalDrag.png" }
			}
		},
		{
			Voidstrap.Enums.CursorType.WhiteDotCursor,
			new Dictionary<string, string>
			{
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursor.png", "Cursor.WhiteDotCursor.ArrowCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowFarCursor.png", "Cursor.WhiteDotCursor.ArrowFarCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursorDecalDrag.png", "Cursor.WhiteDotCursor.ArrowCursorDecalDrag.png" }
			}
		},
		{
			Voidstrap.Enums.CursorType.VerySmallWhiteDot,
			new Dictionary<string, string>
			{
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursor.png", "Cursor.VerySmallWhiteDot.ArrowCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowFarCursor.png", "Cursor.VerySmallWhiteDot.ArrowFarCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursorDecalDrag.png", "Cursor.VerySmallWhiteDot.ArrowCursorDecalDrag.png" }
			}
		},
		{
			Voidstrap.Enums.CursorType.StoofsCursor,
			new Dictionary<string, string>
			{
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursor.png", "Cursor.StoofsCursor.ArrowCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowFarCursor.png", "Cursor.StoofsCursor.ArrowFarCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursorDecalDrag.png", "Cursor.StoofsCursor.ArrowCursorDecalDrag.png" }
			}
		},
		{
			Voidstrap.Enums.CursorType.CleanCursor,
			new Dictionary<string, string>
			{
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursor.png", "Cursor.CleanCursor.ArrowCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowFarCursor.png", "Cursor.CleanCursor.ArrowFarCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursorDecalDrag.png", "Cursor.CleanCursor.ArrowCursorDecalDrag.png" }
			}
		},
		{
			Voidstrap.Enums.CursorType.FPSCursor,
			new Dictionary<string, string>
			{
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursor.png", "Cursor.FPSCursor.ArrowCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowFarCursor.png", "Cursor.FPSCursor.ArrowFarCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursorDecalDrag.png", "Cursor.FPSCursor.ArrowCursorDecalDrag.png" }
			}
		},
		{
			Voidstrap.Enums.CursorType.From2006,
			new Dictionary<string, string>
			{
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursor.png", "Cursor.From2006.ArrowCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowFarCursor.png", "Cursor.From2006.ArrowFarCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursorDecalDrag.png", "Cursor.From2006.ArrowCursorDecalDrag.png" }
			}
		},
		{
			Voidstrap.Enums.CursorType.From2013,
			new Dictionary<string, string>
			{
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursor.png", "Cursor.From2013.ArrowCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowFarCursor.png", "Cursor.From2013.ArrowFarCursor.png" },
				{ "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursorDecalDrag.png", "Cursor.From2013.ArrowCursorDecalDrag.png" }
			}
		}
	});

	public FontModPresetTask TextFontTask { get; } = new FontModPresetTask();

	public Visibility ChooseCustomCursorVisibility => GetVisibility(Path.Combine(Paths.Mods, "Content", "textures", "Cursors", "KeyboardMouse"), new string[3] { "ArrowCursor.png", "ArrowFarCursor.png", "MouseLockedCursor.png" }, checkExist: false);

	public Visibility DeleteCustomCursorVisibility => GetVisibility(Path.Combine(Paths.Mods, "Content", "textures", "Cursors", "KeyboardMouse"), new string[3] { "ArrowCursor.png", "ArrowFarCursor.png", "MouseLockedCursor.png" }, checkExist: true);

	public Visibility ChooseCustomShiftlockVisibility => GetVisibility(Path.Combine(Paths.Mods, "Content", "textures"), new string[1] { "MouseLockedCursor.png" }, checkExist: false);

	public Visibility DeleteCustomShiftlockVisibility => GetVisibility(Path.Combine(Paths.Mods, "Content", "textures"), new string[1] { "MouseLockedCursor.png" }, checkExist: true);

	public Visibility ChooseCustomDeathSoundVisibility => GetVisibility(Path.Combine(Paths.Mods, "Content", "sounds"), new string[1] { "oof.ogg" }, checkExist: false);

	public Visibility DeleteCustomDeathSoundVisibility => GetVisibility(Path.Combine(Paths.Mods, "Content", "sounds"), new string[1] { "oof.ogg" }, checkExist: true);

	public ObservableCollection<ModsPage.GradientStopViewModel> GradientStops { get; set; } = new ObservableCollection<ModsPage.GradientStopViewModel>();

	public ObservableCollection<CustomCursorSet> CustomCursorSets { get; } = new ObservableCollection<CustomCursorSet>();

	public int SelectedCustomCursorSetIndex
	{
		get
		{
			return _selectedCustomCursorSetIndex;
		}
		set
		{
			if (_selectedCustomCursorSetIndex != value)
			{
				_selectedCustomCursorSetIndex = value;
				OnPropertyChanged("SelectedCustomCursorSetIndex");
				OnPropertyChanged("SelectedCustomCursorSet");
				OnPropertyChanged("IsCustomCursorSetSelected");
				SelectedCustomCursorSetName = SelectedCustomCursorSet?.Name ?? "";
				SelectedCustomCursorSetIndex = value;
				NotifyCursorVisibilities();
				LoadCursorPathsForSelectedSet();
			}
		}
	}

	public CustomCursorSet? SelectedCustomCursorSet
	{
		get
		{
			if (SelectedCustomCursorSetIndex < 0 || SelectedCustomCursorSetIndex >= CustomCursorSets.Count)
			{
				return null;
			}
			return CustomCursorSets[SelectedCustomCursorSetIndex];
		}
	}

	public bool IsCustomCursorSetSelected => SelectedCustomCursorSet != null;

	public string SelectedCustomCursorSetName
	{
		get
		{
			return _selectedCustomCursorSetName;
		}
		set
		{
			if (_selectedCustomCursorSetName != value)
			{
				_selectedCustomCursorSetName = value;
				OnPropertyChanged("SelectedCustomCursorSetName");
			}
		}
	}

	public ICommand AddCustomCursorSetCommand => new RelayCommand(AddCustomCursorSet);

	public ICommand DeleteCustomCursorSetCommand => new RelayCommand(DeleteCustomCursorSet);

	public ICommand RenameCustomCursorSetCommand => new RelayCommand(RenameCustomCursorSet);

	public ICommand ApplyCursorSetCommand => new RelayCommand(ApplyCursorSet);

	public ICommand GetCurrentCursorSetCommand => new RelayCommand(GetCurrentCursorSet);

	public ICommand ExportCursorSetCommand => new RelayCommand(ExportCursorSet);

	public ICommand ImportCursorSetCommand => new RelayCommand(ImportCursorSet);

	public ICommand AddArrowCursorCommand => new RelayCommand(delegate
	{
		AddCursorImage("ArrowCursor.png", "Select Arrow Cursor PNG");
	});

	public ICommand AddArrowFarCursorCommand => new RelayCommand(delegate
	{
		AddCursorImage("ArrowFarCursor.png", "Select Arrow Far Cursor PNG");
	});

	public ICommand AddIBeamCursorCommand => new RelayCommand(delegate
	{
		AddCursorImage("IBeamCursor.png", "Select IBeam Cursor PNG");
	});

	public ICommand AddShiftlockCursorCommand => new RelayCommand(AddShiftlockCursor);

	public ICommand DeleteArrowCursorCommand => new RelayCommand(delegate
	{
		DeleteCursorImage("ArrowCursor.png");
	});

	public ICommand DeleteArrowFarCursorCommand => new RelayCommand(delegate
	{
		DeleteCursorImage("ArrowFarCursor.png");
	});

	public ICommand DeleteIBeamCursorCommand => new RelayCommand(delegate
	{
		DeleteCursorImage("IBeamCursor.png");
	});

	public ICommand DeleteShiftlockCursorCommand => new RelayCommand(delegate
	{
		DeleteCursorImage("MouseLockedCursor.png");
	});

	public string ShiftlockCursorSelectedPath
	{
		get
		{
			return _shiftlockCursorSelectedPath;
		}
		set
		{
			if (_shiftlockCursorSelectedPath != value)
			{
				_shiftlockCursorSelectedPath = value;
				OnPropertyChanged("ShiftlockCursorSelectedPath");
			}
		}
	}

	public string ArrowCursorSelectedPath
	{
		get
		{
			return _arrowCursorSelectedPath;
		}
		set
		{
			if (_arrowCursorSelectedPath != value)
			{
				_arrowCursorSelectedPath = value;
				OnPropertyChanged("ArrowCursorSelectedPath");
			}
		}
	}

	public string ArrowFarCursorSelectedPath
	{
		get
		{
			return _arrowFarCursorSelectedPath;
		}
		set
		{
			if (_arrowFarCursorSelectedPath != value)
			{
				_arrowFarCursorSelectedPath = value;
				OnPropertyChanged("ArrowFarCursorSelectedPath");
			}
		}
	}

	public string IBeamCursorSelectedPath
	{
		get
		{
			return _iBeamCursorSelectedPath;
		}
		set
		{
			if (_iBeamCursorSelectedPath != value)
			{
				_iBeamCursorSelectedPath = value;
				OnPropertyChanged("IBeamCursorSelectedPath");
			}
		}
	}

	public ImageSource? ShiftlockCursorPreview
	{
		get
		{
			return _shiftlockCursorPreview;
		}
		set
		{
			_shiftlockCursorPreview = value;
			OnPropertyChanged("ShiftlockCursorPreview");
		}
	}

	public ImageSource? ArrowCursorPreview
	{
		get
		{
			return _arrowCursorPreview;
		}
		set
		{
			_arrowCursorPreview = value;
			OnPropertyChanged("ArrowCursorPreview");
		}
	}

	public ImageSource? ArrowFarCursorPreview
	{
		get
		{
			return _arrowFarCursorPreview;
		}
		set
		{
			_arrowFarCursorPreview = value;
			OnPropertyChanged("ArrowFarCursorPreview");
		}
	}

	public ImageSource? IBeamCursorPreview
	{
		get
		{
			return _iBeamCursorPreview;
		}
		set
		{
			_iBeamCursorPreview = value;
			OnPropertyChanged("IBeamCursorPreview");
		}
	}

	public Visibility AddShiftlockCursorVisibility => GetCursorAddVisibility("MouseLockedCursor.png");

	public Visibility DeleteShiftlockCursorVisibility => GetCursorDeleteVisibility("MouseLockedCursor.png");

	public Visibility AddArrowCursorVisibility => GetCursorAddVisibility("ArrowCursor.png");

	public Visibility DeleteArrowCursorVisibility => GetCursorDeleteVisibility("ArrowCursor.png");

	public Visibility AddArrowFarCursorVisibility => GetCursorAddVisibility("ArrowFarCursor.png");

	public Visibility DeleteArrowFarCursorVisibility => GetCursorDeleteVisibility("ArrowFarCursor.png");

	public Visibility AddIBeamCursorVisibility => GetCursorAddVisibility("IBeamCursor.png");

	public Visibility DeleteIBeamCursorVisibility => GetCursorDeleteVisibility("IBeamCursor.png");

	private void OpenModsFolder()
	{
		Process.Start("explorer.exe", Paths.Mods);
	}

	private void ManageCustomFont()
	{
		if (!string.IsNullOrEmpty(TextFontTask.NewState))
		{
			TextFontTask.NewState = string.Empty;
		}
		else
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Filter = Strings.Menu_FontFiles + "|*.ttf;*.otf;*.ttc"
			};
			if (openFileDialog.ShowDialog() != true)
			{
				return;
			}
			string key = Path.GetExtension(openFileDialog.FileName).TrimStart('.').ToLowerInvariant();
			byte[] second = File.ReadAllBytes(openFileDialog.FileName).Take(4).ToArray();
			if (!FontHeaders.TryGetValue(key, out byte[] value) || !value.SequenceEqual(second))
			{
				Frontend.ShowMessageBox("Custom Font Invalid", MessageBoxImage.Hand);
				return;
			}
			TextFontTask.NewState = openFileDialog.FileName;
		}
		OnPropertyChanged("ChooseCustomFontVisibility");
		OnPropertyChanged("DeleteCustomFontVisibility");
	}

	private void OpenCompatSettings()
	{
		string executablePath = new RobloxPlayerData().ExecutablePath;
		if (File.Exists(executablePath))
		{
			Windows.Win32.PInvoke.SHObjectProperties(Windows.Win32.Foundation.HWND.Null, SHOP_TYPE.SHOP_FILEPATH, executablePath, "Compatibility");
		}
		else
		{
			Frontend.ShowMessageBox(Strings.Common_RobloxNotInstalled, MessageBoxImage.Hand);
		}
	}

	public static void ApplyDarkTextures(bool enableDarkTextures)
	{
		try
		{
			string versions = Paths.Versions;
			if (!Directory.Exists(versions))
			{
				return;
			}
			string integrations = Paths.Integrations;
			string path = "OriginalTextures";
			string[] array = (from d in Directory.GetDirectories(versions)
				where Path.GetFileName(d).StartsWith("version-")
				select d).ToArray();
			foreach (string text in array)
			{
				string text2 = Path.Combine(text, "PlatformContent", "pc", "textures");
				string text3 = Path.Combine(integrations, path, Path.GetFileName(text));
				if (!Directory.Exists(text2))
				{
					continue;
				}
				if (enableDarkTextures)
				{
					if (!Directory.Exists(text3))
					{
						Directory.CreateDirectory(text3);
					}
					MoveFiles(text2, text3);
					CleanDirectory(text2);
				}
				else if (Directory.Exists(text3))
				{
					CleanDirectory(text2);
					MoveFiles(text3, text2);
				}
			}
			Console.WriteLine(enableDarkTextures ? "All textures removed and backed up for all version-* folders." : "Original textures restored from backup for all version-* folders.");
		}
		catch (Exception ex)
		{
			Console.WriteLine("Error applying textures: " + ex.Message);
		}
		static void CleanDirectory(string dir)
		{
			if (Directory.Exists(dir))
			{
				string[] directories = Directory.GetDirectories(dir);
				for (int i = 0; i < directories.Length; i++)
				{
					Directory.Delete(directories[i], recursive: true);
				}
				directories = Directory.GetFiles(dir);
				for (int i = 0; i < directories.Length; i++)
				{
					File.Delete(directories[i]);
				}
			}
		}
		static void MoveFiles(string sourceDir, string destDir)
		{
			if (Directory.Exists(sourceDir))
			{
				string[] files = Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories);
				foreach (string text4 in files)
				{
					string relativePath = Path.GetRelativePath(sourceDir, text4);
					string text5 = Path.Combine(destDir, relativePath);
					Directory.CreateDirectory(Path.GetDirectoryName(text5));
					File.Move(text4, text5, overwrite: true);
				}
			}
		}
	}

	private Visibility GetVisibility(string directory, string[] filenames, bool checkExist)
	{
		bool flag = filenames.Any((string name) => File.Exists(Path.Combine(directory, name)));
		if (!(checkExist ? flag : (!flag)))
		{
			return Visibility.Collapsed;
		}
		return Visibility.Visible;
	}

	private void AddCustomFile(string[] targetFiles, string targetDir, string dialogTitle, string filter, string failureText, Action postAction = null)
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Filter = filter,
			Title = dialogTitle
		};
		if (openFileDialog.ShowDialog() != true)
		{
			return;
		}
		string fileName = openFileDialog.FileName;
		Directory.CreateDirectory(targetDir);
		try
		{
			foreach (string path in targetFiles)
			{
				string destFileName = Path.Combine(targetDir, path);
				File.Copy(fileName, destFileName, overwrite: true);
			}
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Failed to add " + failureText + ":\n" + ex.Message, MessageBoxImage.Hand);
			return;
		}
		postAction?.Invoke();
	}

	private void RemoveCustomFile(string[] targetFiles, string targetDir, string notFoundMessage, Action postAction = null)
	{
		bool flag = false;
		foreach (string text in targetFiles)
		{
			string path = Path.Combine(targetDir, text);
			if (File.Exists(path))
			{
				try
				{
					File.Delete(path);
					flag = true;
				}
				catch (Exception ex)
				{
					Frontend.ShowMessageBox("Failed to remove " + text + ":\n" + ex.Message, MessageBoxImage.Hand);
				}
			}
		}
		if (!flag)
		{
			Frontend.ShowMessageBox(notFoundMessage, MessageBoxImage.Asterisk);
		}
		postAction?.Invoke();
	}

	public void AddCustomCursorMod()
	{
		AddCustomFile(new string[3] { "ArrowCursor.png", "ArrowFarCursor.png", "IBeamCursor.png" }, Path.Combine(Paths.Mods, "Content", "textures", "Cursors", "KeyboardMouse"), "Select a PNG Cursor Image", "PNG Images (*.png)|*.png", "cursors", delegate
		{
			OnPropertyChanged("ChooseCustomCursorVisibility");
			OnPropertyChanged("DeleteCustomCursorVisibility");
		});
	}

	public void RemoveCustomCursorMod()
	{
		RemoveCustomFile(new string[3] { "ArrowCursor.png", "ArrowFarCursor.png", "IBeamCursor.png" }, Path.Combine(Paths.Mods, "Content", "textures", "Cursors", "KeyboardMouse"), "No custom cursors found to remove.", delegate
		{
			OnPropertyChanged("ChooseCustomCursorVisibility");
			OnPropertyChanged("DeleteCustomCursorVisibility");
		});
	}

	public void AddCustomShiftlockMod()
	{
		AddCustomFile(new string[1] { "MouseLockedCursor.png" }, Path.Combine(Paths.Mods, "Content", "textures"), "Select a PNG Shiftlock Image", "PNG Images (*.png)|*.png", "Shiftlock", delegate
		{
			OnPropertyChanged("ChooseCustomShiftlockVisibility");
			OnPropertyChanged("DeleteCustomShiftlockVisibility");
		});
	}

	public void RemoveCustomShiftlockMod()
	{
		RemoveCustomFile(new string[1] { "MouseLockedCursor.png" }, Path.Combine(Paths.Mods, "Content", "textures"), "No custom Shiftlock found to remove.", delegate
		{
			OnPropertyChanged("ChooseCustomShiftlockVisibility");
			OnPropertyChanged("DeleteCustomShiftlockVisibility");
		});
	}

	public void AddCustomDeathSound()
	{
		AddCustomFile(new string[1] { "oof.ogg" }, Path.Combine(Paths.Mods, "Content", "sounds"), "Select a Custom Death Sound", "OGG Audio (*.ogg)|*.ogg", "death sound", delegate
		{
			OnPropertyChanged("ChooseCustomDeathSoundVisibility");
			OnPropertyChanged("DeleteCustomDeathSoundVisibility");
		});
	}

	public void RemoveCustomDeathSound()
	{
		RemoveCustomFile(new string[1] { "oof.ogg" }, Path.Combine(Paths.Mods, "Content", "sounds"), "No custom death sound found to remove.", delegate
		{
			OnPropertyChanged("ChooseCustomDeathSoundVisibility");
			OnPropertyChanged("DeleteCustomDeathSoundVisibility");
		});
	}

	public ModsViewModel()
	{
		LoadCustomCursorSets();
		LoadCursorPathsForSelectedSet();
		NotifyCursorVisibilities();
	}

	private void LoadCustomCursorSets()
	{
		CustomCursorSets.Clear();
		if (!Directory.Exists(Paths.CustomCursors))
		{
			Directory.CreateDirectory(Paths.CustomCursors);
		}
		string[] directories = Directory.GetDirectories(Paths.CustomCursors);
		foreach (string text in directories)
		{
			string fileName = Path.GetFileName(text);
			CustomCursorSets.Add(new CustomCursorSet
			{
				Name = fileName,
				FolderPath = text
			});
		}
		if (CustomCursorSets.Any())
		{
			SelectedCustomCursorSetIndex = 0;
		}
		OnPropertyChanged("IsCustomCursorSetSelected");
	}

	private void AddCustomCursorSet()
	{
		string customCursors = Paths.CustomCursors;
		int num = 1;
		string text;
		do
		{
			string path = $"Custom Cursor Set {num}";
			text = Path.Combine(customCursors, path);
			num++;
		}
		while (Directory.Exists(text));
		try
		{
			Directory.CreateDirectory(text);
			CustomCursorSet item = new CustomCursorSet
			{
				Name = Path.GetFileName(text),
				FolderPath = text
			};
			CustomCursorSets.Add(item);
			SelectedCustomCursorSetIndex = CustomCursorSets.Count - 1;
			OnPropertyChanged("IsCustomCursorSetSelected");
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ModsViewModel::AddCustomCursorSet", ex);
			Frontend.ShowMessageBox("Failed to create cursor set:\n" + ex.Message, MessageBoxImage.Hand);
		}
	}

	private void DeleteCustomCursorSet()
	{
		if (SelectedCustomCursorSet == null)
		{
			return;
		}
		try
		{
			if (Directory.Exists(SelectedCustomCursorSet.FolderPath))
			{
				Directory.Delete(SelectedCustomCursorSet.FolderPath, recursive: true);
			}
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ModsViewModel::DeleteCustomCursorSet", ex);
			Frontend.ShowMessageBox("Failed to delete cursor set:\n" + ex.Message, MessageBoxImage.Hand);
			return;
		}
		CustomCursorSets.Remove(SelectedCustomCursorSet);
		if (CustomCursorSets.Any())
		{
			SelectedCustomCursorSetIndex = CustomCursorSets.Count - 1;
			OnPropertyChanged("SelectedCustomCursorSet");
		}
		OnPropertyChanged("IsCustomCursorSetSelected");
	}

	private void RenameCustomCursorSetStructure(string oldName, string newName)
	{
		string sourceDirName = Path.Combine(Paths.CustomCursors, oldName);
		string text = Path.Combine(Paths.CustomCursors, newName);
		if (Directory.Exists(text))
		{
			throw new IOException("A folder with the new name already exists.");
		}
		Directory.Move(sourceDirName, text);
	}

	private void RenameCustomCursorSet()
	{
		if (SelectedCustomCursorSet == null || SelectedCustomCursorSet.Name == SelectedCustomCursorSetName)
		{
			return;
		}
		if (string.IsNullOrWhiteSpace(SelectedCustomCursorSetName))
		{
			Frontend.ShowMessageBox("Name cannot be empty.", MessageBoxImage.Hand);
			return;
		}
		PathValidator.ValidationResult validationResult = PathValidator.IsFileNameValid(SelectedCustomCursorSetName);
		if (validationResult != PathValidator.ValidationResult.Ok)
		{
			object message = validationResult switch
			{
				PathValidator.ValidationResult.IllegalCharacter => "Name contains illegal characters.", 
				PathValidator.ValidationResult.ReservedFileName => "Name is reserved.", 
				_ => "Unknown validation error.", 
			};
			App.Logger.WriteLine("ModsViewModel::RenameCustomCursorSet", $"Validation result: {validationResult}");
			Frontend.ShowMessageBox((string)message, MessageBoxImage.Hand);
			return;
		}
		try
		{
			RenameCustomCursorSetStructure(SelectedCustomCursorSet.Name, SelectedCustomCursorSetName);
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ModsViewModel::RenameCustomCursorSet", ex);
			Frontend.ShowMessageBox("Failed to rename:\n" + ex.Message, MessageBoxImage.Hand);
			return;
		}
		int num = CustomCursorSets.IndexOf(SelectedCustomCursorSet);
		CustomCursorSets[num] = new CustomCursorSet
		{
			Name = SelectedCustomCursorSetName,
			FolderPath = Path.Combine(Paths.CustomCursors, SelectedCustomCursorSetName)
		};
		SelectedCustomCursorSetIndex = num;
		OnPropertyChanged("SelectedCustomCursorSetIndex");
	}

	private void ApplyCursorSet()
	{
		if (SelectedCustomCursorSet == null)
		{
			Frontend.ShowMessageBox("Please select a cursor set first.", MessageBoxImage.Exclamation);
			return;
		}
		string folderPath = SelectedCustomCursorSet.FolderPath;
		string text = Path.Combine(Paths.Mods, "content", "textures");
		string text2 = Path.Combine(text, "Cursors", "KeyboardMouse");
		try
		{
			if (!Directory.Exists(folderPath))
			{
				Frontend.ShowMessageBox("Selected cursor set folder does not exist.", MessageBoxImage.Hand);
				return;
			}
			Directory.CreateDirectory(text);
			Directory.CreateDirectory(text2);
			string[] array = new string[4]
			{
				Path.Combine(text, "MouseLockedCursor.png"),
				Path.Combine(text2, "ArrowCursor.png"),
				Path.Combine(text2, "ArrowFarCursor.png"),
				Path.Combine(text2, "IBeamCursor.png")
			};
			foreach (string path in array)
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}
			}
			array = Directory.GetFiles(folderPath, "*", SearchOption.AllDirectories);
			foreach (string text3 in array)
			{
				string relativePath = Path.GetRelativePath(folderPath, text3);
				string text4 = Path.Combine(text, relativePath);
				Directory.CreateDirectory(Path.GetDirectoryName(text4));
				File.Copy(text3, text4, overwrite: true);
			}
			Frontend.ShowMessageBox("Cursor set '" + SelectedCustomCursorSet.Name + "' applied successfully!", MessageBoxImage.Asterisk);
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ModsViewModel::ApplyCursorSet", ex);
			Frontend.ShowMessageBox("Failed to apply cursor set:\n" + ex.Message, MessageBoxImage.Hand);
		}
		LoadCursorPathsForSelectedSet();
		OnPropertyChanged("ChooseCustomShiftlockVisibility");
		OnPropertyChanged("DeleteCustomShiftlockVisibility");
		OnPropertyChanged("ChooseCustomCursorVisibility");
		OnPropertyChanged("DeleteCustomCursorVisibility");
	}

	private void GetCurrentCursorSet()
	{
		if (SelectedCustomCursorSet == null)
		{
			Frontend.ShowMessageBox("Please select a cursor set first.", MessageBoxImage.Exclamation);
			return;
		}
		string text = Path.Combine(Paths.Mods, "content", "textures", "MouseLockedCursor.png");
		string text2 = Path.Combine(Paths.Mods, "content", "textures", "Cursors", "KeyboardMouse");
		string folderPath = SelectedCustomCursorSet.FolderPath;
		string text3 = Path.Combine(folderPath, "MouseLockedCursor.png");
		string text4 = Path.Combine(folderPath, "Cursors", "KeyboardMouse");
		try
		{
			Directory.CreateDirectory(folderPath);
			Directory.CreateDirectory(text4);
			string[] array = new string[4]
			{
				text3,
				Path.Combine(text4, "ArrowCursor.png"),
				Path.Combine(text4, "ArrowFarCursor.png"),
				Path.Combine(text4, "IBeamCursor.png")
			};
			foreach (string path in array)
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}
			}
			if (File.Exists(text))
			{
				File.Copy(text, text3, overwrite: true);
			}
			if (Directory.Exists(text2))
			{
				array = new string[3] { "ArrowCursor.png", "ArrowFarCursor.png", "IBeamCursor.png" };
				foreach (string path2 in array)
				{
					string text5 = Path.Combine(text2, path2);
					string destFileName = Path.Combine(text4, path2);
					if (File.Exists(text5))
					{
						File.Copy(text5, destFileName, overwrite: true);
					}
				}
			}
			Frontend.ShowMessageBox("Current cursor set copied into selected folder.", MessageBoxImage.Asterisk);
			NotifyCursorVisibilities();
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ModsViewModel::GetCurrentCursorSet", ex);
			Frontend.ShowMessageBox("Failed to get current cursor set:\n" + ex.Message, MessageBoxImage.Hand);
		}
		LoadCursorPathsForSelectedSet();
		NotifyCursorVisibilities();
	}

	private void ExportCursorSet()
	{
		if (SelectedCustomCursorSet == null)
		{
			return;
		}
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			FileName = SelectedCustomCursorSet.Name + ".zip",
			Filter = Strings.FileTypes_ZipArchive + "|*.zip"
		};
		if (saveFileDialog.ShowDialog() != true)
		{
			return;
		}
		string folderPath = SelectedCustomCursorSet.FolderPath;
		try
		{
			using MemoryStream memoryStream = new MemoryStream();
			using ZipOutputStream zipOutputStream = new ZipOutputStream(memoryStream);
			foreach (string item in Directory.EnumerateFiles(folderPath, "*.*", SearchOption.AllDirectories))
			{
				string text = item;
				int num = folderPath.Length + 1;
				ZipEntry entry = new ZipEntry(text.Substring(num, text.Length - num).Replace('\\', '/'))
				{
					DateTime = DateTime.Now,
					Size = new FileInfo(item).Length
				};
				zipOutputStream.PutNextEntry(entry);
				using FileStream fileStream = File.OpenRead(item);
				fileStream.CopyTo(zipOutputStream);
				zipOutputStream.CloseEntry();
			}
			zipOutputStream.Finish();
			memoryStream.Position = 0L;
			using FileStream destination = File.OpenWrite(saveFileDialog.FileName);
			memoryStream.CopyTo(destination);
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ModsViewModel::ExportCursorSet", ex);
			Frontend.ShowMessageBox("Failed to export cursor set:\n" + ex.Message, MessageBoxImage.Hand);
			return;
		}
		Process.Start("explorer.exe", "/select,\"" + saveFileDialog.FileName + "\"");
	}

	private void ImportCursorSet()
	{
		if (SelectedCustomCursorSet == null)
		{
			Frontend.ShowMessageBox("Please select a cursor set first.", MessageBoxImage.Exclamation);
			return;
		}
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "Import Cursor Set",
			Filter = Strings.FileTypes_ZipArchive + "|*.zip",
			Multiselect = false
		};
		if (openFileDialog.ShowDialog() != true)
		{
			return;
		}
		try
		{
			string text = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
			Directory.CreateDirectory(text);
			ExtractZipToDirectory(openFileDialog.FileName, text);
			string text2 = Path.Combine(SelectedCustomCursorSet.FolderPath, "MouseLockedCursor.png");
			string text3 = Path.Combine(SelectedCustomCursorSet.FolderPath, "Cursors", "KeyboardMouse");
			if (File.Exists(text2))
			{
				File.Delete(text2);
			}
			string[] array = new string[3] { "ArrowCursor.png", "ArrowFarCursor.png", "IBeamCursor.png" };
			foreach (string path in array)
			{
				string path2 = Path.Combine(text3, path);
				if (File.Exists(path2))
				{
					File.Delete(path2);
				}
			}
			string text4 = Directory.GetFiles(text, "MouseLockedCursor.png", SearchOption.AllDirectories).FirstOrDefault();
			if (text4 != null)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(text2));
				File.Copy(text4, text2, overwrite: true);
			}
			Directory.CreateDirectory(text3);
			array = new string[3] { "ArrowCursor.png", "ArrowFarCursor.png", "IBeamCursor.png" };
			foreach (string text5 in array)
			{
				string text6 = Directory.GetFiles(text, text5, SearchOption.AllDirectories).FirstOrDefault();
				if (text6 != null)
				{
					string destFileName = Path.Combine(text3, text5);
					File.Copy(text6, destFileName, overwrite: true);
				}
			}
			Directory.Delete(text, recursive: true);
			Frontend.ShowMessageBox("Cursor set imported successfully.", MessageBoxImage.Asterisk);
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ModsViewModel::ImportCursorSet", ex);
			Frontend.ShowMessageBox("Failed to import cursor set:\n" + ex.Message, MessageBoxImage.Hand);
		}
		LoadCursorPathsForSelectedSet();
	}

	private void ExtractZipToDirectory(string zipFilePath, string extractPath)
	{
		using ZipInputStream zipInputStream = new ZipInputStream(File.OpenRead(zipFilePath));
		ZipEntry nextEntry;
		while ((nextEntry = zipInputStream.GetNextEntry()) != null)
		{
			if (!nextEntry.IsDirectory)
			{
				string path = Path.Combine(extractPath, nextEntry.Name);
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				using FileStream destination = File.Create(path);
				zipInputStream.CopyTo(destination);
			}
		}
	}

	private string? GetCursorTargetPath(string fileName)
	{
		if (SelectedCustomCursorSet == null)
		{
			return null;
		}
		string obj = ((fileName == "MouseLockedCursor.png") ? SelectedCustomCursorSet.FolderPath : Path.Combine(SelectedCustomCursorSet.FolderPath, "Cursors", "KeyboardMouse"));
		Directory.CreateDirectory(obj);
		return Path.Combine(obj, fileName);
	}

	private void DeleteCursorImage(string fileName)
	{
		string cursorTargetPath = GetCursorTargetPath(fileName);
		if (cursorTargetPath != null && File.Exists(cursorTargetPath))
		{
			try
			{
				File.Delete(cursorTargetPath);
				UpdateCursorPathProperty(fileName, "");
			}
			catch (Exception ex)
			{
				App.Logger.WriteException("ModsViewModel::Delete" + fileName, ex);
				Frontend.ShowMessageBox("Failed to delete " + fileName + ":\n" + ex.Message, MessageBoxImage.Hand);
			}
			LoadCursorPathsForSelectedSet();
			NotifyCursorVisibilities();
			OnPropertyChanged("ChooseCustomShiftlockVisibility");
			OnPropertyChanged("DeleteCustomShiftlockVisibility");
			OnPropertyChanged("ChooseCustomCursorVisibility");
			OnPropertyChanged("DeleteCustomCursorVisibility");
		}
	}

	private void AddShiftlockCursor()
	{
		AddCursorImage("MouseLockedCursor.png", "Select Shiftlock PNG");
		OnPropertyChanged("ChooseCustomShiftlockVisibility");
		OnPropertyChanged("DeleteCustomShiftlockVisibility");
		OnPropertyChanged("ChooseCustomCursorVisibility");
		OnPropertyChanged("DeleteCustomCursorVisibility");
	}

	private void AddCursorImage(string fileName, string dialogTitle)
	{
		if (SelectedCustomCursorSet == null)
		{
			Frontend.ShowMessageBox("Please select a cursor set first.", MessageBoxImage.Exclamation);
			return;
		}
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = dialogTitle,
			Filter = "PNG files (*.png)|*.png",
			Multiselect = false
		};
		if (openFileDialog.ShowDialog() != true)
		{
			return;
		}
		string cursorTargetPath = GetCursorTargetPath(fileName);
		if (cursorTargetPath == null)
		{
			return;
		}
		try
		{
			if (File.Exists(cursorTargetPath))
			{
				File.Delete(cursorTargetPath);
			}
			File.Copy(openFileDialog.FileName, cursorTargetPath);
			UpdateCursorPathAndPreview(fileName, openFileDialog.FileName);
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("ModsViewModel::Add" + fileName, ex);
			Frontend.ShowMessageBox("Failed to add " + fileName + ":\n" + ex.Message, MessageBoxImage.Hand);
		}
		LoadCursorPathsForSelectedSet();
		NotifyCursorVisibilities();
		OnPropertyChanged("ChooseCustomShiftlockVisibility");
		OnPropertyChanged("DeleteCustomShiftlockVisibility");
		OnPropertyChanged("ChooseCustomCursorVisibility");
		OnPropertyChanged("DeleteCustomCursorVisibility");
	}

	private void UpdateCursorPathProperty(string fileName, string path)
	{
		switch (fileName)
		{
		case "MouseLockedCursor.png":
			ShiftlockCursorSelectedPath = path;
			break;
		case "ArrowCursor.png":
			ArrowCursorSelectedPath = path;
			break;
		case "ArrowFarCursor.png":
			ArrowFarCursorSelectedPath = path;
			break;
		case "IBeamCursor.png":
			IBeamCursorSelectedPath = path;
			break;
		}
	}

	private void UpdateCursorPathAndPreview(string fileName, string fullPath)
	{
		if (!File.Exists(fullPath))
		{
			fullPath = "";
		}
		ImageSource imageSource = LoadImageSafely(fullPath);
		switch (fileName)
		{
		case "MouseLockedCursor.png":
			ShiftlockCursorSelectedPath = fullPath;
			ShiftlockCursorPreview = imageSource;
			App.Settings.Prop.ShiftlockCursorSelectedPath = fullPath;
			break;
		case "ArrowCursor.png":
			ArrowCursorSelectedPath = fullPath;
			ArrowCursorPreview = imageSource;
			App.Settings.Prop.ArrowCursorSelectedPath = fullPath;
			break;
		case "ArrowFarCursor.png":
			ArrowFarCursorSelectedPath = fullPath;
			ArrowFarCursorPreview = imageSource;
			App.Settings.Prop.ArrowFarCursorSelectedPath = fullPath;
			break;
		case "IBeamCursor.png":
			IBeamCursorSelectedPath = fullPath;
			IBeamCursorPreview = imageSource;
			App.Settings.Prop.IBeamCursorSelectedPath = fullPath;
			break;
		}
		App.Settings.Save();
	}

	private void LoadCursorPathsForSelectedSet()
	{
		if (SelectedCustomCursorSet == null)
		{
			UpdateCursorPathAndPreview("MouseLockedCursor.png", "");
			UpdateCursorPathAndPreview("ArrowCursor.png", "");
			UpdateCursorPathAndPreview("ArrowFarCursor.png", "");
			UpdateCursorPathAndPreview("IBeamCursor.png", "");
		}
		else
		{
			string folderPath = SelectedCustomCursorSet.FolderPath;
			string path = Path.Combine(folderPath, "Cursors", "KeyboardMouse");
			UpdateCursorPathAndPreview("MouseLockedCursor.png", Path.Combine(folderPath, "MouseLockedCursor.png"));
			UpdateCursorPathAndPreview("ArrowCursor.png", Path.Combine(path, "ArrowCursor.png"));
			UpdateCursorPathAndPreview("ArrowFarCursor.png", Path.Combine(path, "ArrowFarCursor.png"));
			UpdateCursorPathAndPreview("IBeamCursor.png", Path.Combine(path, "IBeamCursor.png"));
		}
	}

	private static BitmapImage LoadImageSafely(string path)
	{
		if (!File.Exists(path))
		{
			return null;
		}
		try
		{
			using FileStream streamSource = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.StreamSource = streamSource;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			return bitmapImage;
		}
		catch
		{
			return null;
		}
	}

	private Visibility GetCursorAddVisibility(string fileName)
	{
		string cursorTargetPath = GetCursorTargetPath(fileName);
		if (cursorTargetPath == null || !File.Exists(cursorTargetPath))
		{
			return Visibility.Visible;
		}
		return Visibility.Collapsed;
	}

	private Visibility GetCursorDeleteVisibility(string fileName)
	{
		string cursorTargetPath = GetCursorTargetPath(fileName);
		if (cursorTargetPath == null || !File.Exists(cursorTargetPath))
		{
			return Visibility.Collapsed;
		}
		return Visibility.Visible;
	}

	private void NotifyCursorVisibilities()
	{
		OnPropertyChanged("AddShiftlockCursorVisibility");
		OnPropertyChanged("DeleteShiftlockCursorVisibility");
		OnPropertyChanged("AddArrowCursorVisibility");
		OnPropertyChanged("DeleteArrowCursorVisibility");
		OnPropertyChanged("AddArrowFarCursorVisibility");
		OnPropertyChanged("DeleteArrowFarCursorVisibility");
		OnPropertyChanged("AddIBeamCursorVisibility");
		OnPropertyChanged("DeleteIBeamCursorVisibility");
	}
}
