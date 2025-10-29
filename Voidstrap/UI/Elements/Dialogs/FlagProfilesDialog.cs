using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using Voidstrap.UI.Elements.Base;

namespace Voidstrap.UI.Elements.Dialogs;

public partial class FlagProfilesDialog : WpfUiWindow, IComponentConnector
{
	public MessageBoxResult Result { get; private set; } = MessageBoxResult.Cancel;

	public FlagProfilesDialog()
	{
		InitializeComponent();
		LoadBackups();
	}

	private void LoadBackups()
	{
		LoadBackup.Items.Clear();
		string path = Path.Combine(Paths.Base, Paths.SavedBackups);
		try
		{
			if (!Directory.Exists(path))
			{
				Directory.CreateDirectory(path);
			}
			string[] files = Directory.GetFiles(path);
			for (int i = 0; i < files.Length; i++)
			{
				string fileName = Path.GetFileName(files[i]);
				if (!string.IsNullOrWhiteSpace(fileName))
				{
					LoadBackup.Items.Add(fileName);
				}
			}
		}
		catch (Exception ex)
		{
			MessageBox.Show("Error loading backups: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
	}

	private void OKButton_Click(object sender, RoutedEventArgs e)
	{
		Result = MessageBoxResult.OK;
		Close();
	}

	private void DeleteButton_Click(object sender, RoutedEventArgs e)
	{
		if (LoadBackup.SelectedItem is string text && !string.IsNullOrWhiteSpace(text))
		{
			App.FastFlags.DeleteBackup(text);
			LoadBackups();
		}
	}

	private void Window_Closing(object sender, CancelEventArgs e)
	{
		e.Cancel = true;
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
