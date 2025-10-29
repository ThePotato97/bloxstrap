using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;

namespace Voidstrap.Integrations;

public static class ModGenerator
{
	public class SpriteBlacklist
	{
		public List<string> Prefixes { get; set; } = new List<string>();

		public List<string> Suffixes { get; set; } = new List<string>();

		public List<string> Keywords { get; set; } = new List<string>();

		public List<string> Strict { get; set; } = new List<string>();

		public bool IsBlacklisted(string name)
		{
			if (name.StartsWith("icons/graphic/lock", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			foreach (string prefix in Prefixes)
			{
				if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			foreach (string suffix in Suffixes)
			{
				if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			foreach (string keyword in Keywords)
			{
				if (name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			foreach (string item in Strict)
			{
				if (string.Equals(name, item, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		}
	}

	public record GradientStop(float Stop, Color Color);

	public record SpriteDef(string Name, int X, int Y, int W, int H);

	private static class LuaImageSetParser
	{
		public static Dictionary<string, List<SpriteDef>> Parse(string luaPath)
		{
			string input = File.ReadAllText(luaPath);
			Dictionary<string, List<SpriteDef>> dictionary = new Dictionary<string, List<SpriteDef>>();
			foreach (Match item in new Regex("\\['([^']+)'\\]\\s*=\\s*{[^}]*ImageRectOffset\\s*=\\s*Vector2\\.new\\((\\d+),\\s*(\\d+)\\)[^}]*ImageRectSize\\s*=\\s*Vector2\\.new\\((\\d+),\\s*(\\d+)\\)[^}]*ImageSet\\s*=\\s*'([^']+)'", RegexOptions.Compiled).Matches(input))
			{
				string value = item.Groups[1].Value;
				int x = int.Parse(item.Groups[2].Value);
				int y = int.Parse(item.Groups[3].Value);
				int w = int.Parse(item.Groups[4].Value);
				int h = int.Parse(item.Groups[5].Value);
				string path = item.Groups[6].Value + ".png";
				string path2 = Path.Combine(Path.GetDirectoryName(luaPath), "..\\SpriteSheets", path);
				path2 = Path.GetFullPath(path2);
				if (!dictionary.ContainsKey(path2))
				{
					dictionary[path2] = new List<SpriteDef>();
				}
				dictionary[path2].Add(new SpriteDef(value, x, y, w, h));
			}
			return dictionary;
		}
	}

	private static readonly SpriteBlacklist SpriteBlacklistInstance = new SpriteBlacklist
	{
		Prefixes = new List<string> { "chat_bubble/", "component_assets/", "icons/controls/voice/", "icons/graphic/", "squircles/" },
		Suffixes = new List<string>(),
		Keywords = new List<string> { "goldrobux", "icons/common/play" },
		Strict = new List<string> { "gradient/gradient_0_100" }
	};

	public static void RecolorAllPngs(string rootDir, Color? solidColor, List<GradientStop>? gradient = null, string getImageSetDataPath = "", string? customLogoPath = null, string? customSpinnerPath = null, float gradientAngleDeg = 0f, bool recolorCursors = false, bool recolorShiftlock = false, bool recolorEmoteWheel = false, bool recolorVoiceChat = false, IEnumerable<string>? extraSourceDirs = null)
	{
		if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir))
		{
			App.Logger?.WriteLine("UI::Recolor", "Invalid rootDir '" + rootDir + "'");
			return;
		}
		using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Voidstrap.Resources.mappings.json"))
		{
			if (stream == null)
			{
				App.Logger?.WriteLine("UI::Recolor", "mappings.json embedded resource not found");
				return;
			}
			using StreamReader streamReader = new StreamReader(stream);
			Dictionary<string, string[]> dictionary = JsonSerializer.Deserialize<Dictionary<string, string[]>>(streamReader.ReadToEnd());
			if (dictionary == null || dictionary.Count == 0)
			{
				App.Logger?.WriteLine("UI::Recolor", "mappings.json parsed but empty");
				return;
			}
			HashSet<string> hashSet = new HashSet<string>(dictionary.Keys, StringComparer.OrdinalIgnoreCase);
			App.Logger?.WriteLine("UI::Recolor", $"Loaded {hashSet.Count} valid entries from mappings.json");
			App.Logger?.WriteLine("UI::Recolor", "RecolorAllPngs started.");
			foreach (KeyValuePair<string, string[]> item in dictionary)
			{
				string text = Path.Combine(item.Value);
				string path = Path.Combine(rootDir, text);
				if (!File.Exists(path))
				{
					App.Logger?.WriteLine("UI::Recolor", "File missing: " + text);
					continue;
				}
				try
				{
					App.Logger?.WriteLine("UI::Recolor", "Recoloring '" + text + "'");
					SafeRecolorImage(path, solidColor, gradient, gradientAngleDeg);
				}
				catch (Exception ex)
				{
					App.Logger?.WriteLine("UI::Recolor", "Error recoloring '" + text + "': " + ex.Message);
				}
			}
			string key;
			List<SpriteDef> value;
			if (!string.IsNullOrWhiteSpace(getImageSetDataPath) && File.Exists(getImageSetDataPath))
			{
				App.Logger?.WriteLine("UI::Recolor", "Parsing image set data: " + getImageSetDataPath);
				foreach (KeyValuePair<string, List<SpriteDef>> item2 in LuaImageSetParser.Parse(getImageSetDataPath))
				{
					item2.Deconstruct(out key, out value);
					string text2 = key;
					List<SpriteDef> sprites = value;
					if (File.Exists(text2))
					{
						SafeRecolorSpriteSheet(text2, sprites, solidColor, gradient, gradientAngleDeg);
					}
				}
			}
			if (!string.IsNullOrEmpty(customLogoPath) && File.Exists(customLogoPath) && !string.IsNullOrWhiteSpace(getImageSetDataPath) && File.Exists(getImageSetDataPath))
			{
				App.Logger?.WriteLine("UI::Recolor", "Applying custom logo: " + customLogoPath);
				foreach (KeyValuePair<string, List<SpriteDef>> item3 in LuaImageSetParser.Parse(getImageSetDataPath))
				{
					item3.Deconstruct(out key, out value);
					string text3 = key;
					List<SpriteDef> list = value;
					if (!File.Exists(text3))
					{
						continue;
					}
					bool flag = false;
					string text4 = text3 + ".logo.tmp";
					using Bitmap image = LoadBitmapIntoMemory(customLogoPath);
					using (Bitmap bitmap = new Bitmap(text3))
					{
						using Graphics graphics = Graphics.FromImage(bitmap);
						graphics.CompositingMode = CompositingMode.SourceOver;
						graphics.CompositingQuality = CompositingQuality.HighQuality;
						graphics.SmoothingMode = SmoothingMode.HighQuality;
						foreach (SpriteDef item4 in list)
						{
							if (string.Equals(item4.Name, "icons/logo/block", StringComparison.OrdinalIgnoreCase) && item4.W > 0 && item4.H > 0)
							{
								Rectangle rect = new Rectangle(item4.X, item4.Y, item4.W, item4.H);
								CompositingMode compositingMode = graphics.CompositingMode;
								graphics.CompositingMode = CompositingMode.SourceCopy;
								using (SolidBrush brush = new SolidBrush(Color.FromArgb(0, 0, 0, 0)))
								{
									graphics.FillRectangle(brush, rect);
								}
								graphics.CompositingMode = compositingMode;
								graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
								graphics.CompositingMode = CompositingMode.SourceOver;
								graphics.DrawImage(image, rect);
								flag = true;
							}
						}
						if (flag)
						{
							bitmap.Save(text4, ImageFormat.Png);
						}
					}
					if (flag)
					{
						ReplaceFileWithRetry(text3, text4);
						App.Logger?.WriteLine("UI::Recolor", "Replaced logo in " + text3);
					}
				}
			}
			if (!string.IsNullOrEmpty(customSpinnerPath) && File.Exists(customSpinnerPath) && !string.IsNullOrWhiteSpace(getImageSetDataPath) && File.Exists(getImageSetDataPath))
			{
				App.Logger?.WriteLine("UI::Recolor", "Applying custom spinner: " + customSpinnerPath);
				foreach (KeyValuePair<string, List<SpriteDef>> item5 in LuaImageSetParser.Parse(getImageSetDataPath))
				{
					item5.Deconstruct(out key, out value);
					string text5 = key;
					List<SpriteDef> list2 = value;
					if (!File.Exists(text5))
					{
						continue;
					}
					bool flag2 = false;
					string text6 = text5 + ".logo.tmp";
					using Bitmap image2 = LoadBitmapIntoMemory(customSpinnerPath);
					using (Bitmap bitmap2 = new Bitmap(text5))
					{
						using Graphics graphics2 = Graphics.FromImage(bitmap2);
						graphics2.CompositingMode = CompositingMode.SourceOver;
						graphics2.CompositingQuality = CompositingQuality.HighQuality;
						graphics2.SmoothingMode = SmoothingMode.HighQuality;
						foreach (SpriteDef item6 in list2)
						{
							if (string.Equals(item6.Name, "icons/graphic/loadingspinner", StringComparison.OrdinalIgnoreCase) && item6.W > 0 && item6.H > 0)
							{
								Rectangle rect2 = new Rectangle(item6.X, item6.Y, item6.W, item6.H);
								CompositingMode compositingMode2 = graphics2.CompositingMode;
								graphics2.CompositingMode = CompositingMode.SourceCopy;
								using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(0, 0, 0, 0)))
								{
									graphics2.FillRectangle(brush2, rect2);
								}
								graphics2.CompositingMode = compositingMode2;
								graphics2.InterpolationMode = InterpolationMode.HighQualityBicubic;
								graphics2.CompositingMode = CompositingMode.SourceOver;
								graphics2.DrawImage(image2, rect2);
								flag2 = true;
							}
						}
						if (flag2)
						{
							bitmap2.Save(text6, ImageFormat.Png);
						}
					}
					if (flag2)
					{
						ReplaceFileWithRetry(text5, text6);
						App.Logger?.WriteLine("UI::Recolor", "Replaced spinner in " + text5);
					}
				}
			}
			if (recolorCursors)
			{
				TryRecolorFilesByNames(new string[3] { "IBeamCursor.png", "ArrowCursor.png", "ArrowFarCursor.png" }, Path.Combine("content", "textures", "Cursors", "KeyboardMouse"));
			}
			if (recolorShiftlock)
			{
				TryRecolorFilesByNames(new string[1] { "MouseLockedCursor.png" }, Path.Combine("content", "textures"));
			}
			if (recolorEmoteWheel)
			{
				TryRecolorFilesByNames(new string[6] { "SelectedGradient.png", "SelectedGradient@2x.png", "SelectedGradient@3x.png", "SelectedLine.png", "SelectedLine@2x.png", "SelectedLine@3x.png" }, Path.Combine("content", "textures", "ui", "Emotes", "Large"));
			}
			if (recolorVoiceChat)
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
					RecolorGrayParts(value2.Item2, value2.Item1);
				}
			}
			App.Logger?.WriteLine("UI::Recolor", "RecolorAllPngs finished.");
		}
		void RecolorGrayParts(string[] candidateNames, string? relativeDir = null)
		{
			int targetDistThresholdSq = 3600;
			string sep = Path.DirectorySeparatorChar.ToString();
			string[] angle270Patterns = new string[4]
			{
				$"content{sep}textures{sep}ui{sep}VoiceChat",
				$"content{sep}textures{sep}ui{sep}VoiceChat{sep}New",
				$"content{sep}textures{sep}ui{sep}VoiceChat{sep}MicLight",
				$"content{sep}textures{sep}ui{sep}VoiceChat{sep}MicDark"
			};
			string[] angle0Patterns = new string[5]
			{
				$"content{sep}textures{sep}ui{sep}VoiceChat{sep}RedSpeakerDark",
				$"content{sep}textures{sep}ui{sep}VoiceChat{sep}RedSpeakerLight",
				$"content{sep}textures{sep}ui{sep}VoiceChat{sep}SpeakerDark",
				$"content{sep}textures{sep}ui{sep}VoiceChat{sep}SpeakerLight",
				$"content{sep}textures{sep}ui{sep}VoiceChat{sep}SpeakerNew"
			};
			foreach (string name in candidateNames)
			{
				try
				{
					if (string.IsNullOrWhiteSpace(relativeDir))
					{
						goto IL_053e;
					}
					string path2 = Path.Combine(rootDir, relativeDir, name);
					if (!File.Exists(path2))
					{
						goto IL_053e;
					}
					string relPath = Path.Combine(relativeDir, name);
					float gradientAngleDeg2 = AngleForRelativePath(relPath);
					SafeRecolorImageSelective(path2, solidColor, gradient, gradientAngleDeg2, MakeDetector());
					goto end_IL_04de;
					IL_053e:
					List<string> list3 = Directory.EnumerateFiles(rootDir, name, SearchOption.AllDirectories).ToList();
					if (list3.Count == 0)
					{
						list3 = (from p in Directory.EnumerateFiles(rootDir, "*.png", SearchOption.AllDirectories)
							where p.EndsWith(name, StringComparison.OrdinalIgnoreCase)
							select p).ToList();
					}
					if (list3.Count > 0)
					{
						foreach (string item7 in list3)
						{
							try
							{
								string relativePath = Path.GetRelativePath(rootDir, item7);
								float gradientAngleDeg3 = AngleForRelativePath(relativePath);
								SafeRecolorImageSelective(item7, solidColor, gradient, gradientAngleDeg3, MakeDetector());
							}
							catch (Exception ex2)
							{
								App.Logger?.WriteLine("UI::Recolor", "Error recoloring matched file '" + item7 + "': " + ex2.Message);
							}
						}
					}
					else if (extraSourceDirs != null)
					{
						foreach (string extraSourceDir in extraSourceDirs)
						{
							if (!string.IsNullOrWhiteSpace(extraSourceDir) && Directory.Exists(extraSourceDir))
							{
								List<string> list4 = Directory.EnumerateFiles(extraSourceDir, name, SearchOption.AllDirectories).ToList();
								if (list4.Count == 0)
								{
									list4 = (from p in Directory.EnumerateFiles(extraSourceDir, "*.png", SearchOption.AllDirectories)
										where p.EndsWith(name, StringComparison.OrdinalIgnoreCase)
										select p).ToList();
								}
								foreach (string item8 in list4)
								{
									try
									{
										string text7;
										if (!string.IsNullOrWhiteSpace(relativeDir))
										{
											text7 = Path.Combine(rootDir, relativeDir);
										}
										else
										{
											string relativePath2 = Path.GetRelativePath(extraSourceDir, Path.GetDirectoryName(item8) ?? string.Empty);
											text7 = Path.Combine(rootDir, relativePath2);
										}
										Directory.CreateDirectory(text7);
										string text8 = Path.Combine(text7, name);
										File.Copy(item8, text8, overwrite: true);
										string relativePath3 = Path.GetRelativePath(rootDir, text8);
										float gradientAngleDeg4 = AngleForRelativePath(relativePath3);
										SafeRecolorImageSelective(text8, solidColor, gradient, gradientAngleDeg4, MakeDetector());
										App.Logger?.WriteLine("UI::Recolor", $"Copied + recolored '{item8}' → '{text8}'");
									}
									catch (Exception ex3)
									{
										App.Logger?.WriteLine("UI::Recolor", "Failed copying/recoloring from extraSourceDirs '" + item8 + "': " + ex3.Message);
									}
								}
							}
						}
					}
					end_IL_04de:;
				}
				catch (Exception ex4)
				{
					App.Logger?.WriteLine("UI::Recolor", "Exception while trying to handle '" + name + "': " + ex4.Message);
				}
			}
			float AngleForRelativePath(string text9)
			{
				if (string.IsNullOrWhiteSpace(text9))
				{
					return gradientAngleDeg;
				}
				string text10 = text9.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar)
					.ToLowerInvariant();
				string[] array = angle270Patterns;
				foreach (string text11 in array)
				{
					if (text10.StartsWith(text11, StringComparison.OrdinalIgnoreCase) || text10.Contains(text11 + sep))
					{
						return 270f;
					}
				}
				array = angle0Patterns;
				foreach (string text12 in array)
				{
					if (text10.StartsWith(text12, StringComparison.OrdinalIgnoreCase) || text10.Contains(text12 + sep))
					{
						return 0f;
					}
				}
				return gradientAngleDeg;
			}
			Func<byte, byte, byte, byte, bool> MakeDetector()
			{
				return delegate(byte r, byte g, byte b, byte a)
				{
					if (a < 8)
					{
						return false;
					}
					int num = Math.Max(r, Math.Max(g, b));
					int num2 = Math.Min(r, Math.Min(g, b));
					int num3 = num - num2;
					float num4 = ((num == 0) ? 0f : ((float)num3 / (float)num));
					bool num5 = num3 <= 30 || num4 <= 0.28f;
					bool flag3 = num >= 220;
					int num6 = r - 79;
					int num7 = g - 84;
					int num8 = b - 95;
					bool flag4 = num6 * num6 + num7 * num7 + num8 * num8 <= targetDistThresholdSq;
					return num5 && (flag4 || flag3);
				};
			}
		}
		void TryRecolorFilesByNames(string[] candidateNames, string? relativeDir = null)
		{
			foreach (string name in candidateNames)
			{
				try
				{
					if (string.IsNullOrWhiteSpace(relativeDir))
					{
						goto IL_005b;
					}
					string path2 = Path.Combine(rootDir, relativeDir, name);
					if (!File.Exists(path2))
					{
						goto IL_005b;
					}
					SafeRecolorImage(path2, solidColor, gradient, gradientAngleDeg);
					goto end_IL_0018;
					IL_005b:
					List<string> list3 = Directory.EnumerateFiles(rootDir, name, SearchOption.AllDirectories).ToList();
					if (list3.Count == 0)
					{
						list3 = (from p in Directory.EnumerateFiles(rootDir, "*.png", SearchOption.AllDirectories)
							where p.EndsWith(name, StringComparison.OrdinalIgnoreCase)
							select p).ToList();
					}
					if (list3.Count > 0)
					{
						foreach (string item9 in list3)
						{
							try
							{
								SafeRecolorImage(item9, solidColor, gradient, gradientAngleDeg);
							}
							catch (Exception ex2)
							{
								App.Logger?.WriteLine("UI::Recolor", "Error recoloring matched file '" + item9 + "': " + ex2.Message);
							}
						}
					}
					else if (extraSourceDirs != null)
					{
						foreach (string extraSourceDir2 in extraSourceDirs)
						{
							if (!string.IsNullOrWhiteSpace(extraSourceDir2) && Directory.Exists(extraSourceDir2))
							{
								List<string> list4 = Directory.EnumerateFiles(extraSourceDir2, name, SearchOption.AllDirectories).ToList();
								if (list4.Count == 0)
								{
									list4 = (from p in Directory.EnumerateFiles(extraSourceDir2, "*.png", SearchOption.AllDirectories)
										where p.EndsWith(name, StringComparison.OrdinalIgnoreCase)
										select p).ToList();
								}
								foreach (string item10 in list4)
								{
									try
									{
										string text7;
										if (!string.IsNullOrWhiteSpace(relativeDir))
										{
											text7 = Path.Combine(rootDir, relativeDir);
										}
										else
										{
											string relativePath = Path.GetRelativePath(extraSourceDir2, Path.GetDirectoryName(item10) ?? string.Empty);
											text7 = Path.Combine(rootDir, relativePath);
										}
										Directory.CreateDirectory(text7);
										string text8 = Path.Combine(text7, name);
										File.Copy(item10, text8, overwrite: true);
										SafeRecolorImage(text8, solidColor, gradient, gradientAngleDeg);
										App.Logger?.WriteLine("UI::Recolor", $"Copied + recolored '{item10}' → '{text8}'");
									}
									catch (Exception ex3)
									{
										App.Logger?.WriteLine("UI::Recolor", "Failed copying/recoloring from extraSourceDirs '" + item10 + "': " + ex3.Message);
									}
								}
							}
						}
					}
					end_IL_0018:;
				}
				catch (Exception ex4)
				{
					App.Logger?.WriteLine("UI::Recolor", "Exception while trying to handle '" + name + "': " + ex4.Message);
				}
			}
		}
	}

	private static Bitmap LoadBitmapIntoMemory(string path)
	{
		using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
		Bitmap bitmap = new Bitmap(stream);
		Bitmap bitmap2 = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppArgb);
		using (Graphics graphics = Graphics.FromImage(bitmap2))
		{
			graphics.CompositingMode = CompositingMode.SourceOver;
			graphics.DrawImage(bitmap, new Rectangle(0, 0, bitmap2.Width, bitmap2.Height));
		}
		return bitmap2;
	}

