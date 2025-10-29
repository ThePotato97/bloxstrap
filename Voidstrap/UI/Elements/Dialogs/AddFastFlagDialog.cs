using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using Microsoft.Win32;
using Voidstrap.Resources;
using Voidstrap.UI.Elements.Base;

namespace Voidstrap.UI.Elements.Dialogs;

public partial class AddFastFlagDialog : WpfUiWindow, IComponentConnector
{
	public MessageBoxResult Result = MessageBoxResult.Cancel;

	public AddFastFlagDialog()
	{
		InitializeComponent();
	}

	private void ImportButton_Click(object sender, RoutedEventArgs e)
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Filter = Strings.FileTypes_JSONFiles + " (*.json;*.txt;*.md)|*.json;*.txt;*.md"
		};
		if (openFileDialog.ShowDialog() == true)
		{
			string text = File.ReadAllText(openFileDialog.FileName);
			JsonTextBox.Text = text;
		}
	}

	private void PresetValuesButton_Click(object sender, RoutedEventArgs e)
	{
		FFlagPresetsDialog fFlagPresetsDialog = new FFlagPresetsDialog();
		if (fFlagPresetsDialog.ShowDialog() == true && !string.IsNullOrEmpty(fFlagPresetsDialog.SelectedValue))
		{
			FlagValueTextBox.Text = fFlagPresetsDialog.SelectedValue;
		}
	}

	private void OKButton_Click(object sender, RoutedEventArgs e)
	{
		Result = MessageBoxResult.OK;
		Close();
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
