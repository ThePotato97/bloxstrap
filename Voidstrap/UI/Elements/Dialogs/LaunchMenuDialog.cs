using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows;
using System.Windows.Markup;
using Voidstrap.Enums;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels.Installer;

namespace Voidstrap.UI.Elements.Dialogs;

public partial class LaunchMenuDialog : WpfUiWindow, IComponentConnector
{
	public NextAction CloseAction;

	public LaunchMenuDialog()
	{
		LaunchMenuViewModel launchMenuViewModel = new LaunchMenuViewModel();
		launchMenuViewModel.CloseWindowRequest += delegate(object? _, NextAction closeAction)
		{
			CloseAction = closeAction;
			Close();
		};
		base.DataContext = launchMenuViewModel;
		InitializeComponent();
	}

	private void Hyperlink_Click(object sender, RoutedEventArgs e)
	{
	}

	private void Anchor_Click(object sender, RoutedEventArgs e)
	{
	}

	private void CardAction_Click(object sender, RoutedEventArgs e)
	{
	}

	private void Hyperlink_Click_1(object sender, RoutedEventArgs e)
	{
	}

	private void Grid_SizeChanged(object sender, SizeChangedEventArgs e)
	{
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
