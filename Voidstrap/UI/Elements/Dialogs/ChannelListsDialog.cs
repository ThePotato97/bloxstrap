using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels.Dialogs;

namespace Voidstrap.UI.Elements.Dialogs;

public partial class ChannelListsDialog : WpfUiWindow, IComponentConnector
{
	public ChannelListsDialog()
	{
		InitializeComponent();
		base.DataContext = new ChannelListsViewModel();
	}

	private void ChannelDataGrid_PreviewKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key != Key.C || !Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
		{
			return;
		}
		List<DeployInfoDisplay> list = ((DataGrid)sender).SelectedItems.Cast<DeployInfoDisplay>().ToList();
		if (list.Count > 0)
		{
			Clipboard.SetText(string.Join(Environment.NewLine, list.Select((DeployInfoDisplay i) => i.ChannelName)));
			e.Handled = true;
		}
	}

	private void Close_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
