using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows.Input;
using System.Windows.Markup;
using Voidstrap.UI.ViewModels.Settings;
using Wpf.Ui.Controls;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class GBSEditorPage : UiPage, IComponentConnector
{
	private GBSEditorViewModel _viewModel;

	public GBSEditorPage()
	{
		SetupViewModel();
		InitializeComponent();
	}

	private void SetupViewModel()
	{
		_viewModel = new GBSEditorViewModel();
		base.DataContext = _viewModel;
	}

	private void ValidateUInt32(object sender, TextCompositionEventArgs e)
	{
		e.Handled = !uint.TryParse(e.Text, out var _);
	}

	private void ValidateFloat(object sender, TextCompositionEventArgs e)
	{
		e.Handled = !float.TryParse(e.Text, out var _);
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
