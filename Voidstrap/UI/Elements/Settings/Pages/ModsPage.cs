using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Voidstrap.Integrations;
using Voidstrap.RobloxInterfaces;
using Voidstrap.UI.ViewModels.Settings;
using Wpf.Ui.Controls;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class ModsPage : UiPage, IComponentConnector, IStyleConnector
{
	public class GradientStopViewModel : INotifyPropertyChanged
	{
		private float offset;

		private string colorHex = "#FFFFFF";

		public float Offset
		{
			get
			{
				return offset;
			}
			set
			{
				offset = value;
				OnPropertyChanged("Offset");
			}
		}

		public string ColorHex
		{
			get
			{
				return colorHex;
			}
			set
			{
				colorHex = value;
				OnPropertyChanged("ColorHex");
			}
		}

		public Color Color
		{
			get
			{
				try
				{
					return ColorTranslator.FromHtml(colorHex);
				}
				catch
				{
					return Color.White;
				}
			}
			set
			{
				ColorHex = $"#{value.R:X2}{value.G:X2}{value.B:X2}";
			}
		}

		public event PropertyChangedEventHandler? PropertyChanged;

		protected void OnPropertyChanged([CallerMemberName] string? name = null)
		{
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
		}
	}

	private string? CustomLogoPath;

	private string? CustomSpinnerPath;

	private ModsViewModel ViewModel;

	private Bitmap? _sheetOriginalBitmap;

	private CancellationTokenSource? _previewCts;

	private readonly List<ModGenerator.SpriteDef> _previewSprites = ParseHardcodedSpriteList();

	private double _gradientAngle;

	private static readonly Regex _angleInputRegex = new Regex("^[0-9]*\\.?[0-9]*$");

	public ModsPage()
	{
		InitializeComponent();
		InitializePreview();
		ViewModel = new ModsViewModel();
		base.DataContext = ViewModel;
		GradientAngleTextBox.Text = "0.0";
		IncludeModificationsCheckBox.IsChecked = true;
		ViewModel.GradientStops.Add(new GradientStopViewModel
		{
			Offset = 0f,
			ColorHex = "#FFFFFF"
		});
	}

	private async void ModGenerator_Click(object sender, RoutedEventArgs e)
	{
		Stopwatch overallSw = Stopwatch.StartNew();
		GenerateModButton.IsEnabled = false;
		AddStopButton.IsEnabled = false;
		DownloadStatusText.Text = "Starting mod generation...";
		App.Logger?.WriteLine("UI::ModGenerator", "Mod generation started.");
		try
		{
			var (zipPath, zipPath2, zipPath3, versionHash, version) = await Deployment.DownloadForModGenerator();
			App.Logger?.WriteLine("UI::ModGenerator", $"DownloadForModGenerator returned. Version: {version} ({versionHash})");
			string VoidstrapTemp = Path.Combine(Path.GetTempPath(), "Voidstrap");
			string luaPackagesDir = Path.Combine(VoidstrapTemp, "ExtraContent", "LuaPackages");
			string extraTexturesDir = Path.Combine(VoidstrapTemp, "ExtraContent", "textures");
			string contentTexturesDir = Path.Combine(VoidstrapTemp, "content", "textures");
			DownloadStatusText.Text = "Extracting ZIPs...";
			App.Logger?.WriteLine("UI::ModGenerator", "Extracting downloaded ZIPs...");
			SafeExtract(zipPath, luaPackagesDir);
			SafeExtract(zipPath2, extraTexturesDir);
			SafeExtract(zipPath3, contentTexturesDir);
			App.Logger?.WriteLine("UI::ModGenerator", "Extraction complete.");
			Assembly executingAssembly = Assembly.GetExecutingAssembly();
			Dictionary<string, string[]> dictionary;
			using (Stream stream = executingAssembly.GetManifestResourceStream("Voidstrap.Resources.mappings.json"))
			{
				using StreamReader reader = new StreamReader(stream);
				dictionary = JsonSerializer.Deserialize<Dictionary<string, string[]>>(await reader.ReadToEndAsync());
			}
			App.Logger?.WriteLine("UI::ModGenerator", $"Loaded mappings.json with {dictionary.Count} top-level entries.");
			string text = Path.Combine(VoidstrapTemp, "ExtraContent\\LuaPackages\\Packages\\_Index\\FoundationImages\\FoundationImages");
			string text2 = Directory.EnumerateFiles(text, "GetImageSetData.lua", SearchOption.AllDirectories).FirstOrDefault();
			if (text2 != null)
			{
				App.Logger?.WriteLine("UI::ModGenerator", "Found GetImageSetData.lua at " + text2);
			}
			else
			{
				App.Logger?.WriteLine("UI::ModGenerator", "No GetImageSetData.lua found under " + text);
			}
			DownloadStatusText.Text = "Recoloring images...";
			Color? color = null;
			List<ModGenerator.GradientStop> list = null;
			if (ViewModel.GradientStops.Count == 1)
			{
				color = ViewModel.GradientStops[0].Color;
				App.Logger?.WriteLine("UI::ModGenerator", $"Using solid color for recolor: {color}");
			}
			else
			{
				list = ViewModel.GradientStops.Select((GradientStopViewModel s) => new ModGenerator.GradientStop(s.Offset, s.Color)).ToList();
				App.Logger?.WriteLine("UI::ModGenerator", $"Using gradient with {list.Count} stops for recolor.");
			}
			bool flag = (CursorsCheckBox?.IsChecked == true) ?? false;
			bool flag2 = (ShiftlockCheckBox?.IsChecked == true) ?? false;
			bool flag3 = (EmoteWheelCheckBox?.IsChecked == true) ?? false;
			bool flag4 = (VoiceChatCheckBox?.IsChecked == true) ?? false;
			App.Logger?.WriteLine("UI::ModGenerator", "Starting RecolorAllPngs...");
			ModGenerator.RecolorAllPngs(VoidstrapTemp, color, list, text2 ?? string.Empty, CustomLogoPath, CustomSpinnerPath, (float)_gradientAngle, flag, flag2, flag3, flag4);
			App.Logger?.WriteLine("UI::ModGenerator", "RecolorAllPngs finished.");
			DownloadStatusText.Text = "Cleaning up unnecessary files...";
			HashSet<string> preservePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.Combine(VoidstrapTemp, "ExtraContent\\LuaPackages\\Packages\\_Index\\FoundationImages\\FoundationImages\\SpriteSheets") };
			foreach (string[] value in dictionary.Values)
			{
				string item = Path.Combine(VoidstrapTemp, Path.Combine(value));
				preservePaths.Add(item);
			}
			if (text2 != null)
			{
				preservePaths.Add(text2);
			}
			if (flag)
			{
				preservePaths.Add(Path.Combine(VoidstrapTemp, "content\\textures\\Cursors\\KeyboardMouse\\IBeamCursor.png"));
				preservePaths.Add(Path.Combine(VoidstrapTemp, "content\\textures\\Cursors\\KeyboardMouse\\ArrowCursor.png"));
				preservePaths.Add(Path.Combine(VoidstrapTemp, "content\\textures\\Cursors\\KeyboardMouse\\ArrowFarCursor.png"));
			}
			if (flag2)
			{
				preservePaths.Add(Path.Combine(VoidstrapTemp, "content\\textures\\MouseLockedCursor.png"));
			}
			if (flag3)
			{
				string path = Path.Combine(VoidstrapTemp, "content\\textures\\ui\\Emotes\\Large");
				preservePaths.Add(Path.Combine(path, "SelectedGradient.png"));
				preservePaths.Add(Path.Combine(path, "SelectedGradient@2x.png"));
				preservePaths.Add(Path.Combine(path, "SelectedGradient@3x.png"));
				preservePaths.Add(Path.Combine(path, "SelectedLine.png"));
				preservePaths.Add(Path.Combine(path, "SelectedLine@2x.png"));
				preservePaths.Add(Path.Combine(path, "SelectedLine@3x.png"));
			}
			if (flag4)
			{
				Dictionary<string, (string, string[])> dictionary2 = new Dictionary<string, (string, string[])>();
				dictionary2["VoiceChat"] = ("content\\textures\\ui\\VoiceChat", new string[27]
				{
					"Blank.png", "Blank@2x.png", "Blank@3x.png", "Error.png", "Error@2x.png", "Error@3x.png", "Muted.png", "Muted@2x.png", "Muted@3x.png", "Unmuted0.png",
					"Unmuted0@2x.png", "Unmuted0@3x.png", "Unmuted20.png", "Unmuted20@2x.png", "Unmuted20@3x.png", "Unmuted40.png", "Unmuted40@2x.png", "Unmuted40@3x.png", "Unmuted60.png", "Unmuted60@2x.png",
					"Unmuted60@3x.png", "Unmuted80.png", "Unmuted80@2x.png", "Unmuted80@3x.png", "Unmuted100.png", "Unmuted100@2x.png", "Unmuted100@3x.png"
				});
				dictionary2["SpeakerNew"] = ("content\\textures\\ui\\VoiceChat\\SpeakerNew", new string[24]
				{
					"Unmuted60@3x.png", "Unmuted80.png", "Unmuted80@2x.png", "Unmuted80@3x.png", "Unmuted100.png", "Unmuted100@2x.png", "Unmuted100@3x.png", "Error.png", "Error@2x.png", "Error@3x.png",
					"Muted.png", "Muted@2x.png", "Muted@3x.png", "Unmuted0.png", "Unmuted0@2x.png", "Unmuted0@3x.png", "Unmuted20.png", "Unmuted20@2x.png", "Unmuted20@3x.png", "Unmuted40.png",
					"Unmuted40@2x.png", "Unmuted40@3x.png", "Unmuted60.png", "Unmuted60@2x.png"
				});
				dictionary2["SpeakerLight"] = ("content\\textures\\ui\\VoiceChat\\SpeakerLight", new string[24]
				{
					"Muted@2x.png", "Muted@3x.png", "Unmuted0.png", "Unmuted0@2x.png", "Unmuted0@3x.png", "Unmuted20.png", "Unmuted20@2x.png", "Unmuted20@3x.png", "Unmuted40.png", "Unmuted40@2x.png",
					"Unmuted40@3x.png", "Unmuted60.png", "Unmuted60@2x.png", "Unmuted60@3x.png", "Unmuted80.png", "Unmuted80@2x.png", "Unmuted80@3x.png", "Unmuted100.png", "Unmuted100@2x.png", "Unmuted100@3x.png",
					"Error.png", "Error@2x.png", "Error@3x.png", "Muted.png"
				});
				dictionary2["SpeakerDark"] = ("content\\textures\\ui\\VoiceChat\\SpeakerDark", new string[24]
				{
					"Unmuted40.png", "Unmuted40@2x.png", "Unmuted40@3x.png", "Unmuted60.png", "Unmuted60@2x.png", "Unmuted60@3x.png", "Unmuted80.png", "Unmuted80@2x.png", "Unmuted80@3x.png", "Unmuted100.png",
					"Unmuted100@2x.png", "Unmuted100@3x.png", "Error.png", "Error@2x.png", "Error@3x.png", "Muted.png", "Muted@2x.png", "Muted@3x.png", "Unmuted0.png", "Unmuted0@2x.png",
					"Unmuted0@3x.png", "Unmuted20.png", "Unmuted20@2x.png", "Unmuted20@3x.png"
				});
				dictionary2["RedSpeakerLight"] = ("content\\textures\\ui\\VoiceChat\\RedSpeakerLight", new string[18]
				{
					"Unmuted20.png", "Unmuted20@2x.png", "Unmuted20@3x.png", "Unmuted40.png", "Unmuted40@2x.png", "Unmuted40@3x.png", "Unmuted60.png", "Unmuted60@2x.png", "Unmuted60@3x.png", "Unmuted80.png",
					"Unmuted80@2x.png", "Unmuted80@3x.png", "Unmuted100.png", "Unmuted100@2x.png", "Unmuted100@3x.png", "Unmuted0.png", "Unmuted0@2x.png", "Unmuted0@3x.png"
				});
				dictionary2["RedSpeakerDark"] = ("content\\textures\\ui\\VoiceChat\\RedSpeakerDark", new string[18]
				{
					"Unmuted20.png", "Unmuted20@2x.png", "Unmuted20@3x.png", "Unmuted40.png", "Unmuted40@2x.png", "Unmuted40@3x.png", "Unmuted60.png", "Unmuted60@2x.png", "Unmuted60@3x.png", "Unmuted80.png",
					"Unmuted80@2x.png", "Unmuted80@3x.png", "Unmuted100.png", "Unmuted100@2x.png", "Unmuted100@3x.png", "Unmuted0.png", "Unmuted0@2x.png", "Unmuted0@3x.png"
				});
				dictionary2["New"] = ("content\\textures\\ui\\VoiceChat\\New", new string[24]
				{
					"Error.png", "Error@2x.png", "Error@3x.png", "Unmuted0.png", "Unmuted0@2x.png", "Unmuted0@3x.png", "Unmuted20.png", "Unmuted20@2x.png", "Unmuted20@3x.png", "Unmuted40.png",
					"Unmuted40@2x.png", "Unmuted40@3x.png", "Unmuted60.png", "Unmuted60@2x.png", "Unmuted60@3x.png", "Unmuted80.png", "Unmuted80@2x.png", "Unmuted80@3x.png", "Unmuted100.png", "Unmuted100@2x.png",
					"Unmuted100@3x.png", "Blank.png", "Blank@2x.png", "Blank@3x.png"
				});
				dictionary2["MicLight"] = ("content\\textures\\ui\\VoiceChat\\MicLight", new string[24]
				{
					"Error.png", "Error@2x.png", "Error@3x.png", "Muted.png", "Muted@2x.png", "Muted@3x.png", "Unmuted0.png", "Unmuted0@2x.png", "Unmuted0@3x.png", "Unmuted20.png",
					"Unmuted20@2x.png", "Unmuted20@3x.png", "Unmuted40.png", "Unmuted40@2x.png", "Unmuted40@3x.png", "Unmuted60.png", "Unmuted60@2x.png", "Unmuted60@3x.png", "Unmuted80.png", "Unmuted80@2x.png",
					"Unmuted80@3x.png", "Unmuted100.png", "Unmuted100@2x.png", "Unmuted100@3x.png"
				});
				dictionary2["MicDark"] = ("content\\textures\\ui\\VoiceChat\\MicDark", new string[24]
				{
					"Muted.png", "Muted@2x.png", "Muted@3x.png", "Unmuted0.png", "Unmuted0@2x.png", "Unmuted0@3x.png", "Unmuted20.png", "Unmuted20@2x.png", "Unmuted20@3x.png", "Unmuted40.png",
					"Unmuted40@2x.png", "Unmuted40@3x.png", "Unmuted60.png", "Unmuted60@2x.png", "Unmuted60@3x.png", "Unmuted80.png", "Unmuted80@2x.png", "Unmuted80@3x.png", "Unmuted100.png", "Unmuted100@2x.png",
					"Unmuted100@3x.png", "Error.png", "Error@2x.png", "Error@3x.png"
				});
				foreach (var value2 in dictionary2.Values)
				{
					string path2 = Path.Combine(VoidstrapTemp, value2.Item1);
					string[] item2 = value2.Item2;
					foreach (string path3 in item2)
					{
						preservePaths.Add(Path.Combine(path2, path3));
					}
				}
			}
			if (Directory.Exists(luaPackagesDir))
			{
				DeleteExcept(luaPackagesDir);
			}
			if (Directory.Exists(extraTexturesDir))
			{
				DeleteExcept(extraTexturesDir);
			}
			if (Directory.Exists(contentTexturesDir))
			{
				DeleteExcept(contentTexturesDir);
			}
			string path4 = Path.Combine(VoidstrapTemp, "info.json");
			object colorsUsed = (color.HasValue ? ((object)new
			{
				SolidColor = $"#{color.Value.R:X2}{color.Value.G:X2}{color.Value.B:X2}"
			}) : ((object)((list == null || list.Count <= 0) ? null : list.Select((ModGenerator.GradientStop g) => new
			{
				Stop = g.Stop,
				Color = $"#{g.Color.R:X2}{g.Color.G:X2}{g.Color.B:X2}"
			}).ToArray())));
			string contents = JsonSerializer.Serialize(new
			{
				VoidstrapVersion = App.Version,
				CreatedUsing = "Voidstrap",
				RobloxVersion = version,
				RobloxVersionHash = versionHash,
				OptionsUsed = new
				{
					ColorCursors = flag,
					ColorShiftlock = flag2,
					ColorVoicechat = flag4,
					ColorEmoteWheel = flag3,
					GradientAngle = Math.Round(_gradientAngle, 2)
				},
				ColorsUsed = colorsUsed
			}, new JsonSerializerOptions
			{
				WriteIndented = true
			});
			await File.WriteAllTextAsync(path4, contents);
			if (IncludeModificationsCheckBox.IsChecked == true)
			{
				if (!Directory.Exists(Paths.Mods))
				{
					Directory.CreateDirectory(Paths.Mods);
				}
				int num2 = 0;
				string[] item2 = Directory.GetFiles(VoidstrapTemp, "*", SearchOption.AllDirectories);
				foreach (string text3 in item2)
				{
					if (!Path.GetExtension(text3).Equals(".zip", StringComparison.OrdinalIgnoreCase))
					{
						string relativePath = Path.GetRelativePath(VoidstrapTemp, text3);
						string text4 = Path.Combine(Paths.Mods, relativePath);
						Directory.CreateDirectory(Path.GetDirectoryName(text4));
						File.Copy(text3, text4, overwrite: true);
						num2++;
					}
				}
				DownloadStatusText.Text = "Mod files copied to " + Paths.Mods;
				App.Logger?.WriteLine("UI::ModGenerator", $"Copied {num2} files to {Paths.Mods}");
			}
			else
			{
				Microsoft.Win32.SaveFileDialog saveFileDialog = new Microsoft.Win32.SaveFileDialog
				{
					FileName = "VoidstrapMod.zip",
					Filter = "ZIP Archives (*.zip)|*.zip",
					Title = "VoidstrapMod"
				};
				if (saveFileDialog.ShowDialog() == true)
				{
					ModGenerator.ZipResult(VoidstrapTemp, saveFileDialog.FileName);
					DownloadStatusText.Text = "Mod generated successfully! Saved to: " + saveFileDialog.FileName;
					App.Logger?.WriteLine("UI::ModGenerator", "Mod zip created at " + saveFileDialog.FileName);
				}
				else
				{
					DownloadStatusText.Text = "Save cancelled by user.";
					App.Logger?.WriteLine("UI::ModGenerator", "User cancelled save dialog.");
				}
			}
			overallSw.Stop();
			App.Logger?.WriteLine("UI::ModGenerator", $"Mod generation completed successfully in {overallSw.ElapsedMilliseconds} ms.");
			void DeleteExcept(string dir)
			{
				string[] files = Directory.GetFiles(dir);
				foreach (string text5 in files)
				{
					if (!preservePaths.Contains(text5))
					{
						try
						{
							File.Delete(text5);
						}
						catch
						{
						}
					}
				}
				files = Directory.GetDirectories(dir);
				foreach (string text6 in files)
				{
					if (!preservePaths.Contains(text6))
					{
						try
						{
							DeleteExcept(text6);
							if (Directory.Exists(text6) && !Directory.EnumerateFileSystemEntries(text6).Any())
							{
								Directory.Delete(text6);
							}
						}
						catch
						{
						}
					}
				}
			}
		}
		catch (Exception ex)
		{
			DownloadStatusText.Text = "Error: " + ex.Message;
			App.Logger?.WriteException("UI::ModGenerator", ex);
		}
		finally
		{
			GenerateModButton.IsEnabled = true;
			AddStopButton.IsEnabled = true;
		}
		static void SafeExtract(string archiveFileName, string targetDir)
		{
			if (Directory.Exists(targetDir))
			{
				try
				{
					Directory.Delete(targetDir, recursive: true);
				}
				catch (Exception ex2)
				{
					App.Logger?.WriteException("UI::ModGenerator", ex2);
					throw;
				}
			}
			Directory.CreateDirectory(targetDir);
			using ZipArchive zipArchive = ZipFile.OpenRead(archiveFileName);
			foreach (ZipArchiveEntry entry in zipArchive.Entries)
			{
				if (!string.IsNullOrEmpty(entry.FullName) && !entry.FullName.EndsWith("/") && !entry.FullName.EndsWith("\\"))
				{
					string fullPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
					if (!fullPath.StartsWith(Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
					{
						throw new IOException("Entry " + entry.FullName + " is trying to extract outside of " + targetDir);
					}
					Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
					entry.ExtractToFile(fullPath, overwrite: true);
				}
			}
		}
	}

	private void OnSelectCustomLogo_Click(object sender, RoutedEventArgs e)
	{
		Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
		{
			Filter = "Image Files (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
			Title = "Select Custom Roblox Logo"
		};
		if (openFileDialog.ShowDialog() == true)
		{
			CustomLogoPath = openFileDialog.FileName;
			UpdatePreviewAsync();
		}
	}

	private void OnClearCustomLogo_Click(object sender, RoutedEventArgs e)
	{
		CustomLogoPath = null;
		UpdatePreviewAsync();
	}

	private void OnSelectCustomSpinner_Click(object sender, RoutedEventArgs e)
	{
		Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
		{
			Filter = "Image Files (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
			Title = "Select Custom Spinner"
		};
		if (openFileDialog.ShowDialog() == true)
		{
			CustomSpinnerPath = openFileDialog.FileName;
		}
	}

	private void OnClearCustomSpinner_Click(object sender, RoutedEventArgs e)
	{
		CustomSpinnerPath = null;
	}

	private void InitializePreview()
	{
		LoadEmbeddedPreviewSheet();
		PopulateSpriteSelector();
		UpdatePreviewAsync();
	}

	private void LoadEmbeddedPreviewSheet()
	{
		try
		{
			Assembly executingAssembly = Assembly.GetExecutingAssembly();
			string text = executingAssembly.GetManifestResourceNames().FirstOrDefault((string n) => n.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && n.Contains("Voidstrap.Resources"));
			if (text == null)
			{
				text = executingAssembly.GetManifestResourceNames().FirstOrDefault((string n) => n.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
			}
			if (text == null)
			{
				return;
			}
			using Stream stream = executingAssembly.GetManifestResourceStream(text);
			if (stream == null)
			{
				return;
			}
			using Bitmap bitmap = new Bitmap(stream);
			_sheetOriginalBitmap?.Dispose();
			_sheetOriginalBitmap = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppArgb);
			using Graphics graphics = Graphics.FromImage(_sheetOriginalBitmap);
			graphics.DrawImage(bitmap, 0, 0, bitmap.Width, bitmap.Height);
		}
		catch (Exception ex)
		{
			App.Logger?.WriteException("ModsPage::LoadEmbeddedPreviewSheet", ex);
		}
	}

	private static List<ModGenerator.SpriteDef> ParseHardcodedSpriteList()
	{
		string[] obj = new string[36]
		{
			"like_off 0x0 72x72", "rocket_off 74x0 72x72", "heart_on 148x0 72x72", "trophy_off 222x0 72x72", "heart_off 296x0 72x72", "report_off 370x0 72x72", "dislike_off 0x74 72x72", "music 74x74 72x72", "player_count 148x74 72x72", "selfview_on 222x74 72x72",
			"notification_off 296x74 72x72", "send 370x74 72x72", "like_on 0x148 72x72", "robux 74x148 72x72", "backpack_on 148x148 72x72", "report_on 222x148 72x72", "search 296x148 72x72", "notification_on 370x148 72x72", "dislike_on 0x222 72x72", "chat_on 74x222 72x72",
			"backpack_off 148x222 72x72", "fingerprint 222x222 72x72", "roblox 296x222 72x72", "roblox_studio 370x222 72x72", "notepad 0x296 72x72", "chat_off 74x296 72x72", "close 148x296 72x72", "add 222x296 72x72", "sync 296x296 72x72", "pin 370x296 72x72",
			"picture 0x370 72x72", "enlarge 74x370 72x72", "headset_locked 148x370 72x72", "friends_off 222x370 72x72", "friends_on 296x370 72x72", "person_camera 370x370 72x72"
		};
		List<ModGenerator.SpriteDef> list = new List<ModGenerator.SpriteDef>();
		string[] array = obj;
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = array[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
			if (array2.Length >= 3)
			{
				string name = array2[0];
				string[] array3 = array2[1].Split('x');
				int x = int.Parse(array3[0]);
				int y = int.Parse(array3[1]);
				string[] array4 = array2[2].Split('x');
				int w = int.Parse(array4[0]);
				int h = int.Parse(array4[1]);
				list.Add(new ModGenerator.SpriteDef(name, x, y, w, h));
			}
		}
		return list;
	}

	private void PopulateSpriteSelector()
	{
		SpriteSelector.ItemsSource = _previewSprites.Select((ModGenerator.SpriteDef s) => s.Name).ToList();
		if (SpriteSelector.Items.Count > 0)
		{
			SpriteSelector.SelectedIndex = 0;
		}
	}

	private async Task UpdatePreviewAsync()
	{
		_previewCts?.Cancel();
		_previewCts = new CancellationTokenSource();
		CancellationToken ct = _previewCts.Token;
		try
		{
			Color? solidColor = null;
			List<ModGenerator.GradientStop> gradient = null;
			if (ViewModel.GradientStops.Count == 1)
			{
				solidColor = ViewModel.GradientStops[0].Color;
			}
			else
			{
				gradient = ViewModel.GradientStops.Select((GradientStopViewModel s) => new ModGenerator.GradientStop(s.Offset, s.Color)).ToList();
			}
			string customRobloxPath = (string.IsNullOrEmpty(CustomLogoPath) ? null : CustomLogoPath);
			if (_sheetOriginalBitmap == null)
			{
				return;
			}
			byte[] sheetBytes;
			using (MemoryStream memoryStream = new MemoryStream())
			{
				_sheetOriginalBitmap.Save(memoryStream, ImageFormat.Png);
				sheetBytes = memoryStream.ToArray();
			}
			Bitmap bmp = await Task.Run(delegate
			{
				if (ct.IsCancellationRequested)
				{
					return (Bitmap)null;
				}
				try
				{
					using MemoryStream stream = new MemoryStream(sheetBytes);
					using Bitmap sheetBmp = new Bitmap(stream);
					float gradientAngleDeg = (float)_gradientAngle;
					return RenderPreviewSheet(sheetBmp, solidColor, gradient, customRobloxPath, gradientAngleDeg);
				}
				catch (Exception ex3)
				{
					App.Logger?.WriteException("ModsPage::UpdatePreviewAsync(Task)", ex3);
					return (Bitmap)null;
				}
			}, ct).ConfigureAwait(continueOnCapturedContext: false);
			if (bmp != null)
			{
				await base.Dispatcher.InvokeAsync(delegate
				{
					SheetPreview.Source = BitmapToImageSource(bmp);
					UpdateSpritePreviewFromBitmap(bmp);
				});
				bmp.Dispose();
			}
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex2)
		{
			App.Logger?.WriteException("ModsPage::UpdatePreviewAsync", ex2);
		}
	}

	private Bitmap RenderPreviewSheet(Bitmap sheetBmp, Color? solidColor, List<ModGenerator.GradientStop>? gradient, string? customRobloxPath, float gradientAngleDeg)
	{
		if (sheetBmp == null)
		{
			throw new InvalidOperationException("sheetBmp is null.");
		}
		Bitmap bitmap = new Bitmap(sheetBmp.Width, sheetBmp.Height, PixelFormat.Format32bppArgb);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.CompositingMode = CompositingMode.SourceOver;
			graphics.CompositingQuality = CompositingQuality.HighQuality;
			graphics.SmoothingMode = SmoothingMode.HighQuality;
			graphics.DrawImage(sheetBmp, 0, 0);
		}
		Bitmap bitmap2 = null;
		if (!string.IsNullOrEmpty(customRobloxPath) && File.Exists(customRobloxPath))
		{
			using FileStream stream = new FileStream(customRobloxPath, FileMode.Open, FileAccess.Read, FileShare.Read);
			using Bitmap bitmap3 = new Bitmap(stream);
			bitmap2 = new Bitmap(bitmap3.Width, bitmap3.Height, PixelFormat.Format32bppArgb);
			using Graphics graphics2 = Graphics.FromImage(bitmap2);
			graphics2.DrawImage(bitmap3, 0, 0, bitmap3.Width, bitmap3.Height);
		}
		try
		{
			foreach (ModGenerator.SpriteDef previewSprite in _previewSprites)
			{
				if (previewSprite.W <= 0 || previewSprite.H <= 0)
				{
					continue;
				}
				Rectangle rect = new Rectangle(previewSprite.X, previewSprite.Y, previewSprite.W, previewSprite.H);
				if (string.Equals(previewSprite.Name, "roblox", StringComparison.OrdinalIgnoreCase))
				{
					if (bitmap2 != null)
					{
						using (Graphics graphics3 = Graphics.FromImage(bitmap))
						{
							graphics3.CompositingMode = CompositingMode.SourceCopy;
							using (SolidBrush brush = new SolidBrush(Color.FromArgb(0, 0, 0, 0)))
							{
								graphics3.FillRectangle(brush, rect);
							}
							graphics3.InterpolationMode = InterpolationMode.HighQualityBicubic;
							graphics3.CompositingMode = CompositingMode.SourceOver;
							graphics3.DrawImage(bitmap2, rect);
						}
						continue;
					}
					using (Bitmap original = sheetBmp.Clone(rect, PixelFormat.Format32bppArgb))
					{
						using Bitmap image = ApplyMaskPreview(original, solidColor, gradient, gradientAngleDeg);
						using Graphics graphics4 = Graphics.FromImage(bitmap);
						graphics4.CompositingMode = CompositingMode.SourceOver;
						graphics4.DrawImage(image, rect);
					}
					continue;
				}
				using Bitmap original2 = sheetBmp.Clone(rect, PixelFormat.Format32bppArgb);
				using Bitmap image2 = ApplyMaskPreview(original2, solidColor, gradient, gradientAngleDeg);
				using Graphics graphics5 = Graphics.FromImage(bitmap);
				graphics5.CompositingMode = CompositingMode.SourceOver;
				graphics5.DrawImage(image2, rect);
			}
			return bitmap;
		}
		finally
		{
			bitmap2?.Dispose();
		}
	}

	private unsafe Bitmap ApplyMaskPreview(Bitmap original, Color? solidColor, List<ModGenerator.GradientStop>? gradient, float gradientAngleDeg)
	{
		if (original.Width == 0 || original.Height == 0)
		{
			return new Bitmap(original);
		}
		Bitmap bitmap = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppArgb);
		Rectangle rect = new Rectangle(0, 0, original.Width, original.Height);
		BitmapData bitmapData = original.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
		BitmapData bitmapData2 = bitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
		double num = (double)gradientAngleDeg * Math.PI / 180.0;
		double num2 = Math.Cos(num);
		double num3 = Math.Sin(num);
		double num4 = original.Width - 1;
		double num5 = original.Height - 1;
		double[] source = new double[4]
		{
			0.0 * num2 + 0.0 * num3,
			num4 * num2 + 0.0 * num3,
			0.0 * num2 + num5 * num3,
			num4 * num2 + num5 * num3
		};
		double num6 = source.Min();
		double num7 = source.Max() - num6;
		if (Math.Abs(num7) < 1E-06)
		{
			num7 = 1.0;
		}
		byte* scan = (byte*)bitmapData.Scan0;
		byte* scan2 = (byte*)bitmapData2.Scan0;
		int num8 = 4;
		for (int i = 0; i < original.Height; i++)
		{
			for (int j = 0; j < original.Width; j++)
			{
				int num9 = i * bitmapData.Stride + j * num8;
				byte b = scan[num9 + 3];
				if (b <= 5)
				{
					scan2[num9] = 0;
					scan2[num9 + 1] = 0;
					scan2[num9 + 2] = 0;
					scan2[num9 + 3] = 0;
					continue;
				}
				Color color;
				if (gradient != null && gradient.Count > 0)
				{
					float value = (float)(((double)j * num2 + (double)i * num3 - num6) / num7);
					value = Math.Clamp(value, 0f, 1f);
					color = InterpolateGradientPreview(gradient, value);
				}
				else
				{
					color = solidColor ?? Color.White;
				}
				float num10 = (float)(int)b / 255f;
				scan2[num9] = (byte)((float)(int)color.B * num10);
				scan2[num9 + 1] = (byte)((float)(int)color.G * num10);
				scan2[num9 + 2] = (byte)((float)(int)color.R * num10);
				scan2[num9 + 3] = b;
			}
		}
		original.UnlockBits(bitmapData);
		bitmap.UnlockBits(bitmapData2);
		return bitmap;
	}

	private static Color InterpolateGradientPreview(List<ModGenerator.GradientStop> gradient, float t)
	{
		if (gradient == null || gradient.Count == 0)
		{
			return Color.White;
		}
		List<ModGenerator.GradientStop> list = gradient.OrderBy((ModGenerator.GradientStop s) => s.Stop).ToList();
		if (t <= list[0].Stop)
		{
			return list[0].Color;
		}
		if (t >= list[list.Count - 1].Stop)
		{
			return list[list.Count - 1].Color;
		}
		ModGenerator.GradientStop gradientStop = list[0];
		ModGenerator.GradientStop gradientStop2 = list[list.Count - 1];
		for (int num = 0; num < list.Count - 1; num++)
		{
			if (t >= list[num].Stop && t <= list[num + 1].Stop)
			{
				gradientStop = list[num];
				gradientStop2 = list[num + 1];
				break;
			}
		}
		float num2 = gradientStop2.Stop - gradientStop.Stop;
		float value = ((num2 > 0f) ? ((t - gradientStop.Stop) / num2) : 0f);
		value = Math.Clamp(value, 0f, 1f);
		int value2 = (int)Math.Round((float)(int)gradientStop.Color.R + (float)(gradientStop2.Color.R - gradientStop.Color.R) * value);
		int value3 = (int)Math.Round((float)(int)gradientStop.Color.G + (float)(gradientStop2.Color.G - gradientStop.Color.G) * value);
		int value4 = (int)Math.Round((float)(int)gradientStop.Color.B + (float)(gradientStop2.Color.B - gradientStop.Color.B) * value);
		int red = Math.Clamp(value2, 0, 255);
		value3 = Math.Clamp(value3, 0, 255);
		value4 = Math.Clamp(value4, 0, 255);
		return Color.FromArgb(red, value3, value4);
	}

	private void UpdateSpritePreviewFromBitmap(Bitmap sheetBmp)
	{
		if (SpriteSelector.SelectedItem == null)
		{
			SpritePreview.Source = null;
			return;
		}
		string sel = SpriteSelector.SelectedItem.ToString();
		ModGenerator.SpriteDef spriteDef = _previewSprites.FirstOrDefault((ModGenerator.SpriteDef s) => string.Equals(s.Name, sel, StringComparison.OrdinalIgnoreCase));
		if (spriteDef == null)
		{
			SpritePreview.Source = null;
			return;
		}
		using Bitmap bitmap = new Bitmap(spriteDef.W, spriteDef.H, PixelFormat.Format32bppArgb);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.DrawImage(sheetBmp, new Rectangle(0, 0, spriteDef.W, spriteDef.H), new Rectangle(spriteDef.X, spriteDef.Y, spriteDef.W, spriteDef.H), GraphicsUnit.Pixel);
		}
		SpritePreview.Source = BitmapToImageSource(bitmap);
	}

	private BitmapImage BitmapToImageSource(Bitmap bmp)
	{
		using MemoryStream memoryStream = new MemoryStream();
		bmp.Save(memoryStream, ImageFormat.Png);
		memoryStream.Position = 0L;
		BitmapImage bitmapImage = new BitmapImage();
		bitmapImage.BeginInit();
		bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
		bitmapImage.StreamSource = memoryStream;
		bitmapImage.EndInit();
		bitmapImage.Freeze();
		return bitmapImage;
	}

	private void OnSpriteSelectorChanged(object sender, SelectionChangedEventArgs e)
	{
		if (SheetPreview.Source is BitmapImage)
		{
			UpdatePreviewAsync();
		}
		else
		{
			UpdatePreviewAsync();
		}
	}

	private void ApplyGradientAngleFromTextBox()
	{
		if (GradientAngleTextBox == null)
		{
			return;
		}
		string text = GradientAngleTextBox.Text?.Trim() ?? string.Empty;
		if (string.IsNullOrEmpty(text))
		{
			_gradientAngle = 0.0;
		}
		else
		{
			if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				GradientAngleTextBox.Text = Math.Round(_gradientAngle).ToString(CultureInfo.InvariantCulture);
				return;
			}
			result = Math.Max(0.0, Math.Min(360.0, result));
			_gradientAngle = result;
		}
		GradientAngleTextBox.Text = Math.Round(_gradientAngle).ToString(CultureInfo.InvariantCulture);
		UpdatePreviewAsync();
	}

	private void GradientAngleTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
	{
		if (!(sender is System.Windows.Controls.TextBox textBox))
		{
			e.Handled = true;
			return;
		}
		string input = textBox.Text.Remove(textBox.SelectionStart, textBox.SelectionLength).Insert(textBox.SelectionStart, e.Text);
		e.Handled = !_angleInputRegex.IsMatch(input);
	}

	private void GradientAngleTextBox_Pasting(object sender, DataObjectPastingEventArgs e)
	{
		if (e.DataObject.GetDataPresent(System.Windows.DataFormats.Text))
		{
			string input = (e.DataObject.GetData(System.Windows.DataFormats.Text) as string) ?? string.Empty;
			if (!_angleInputRegex.IsMatch(input))
			{
				e.CancelCommand();
			}
		}
		else
		{
			e.CancelCommand();
		}
	}

	private void GradientAngleTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
	{
		if (e.Key == Key.Return)
		{
			ApplyGradientAngleFromTextBox();
			Keyboard.ClearFocus();
			e.Handled = true;
		}
	}

	private void GradientAngleTextBox_LostFocus(object sender, RoutedEventArgs e)
	{
		ApplyGradientAngleFromTextBox();
	}

	private void OnAddGradientStop_Click(object sender, RoutedEventArgs e)
	{
		ViewModel.GradientStops.Add(new GradientStopViewModel
		{
			Offset = 1f,
			ColorHex = "#FFFFFF"
		});
		UpdatePreviewAsync();
	}

	private void OnRemoveGradientStop_Click(object sender, RoutedEventArgs e)
	{
		if (sender is System.Windows.Controls.Button { Tag: GradientStopViewModel tag })
		{
			ViewModel.GradientStops.Remove(tag);
			UpdatePreviewAsync();
		}
	}

	private void OnMoveUpGradientStop_Click(object sender, RoutedEventArgs e)
	{
		if (sender is System.Windows.Controls.Button { Tag: GradientStopViewModel tag })
		{
			int num = ViewModel.GradientStops.IndexOf(tag);
			if (num > 0)
			{
				ViewModel.GradientStops.Move(num, num - 1);
			}
			UpdatePreviewAsync();
		}
	}

	private void OnMoveDownGradientStop_Click(object sender, RoutedEventArgs e)
	{
		if (sender is System.Windows.Controls.Button { Tag: GradientStopViewModel tag })
		{
			int num = ViewModel.GradientStops.IndexOf(tag);
			if (num < ViewModel.GradientStops.Count - 1)
			{
				ViewModel.GradientStops.Move(num, num + 1);
			}
			UpdatePreviewAsync();
		}
	}

	private void OnGradientOffsetChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
	{
		UpdatePreviewAsync();
	}

	private void OnGradientColorHexChanged(object sender, TextChangedEventArgs e)
	{
		UpdatePreviewAsync();
	}

	private void OnChangeGradientColor_Click(object sender, RoutedEventArgs e)
	{
		if (sender is System.Windows.Controls.Button { Tag: GradientStopViewModel tag })
		{
			ColorDialog colorDialog = new ColorDialog
			{
				AllowFullOpen = true,
				FullOpen = true,
				Color = ColorTranslator.FromHtml(tag.ColorHex)
			};
			if (colorDialog.ShowDialog() == DialogResult.OK)
			{
				tag.ColorHex = $"#{colorDialog.Color.R:X2}{colorDialog.Color.G:X2}{colorDialog.Color.B:X2}";
				UpdatePreviewAsync();
			}
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