	public static void ZipResult(string sourceDir, string outputZip)
	{
		if (File.Exists(outputZip))
		{
			File.Delete(outputZip);
		}
		ZipFile.CreateFromDirectory(sourceDir, outputZip, CompressionLevel.Optimal, includeBaseDirectory: false);
	}

	private static void SafeRecolorImage(string path, Color? solidColor, List<GradientStop>? gradient, float gradientAngleDeg)
	{
		using (Bitmap original = new Bitmap(path))
		{
			using Bitmap bitmap = ApplyMask(original, solidColor, gradient, gradientAngleDeg);
			string filename = path + ".tmp";
			bitmap.Save(filename, ImageFormat.Png);
		}
		ReplaceFileWithRetry(path, path + ".tmp");
	}

	private static void SafeRecolorSpriteSheet(string sheetPath, List<SpriteDef> sprites, Color? solidColor, List<GradientStop>? gradient, float gradientAngleDeg)
	{
		string text = sheetPath + ".tmp";
		using (Bitmap bitmap = new Bitmap(sheetPath))
		{
			using Bitmap bitmap2 = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppArgb);
			using Graphics graphics = Graphics.FromImage(bitmap2);
			graphics.Clear(Color.Transparent);
			foreach (SpriteDef sprite in sprites)
			{
				if (sprite.W <= 0 || sprite.H <= 0)
				{
					continue;
				}
				if (SpriteBlacklistInstance.IsBlacklisted(sprite.Name))
				{
					Rectangle rect = new Rectangle(sprite.X, sprite.Y, sprite.W, sprite.H);
					using (Bitmap image = bitmap.Clone(rect, bitmap.PixelFormat))
					{
						graphics.DrawImage(image, rect);
					}
					continue;
				}
				Rectangle rect2 = new Rectangle(sprite.X, sprite.Y, sprite.W, sprite.H);
				using Bitmap original = bitmap.Clone(rect2, bitmap.PixelFormat);
				using Bitmap image2 = ApplyMask(original, solidColor, gradient, gradientAngleDeg);
				graphics.DrawImage(image2, rect2);
			}
			bitmap2.Save(text, ImageFormat.Png);
		}
		ReplaceFileWithRetry(sheetPath, text);
	}

