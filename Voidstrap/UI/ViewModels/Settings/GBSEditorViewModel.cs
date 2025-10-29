using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Xml.Linq;
using Voidstrap.UI.ViewModels.ContextMenu;

namespace Voidstrap.UI.ViewModels.Settings;

public class GBSEditorViewModel : NotifyPropertyChangedViewModel
{
	private readonly string _settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "GlobalBasicSettings_13.xml");

	private XDocument? _doc;

	private XElement? _props;

	public ICommand ResetToDefaultsCommand { get; }

	public float UITransparency
	{
		get
		{
			return GetFloat("PreferredTransparency", 1f);
		}
		set
		{
			SetFloat("PreferredTransparency", value);
			OnPropertyChanged("UITransparency");
		}
	}

	public int PreferredTextSize
	{
		get
		{
			return GetInt("PreferredTextSize", 1);
		}
		set
		{
			SetInt("PreferredTextSize", value);
			OnPropertyChanged("PreferredTextSize");
		}
	}

	public bool ReducedMotion
	{
		get
		{
			return GetBool("ReducedMotion", defaultValue: true);
		}
		set
		{
			SetBool("ReducedMotion", value);
			OnPropertyChanged("ReducedMotion");
		}
	}

	public bool HudVisible
	{
		get
		{
			return !GetBool("UsedHideHudShortcut");
		}
		set
		{
			SetBool("UsedHideHudShortcut", !value);
			OnPropertyChanged("HudVisible");
		}
	}

	public int FramerateCap
	{
		get
		{
			return GetInt("FramerateCap", 60);
		}
		set
		{
			SetInt("FramerateCap", value);
			OnPropertyChanged("FramerateCap");
		}
	}

	public bool VignetteEnabled
	{
		get
		{
			return GetBool("VignetteEnabled", defaultValue: true);
		}
		set
		{
			SetBool("VignetteEnabled", value);
			OnPropertyChanged("VignetteEnabled");
		}
	}

	public int GraphicsQuality
	{
		get
		{
			return GetInt("SavedQualityLevel", 10);
		}
		set
		{
			SetInt("SavedQualityLevel", value);
			OnPropertyChanged("GraphicsQuality");
		}
	}

	public bool Fullscreen
	{
		get
		{
			return GetBool("Fullscreen", defaultValue: true);
		}
		set
		{
			SetBool("Fullscreen", value);
			OnPropertyChanged("Fullscreen");
		}
	}

	public bool VSyncEnabled
	{
		get
		{
			return GetBool("VSyncEnabled");
		}
		set
		{
			SetBool("VSyncEnabled", value);
			OnPropertyChanged("VSyncEnabled");
		}
	}

	public float MasterVolume
	{
		get
		{
			return GetFloat("MasterVolume", 1f);
		}
		set
		{
			SetFloat("MasterVolume", value);
			OnPropertyChanged("MasterVolume");
		}
	}

	public float VoiceChatVolume
	{
		get
		{
			return GetFloat("PartyVoiceVolume", 1f);
		}
		set
		{
			SetFloat("PartyVoiceVolume", value);
			OnPropertyChanged("VoiceChatVolume");
		}
	}

	public float PartyVoiceVolume
	{
		get
		{
			return GetFloat("PartyVoiceVolume", 1f);
		}
		set
		{
			SetFloat("PartyVoiceVolume", value);
			OnPropertyChanged("PartyVoiceVolume");
		}
	}

	public float MouseSensitivity
	{
		get
		{
			return GetFloat("MouseSensitivity", 1f);
		}
		set
		{
			SetFloat("MouseSensitivity", value);
			OnPropertyChanged("MouseSensitivity");
		}
	}

	public bool CameraYInverted
	{
		get
		{
			return GetBool("CameraYInverted");
		}
		set
		{
			SetBool("CameraYInverted", value);
			OnPropertyChanged("CameraYInverted");
		}
	}

	public float GamepadSensitivity
	{
		get
		{
			return GetFloat("GamepadCameraSensitivity", 0.2f);
		}
		set
		{
			SetFloat("GamepadCameraSensitivity", value);
			OnPropertyChanged("GamepadSensitivity");
		}
	}

	public bool ControllerVibration
	{
		get
		{
			return GetBool("HapticStrength", defaultValue: true);
		}
		set
		{
			SetBool("HapticStrength", value);
			OnPropertyChanged("ControllerVibration");
		}
	}

	public bool VREnabled
	{
		get
		{
			return GetBool("VREnabled");
		}
		set
		{
			SetBool("VREnabled", value);
			OnPropertyChanged("VREnabled");
		}
	}

	public int VRComfortSetting
	{
		get
		{
			return GetInt("VRComfortSetting", 2);
		}
		set
		{
			SetInt("VRComfortSetting", value);
			OnPropertyChanged("VRComfortSetting");
		}
	}

	public bool NetworkStatsVisible
	{
		get
		{
			return GetBool("PerformanceStatsVisible");
		}
		set
		{
			SetBool("PerformanceStatsVisible", value);
			OnPropertyChanged("NetworkStatsVisible");
		}
	}

	public bool ChatTranslationEnabled
	{
		get
		{
			return GetBool("ChatTranslationEnabled", defaultValue: true);
		}
		set
		{
			SetBool("ChatTranslationEnabled", value);
			OnPropertyChanged("ChatTranslationEnabled");
		}
	}

	public bool MicroProfilerWebServerEnabled
	{
		get
		{
			return GetBool("MicroProfilerWebServerEnabled");
		}
		set
		{
			SetBool("MicroProfilerWebServerEnabled", value);
			OnPropertyChanged("MicroProfilerWebServerEnabled");
		}
	}

	public bool OnScreenProfilerEnabled
	{
		get
		{
			return GetBool("OnScreenProfilerEnabled");
		}
		set
		{
			SetBool("OnScreenProfilerEnabled", value);
			OnPropertyChanged("OnScreenProfilerEnabled");
		}
	}

	public bool PerformanceStatsVisible
	{
		get
		{
			return GetBool("PerformanceStatsVisible");
		}
		set
		{
			SetBool("PerformanceStatsVisible", value);
			OnPropertyChanged("PerformanceStatsVisible");
		}
	}

	public bool PlayerNamesEnabled
	{
		get
		{
			return GetBool("PlayerNamesEnabled", defaultValue: true);
		}
		set
		{
			SetBool("PlayerNamesEnabled", value);
			OnPropertyChanged("PlayerNamesEnabled");
		}
	}

	public bool BadgeVisible
	{
		get
		{
			return GetBool("BadgeVisible", defaultValue: true);
		}
		set
		{
			SetBool("BadgeVisible", value);
			OnPropertyChanged("BadgeVisible");
		}
	}

	public bool ChatVisible
	{
		get
		{
			return GetBool("ChatVisible", defaultValue: true);
		}
		set
		{
			SetBool("ChatVisible", value);
			OnPropertyChanged("ChatVisible");
		}
	}

	public GBSEditorViewModel()
	{
		ResetToDefaultsCommand = new RelayCommand(ResetToDefaults);
		LoadSettings();
	}

	private void LoadSettings()
	{
		if (File.Exists(_settingsPath))
		{
			_doc = XDocument.Load(_settingsPath);
			_props = _doc.Descendants("Properties").FirstOrDefault();
		}
	}

	private void SaveSettings()
	{
		try
		{
			_doc?.Save(_settingsPath);
		}
		catch
		{
		}
	}

	private string GetValue(string name, string defaultValue)
	{
		if (_props == null)
		{
			return defaultValue;
		}
		XElement xElement = _props.Elements().FirstOrDefault((XElement e) => e.Attribute("name")?.Value == name);
		if (xElement == null)
		{
			xElement = new XElement("string", defaultValue);
			xElement.SetAttributeValue("name", name);
			_props.Add(xElement);
			SaveSettings();
			return defaultValue;
		}
		return xElement.Value;
	}

	private void SetValue(string name, string value, string? type = null)
	{
		if (_props != null)
		{
			XElement xElement = _props.Elements().FirstOrDefault((XElement e) => e.Attribute("name")?.Value == name);
			if (xElement == null)
			{
				xElement = new XElement(type ?? "string", value);
				xElement.SetAttributeValue("name", name);
				_props.Add(xElement);
			}
			else
			{
				xElement.Value = value;
			}
			SaveSettings();
		}
	}

	private bool GetBool(string name, bool defaultValue = false)
	{
		return GetValue(name, defaultValue ? "true" : "false").Equals("true", StringComparison.OrdinalIgnoreCase);
	}

	private void SetBool(string name, bool value)
	{
		SetValue(name, value.ToString().ToLower(), "bool");
	}

	private int GetInt(string name, int defaultValue)
	{
		if (!int.TryParse(GetValue(name, defaultValue.ToString()), out var result))
		{
			return defaultValue;
		}
		return result;
	}

	private void SetInt(string name, int value)
	{
		SetValue(name, value.ToString(), "int");
	}

	private float GetFloat(string name, float defaultValue)
	{
		if (!float.TryParse(GetValue(name, defaultValue.ToString("G", CultureInfo.InvariantCulture)), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return defaultValue;
		}
		return result;
	}

	private void SetFloat(string name, float value)
	{
		SetValue(name, value.ToString("G", CultureInfo.InvariantCulture), "float");
	}

	public void ResetToDefaults()
	{
		try
		{
			if (File.Exists(_settingsPath))
			{
				File.Delete(_settingsPath);
			}
			_doc = new XDocument(new XElement("roblox", new XElement("Item", new XAttribute("class", "UserGameSettings"), new XElement("Properties"))));
			_props = _doc.Descendants("Properties").FirstOrDefault();
			SaveSettings();
			OnPropertyChanged(string.Empty);
		}
		catch (Exception)
		{
		}
	}
}
