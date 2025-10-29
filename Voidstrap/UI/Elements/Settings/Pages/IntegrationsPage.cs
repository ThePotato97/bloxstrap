using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Voidstrap.Integrations;
using Voidstrap.Models;
using Voidstrap.UI.ViewModels.Settings;
using Wpf.Ui.Controls;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class IntegrationsPage : UiPage, IComponentConnector
{
	public IntegrationsPage()
	{
		InitializeComponent();
		ActivityWatcher watcher = new ActivityWatcher();
		base.DataContext = new IntegrationsViewModel(watcher);
	}

	private void ValidateUInt32(object sender, TextCompositionEventArgs e)
	{
		e.Handled = !uint.TryParse(e.Text, out var _);
	}

	public void CustomIntegrationSelection(object sender, SelectionChangedEventArgs e)
	{
		IntegrationsViewModel obj = (IntegrationsViewModel)base.DataContext;
		obj.SelectedCustomIntegration = (CustomIntegration)((ListBox)sender).SelectedItem;
		obj.OnPropertyChanged("SelectedCustomIntegration");
	}

	private void ToggleSwitch_Checked(object sender, RoutedEventArgs e)
	{
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