	private static void SafeRecolorImageSelective(string path, Color? solidColor, List<GradientStop>? gradient, float gradientAngleDeg, Func<byte, byte, byte, byte, bool> detector)
	{
		using (Bitmap original = new Bitmap(path))
		{
			using Bitmap bitmap = ApplyMaskSelective(original, solidColor, gradient, gradientAngleDeg, detector);
			string filename = path + ".tmp";
			bitmap.Save(filename, ImageFormat.Png);
		}
		ReplaceFileWithRetry(path, path + ".tmp");
	}

	private unsafe static Bitmap ApplyMask(Bitmap original, Color? solidColor, List<GradientStop>? gradient, float gradientAngleDeg)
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
		try
		{
			byte* ptr = (byte*)((IntPtr)bitmapData.Scan0).ToPointer();
			byte* ptr2 = (byte*)((IntPtr)bitmapData2.Scan0).ToPointer();
			int num8 = 4;
			for (int i = 0; i < original.Height; i++)
			{
				for (int j = 0; j < original.Width; j++)
				{
					int num9 = i * bitmapData.Stride + j * num8;
					byte b = ptr[num9 + 3];
					if (b == 0)
					{
						ptr2[num9] = 0;
						ptr2[num9 + 1] = 0;
						ptr2[num9 + 2] = 0;
						ptr2[num9 + 3] = 0;
						continue;
					}
					Color color;
					if (gradient != null && gradient.Count > 0)
					{
						float value = (float)(((double)j * num2 + (double)i * num3 - num6) / num7);
						value = Math.Clamp(value, 0f, 1f);
						color = InterpolateGradient(gradient, value);
					}
					else
					{
						color = solidColor ?? Color.White;
					}
					ptr2[num9] = color.B;
					ptr2[num9 + 1] = color.G;
					ptr2[num9 + 2] = color.R;
					ptr2[num9 + 3] = b;
				}
			}
		}
		finally
		{
			original.UnlockBits(bitmapData);
			bitmap.UnlockBits(bitmapData2);
		}
		return bitmap;
	}

	private unsafe static Bitmap ApplyMaskSelective(Bitmap original, Color? solidColor, List<GradientStop>? gradient, float gradientAngleDeg, Func<byte, byte, byte, byte, bool> detector)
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
		try
		{
			byte* ptr = (byte*)((IntPtr)bitmapData.Scan0).ToPointer();
			byte* ptr2 = (byte*)((IntPtr)bitmapData2.Scan0).ToPointer();
			int num8 = 4;
			for (int i = 0; i < original.Height; i++)
			{
				for (int j = 0; j < original.Width; j++)
				{
					int num9 = i * bitmapData.Stride + j * num8;
					byte b = ptr[num9];
					byte b2 = ptr[num9 + 1];
					byte b3 = ptr[num9 + 2];
					byte b4 = ptr[num9 + 3];
					if (b4 == 0)
					{
						ptr2[num9] = 0;
						ptr2[num9 + 1] = 0;
						ptr2[num9 + 2] = 0;
						ptr2[num9 + 3] = 0;
						continue;
					}
					Color color;
					if (gradient != null && gradient.Count > 0)
					{
						float value = (float)(((double)j * num2 + (double)i * num3 - num6) / num7);
						value = Math.Clamp(value, 0f, 1f);
						color = InterpolateGradient(gradient, value);
					}
					else
					{
						color = solidColor ?? Color.White;
					}
					if (detector(b3, b2, b, b4))
					{
						ptr2[num9] = color.B;
						ptr2[num9 + 1] = color.G;
						ptr2[num9 + 2] = color.R;
						ptr2[num9 + 3] = b4;
					}
					else
					{
						ptr2[num9] = b;
						ptr2[num9 + 1] = b2;
						ptr2[num9 + 2] = b3;
						ptr2[num9 + 3] = b4;
					}
				}
			}
		}
		finally
		{
			original.UnlockBits(bitmapData);
			bitmap.UnlockBits(bitmapData2);
		}
		return bitmap;
	}

	private static Color InterpolateGradient(List<GradientStop> gradient, float t)
	{
		t = Math.Clamp(t, 0f, 1f);
		GradientStop gradientStop = gradient[0];
		GradientStop gradientStop2 = gradient[gradient.Count - 1];
		for (int i = 0; i < gradient.Count - 1; i++)
		{
			if (t >= gradient[i].Stop && t <= gradient[i + 1].Stop)
			{
				gradientStop = gradient[i];
				gradientStop2 = gradient[i + 1];
				break;
			}
		}
		float num = gradientStop2.Stop - gradientStop.Stop;
		float num2 = ((num > 0f) ? ((t - gradientStop.Stop) / num) : 0f);
		int red = Math.Clamp((int)((float)(int)gradientStop.Color.R + (float)(gradientStop2.Color.R - gradientStop.Color.R) * num2), 0, 255);
		int green = Math.Clamp((int)((float)(int)gradientStop.Color.G + (float)(gradientStop2.Color.G - gradientStop.Color.G) * num2), 0, 255);
		int blue = Math.Clamp((int)((float)(int)gradientStop.Color.B + (float)(gradientStop2.Color.B - gradientStop.Color.B) * num2), 0, 255);
		return Color.FromArgb(Math.Clamp((int)((float)(int)gradientStop.Color.A + (float)(gradientStop2.Color.A - gradientStop.Color.A) * num2), 0, 255), red, green, blue);
	}

	private static void ReplaceFileWithRetry(string originalPath, string tempPath)
	{
		int num = 0;
		while (true)
		{
			try
			{
				if (File.Exists(originalPath))
				{
					File.Delete(originalPath);
				}
				File.Move(tempPath, originalPath);
				break;
			}
			catch (IOException)
			{
				num++;
				if (num > 5)
				{
					throw;
				}
				Thread.Sleep(50);
			}
		}
	}
}
