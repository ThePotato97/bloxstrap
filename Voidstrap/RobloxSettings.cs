using System;
using System.IO;
using System.Xml.Linq;

namespace Voidstrap;

public static class RobloxSettings
{
	private static readonly string SettingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "GlobalBasicSettings_13.xml");

	public static bool IsUncapped()
	{
		try
		{
			if (!File.Exists(SettingsPath))
			{
				return false;
			}
			XElement xElement = FindFPSElement(XDocument.Load(SettingsPath));
			int result;
			return xElement != null && int.TryParse(xElement.Value, out result) && result > 240;
		}
		catch
		{
			return false;
		}
	}

	public static void SetUncapped(bool uncap)
	{
		try
		{
			if (!File.Exists(SettingsPath))
			{
				XDocument xDocument = new XDocument(new XElement("robloxSettings", new XElement("int", new XAttribute("name", "FramerateCap"), uncap ? "9999" : "-1")));
				Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
				xDocument.Save(SettingsPath);
				return;
			}
			XDocument xDocument2 = XDocument.Load(SettingsPath);
			XElement xElement = FindFPSElement(xDocument2);
			if (xElement != null)
			{
				xElement.Value = (uncap ? "9999" : "-1");
			}
			else
			{
				xDocument2.Root?.Add(new XElement("int", new XAttribute("name", "FramerateCap"), uncap ? "9999" : "-1"));
			}
			xDocument2.Save(SettingsPath);
		}
		catch
		{
		}
	}

	private static XElement? FindFPSElement(XDocument doc)
	{
		foreach (XElement item in doc.Descendants("int"))
		{
			XAttribute xAttribute = item.Attribute("name");
			if (xAttribute != null && xAttribute.Value == "FramerateCap")
			{
				return item;
			}
		}
		return null;
	}

	public static bool IsChatVisible()
	{
		try
		{
			if (!File.Exists(SettingsPath))
			{
				return true;
			}
			XElement xElement = FindChatElement(XDocument.Load(SettingsPath));
			if (xElement == null)
			{
				return true;
			}
			return xElement.Value.ToLower() == "true";
		}
		catch
		{
			return true;
		}
	}

	public static void SetChatVisible(bool visible)
	{
		try
		{
			if (!File.Exists(SettingsPath))
			{
				XDocument xDocument = new XDocument(new XElement("robloxSettings", new XElement("bool", new XAttribute("name", "ChatVisible"), visible ? "true" : "false")));
				Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
				xDocument.Save(SettingsPath);
				return;
			}
			XDocument xDocument2 = XDocument.Load(SettingsPath);
			XElement xElement = FindChatElement(xDocument2);
			if (xElement != null)
			{
				xElement.Value = (visible ? "true" : "false");
			}
			else
			{
				xDocument2.Root?.Add(new XElement("bool", new XAttribute("name", "ChatVisible"), visible ? "true" : "false"));
			}
			xDocument2.Save(SettingsPath);
		}
		catch
		{
		}
	}

	private static XElement? FindChatElement(XDocument doc)
	{
		foreach (XElement item in doc.Descendants("bool"))
		{
			XAttribute xAttribute = item.Attribute("name");
			if (xAttribute != null && xAttribute.Value == "ChatVisible")
			{
				return item;
			}
		}
		return null;
	}
}
