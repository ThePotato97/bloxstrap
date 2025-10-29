using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows.Markup;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels.Dialogs;

namespace Voidstrap.UI.Elements.Dialogs;

public partial class UninstallerDialog : WpfUiWindow, IComponentConnector
{
	public bool Confirmed { get; private set; }

	public bool KeepData { get; private set; } = true;

	public UninstallerDialog()
	{
		UninstallerDialog uninstallerDialog = this;
		UninstallerViewModel viewModel = new UninstallerViewModel();
		viewModel.ConfirmUninstallRequest += delegate
		{
			uninstallerDialog.Confirmed = true;
			uninstallerDialog.KeepData = viewModel.KeepData;
			uninstallerDialog.Close();
		};
		base.DataContext = viewModel;
		InitializeComponent();
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
