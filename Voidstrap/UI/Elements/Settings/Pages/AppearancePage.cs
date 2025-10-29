using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Markup;
using Voidstrap.UI.ViewModels.Settings;
using Wpf.Ui.Controls;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class AppearancePage : UiPage, IComponentConnector
{
	private bool isThemeInitialized;

	public AppearancePage()
	{
		base.DataContext = new AppearanceViewModel(this);
		InitializeComponent();
	}

	public void CustomThemeSelection(object sender, SelectionChangedEventArgs e)
	{
		AppearanceViewModel obj = (AppearanceViewModel)base.DataContext;
		obj.SelectedCustomTheme = (string)((ListBox)sender).SelectedItem;
		obj.SelectedCustomThemeName = obj.SelectedCustomTheme;
		obj.OnPropertyChanged("SelectedCustomTheme");
		obj.OnPropertyChanged("SelectedCustomThemeName");
	}

	private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!isThemeInitialized)
		{
			isThemeInitialized = true;
		}
		else
		{
			Frontend.ShowMessageBox("This feature is buggy right now so reset the app to apply the new theme!");
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
