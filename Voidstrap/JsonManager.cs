using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows;
using Voidstrap.Resources;
using Voidstrap.UI;
using Voidstrap.Utility;

namespace Voidstrap;

public class JsonManager<T> where T : class, new()
{
	public T OriginalProp { get; set; } = new T();

	public T Prop { get; set; } = new T();

	public virtual string ClassName => typeof(T).Name;

	public string? LastFileHash { get; private set; }

	public virtual string BackupsLocation => Path.Combine(Paths.Base, "Backup.json");

	public virtual string FileLocation => Path.Combine(Paths.Base, ClassName + ".json");

	public virtual string LOG_IDENT_CLASS => "JsonManager<" + ClassName + ">";

	public virtual void Load(bool alertFailure = true)
	{
		string identifier = LOG_IDENT_CLASS + "::Load";
		App.Logger.WriteLine(identifier, "Loading from " + FileLocation + "...");
		try
		{
			if (!File.Exists(FileLocation))
			{
				App.Logger.WriteLine(identifier, "File does not exist, saving defaults.");
				Save();
				return;
			}
			T val = JsonSerializer.Deserialize<T>(File.ReadAllText(FileLocation));
			if (val == null)
			{
				throw new InvalidOperationException("Deserialization returned null.");
			}
			Prop = val;
			LastFileHash = MD5Hash.FromFile(FileLocation);
			App.Logger.WriteLine(identifier, "Loaded successfully!");
		}
		catch (Exception ex)
		{
			App.Logger.WriteLine(identifier, "Failed to load!");
			App.Logger.WriteException(identifier, ex);
			if (alertFailure)
			{
				Frontend.ShowMessageBox("Failed to load settings:\n\n" + ex.Message, MessageBoxImage.Exclamation);
				try
				{
					string text = FileLocation + ".bak";
					File.Copy(FileLocation, text, overwrite: true);
					App.Logger.WriteLine(identifier, "Created backup file: " + text);
				}
				catch (Exception ex2)
				{
					App.Logger.WriteLine(identifier, "Failed to create backup file: " + FileLocation + ".bak");
					App.Logger.WriteException(identifier, ex2);
				}
			}
			Save();
		}
	}

	public virtual void Save()
	{
		string identifier = LOG_IDENT_CLASS + "::Save";
		App.Logger.WriteLine(identifier, "Saving to " + FileLocation + "...");
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(FileLocation));
			string contents = JsonSerializer.Serialize(Prop, new JsonSerializerOptions
			{
				WriteIndented = true
			});
			File.WriteAllText(FileLocation, contents);
			LastFileHash = MD5Hash.FromFile(FileLocation);
			App.Logger.WriteLine(identifier, "Save complete!");
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			App.Logger.WriteLine(identifier, "Failed to save");
			App.Logger.WriteException(identifier, ex);
			Frontend.ShowMessageBox(string.Format(Strings.Bootstrapper_JsonManagerSaveFailed, ClassName, ex.Message), MessageBoxImage.Exclamation);
		}
	}

	public bool HasFileOnDiskChanged()
	{
		try
		{
			string text = MD5Hash.FromFile(FileLocation);
			return LastFileHash != text;
		}
		catch
		{
			return true;
		}
	}

	public void SaveBackup(string name)
	{
		string savedBackups = Paths.SavedBackups;
		try
		{
			if (!string.IsNullOrWhiteSpace(name))
			{
				Directory.CreateDirectory(savedBackups);
				string path = Path.Combine(savedBackups, name);
				string contents = JsonSerializer.Serialize(Prop, new JsonSerializerOptions
				{
					WriteIndented = true
				});
				File.WriteAllText(path, contents);
				App.Logger.WriteLine("SaveBackup::Backups", "Backup '" + name + "' saved successfully.");
			}
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Failed to save backup:\n" + ex.Message, MessageBoxImage.Hand);
		}
	}

	public void LoadBackup(string? name, bool? clearFlags)
	{
		string savedBackups = Paths.SavedBackups;
		try
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return;
			}
			string path = Path.Combine(savedBackups, name);
			if (!File.Exists(path))
			{
				throw new FileNotFoundException("Backup file '" + name + "' not found.");
			}
			T val = JsonSerializer.Deserialize<T>(File.ReadAllText(path));
			if (val == null)
			{
				throw new InvalidOperationException("Deserialization returned null.");
			}
			if (clearFlags == true)
			{
				Prop = val;
			}
			else if (val is IDictionary<string, object> dictionary && Prop is IDictionary<string, object> dictionary2)
			{
				foreach (KeyValuePair<string, object> item in dictionary)
				{
					if (item.Value != null)
					{
						dictionary2[item.Key] = item.Value;
					}
				}
			}
			App.Logger.WriteLine("LoadBackup::Backups", "Backup '" + name + "' loaded successfully.");
			App.FastFlags.Save();
		}
		catch (Exception ex)
		{
			App.Logger.WriteException("LoadBackup::Backups", ex);
			Frontend.ShowMessageBox("Failed to load backup:\n" + ex.Message, MessageBoxImage.Hand);
		}
	}
}
