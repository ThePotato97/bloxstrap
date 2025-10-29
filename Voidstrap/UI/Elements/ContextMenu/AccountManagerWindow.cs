using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows.Markup;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels;

namespace Voidstrap.UI.Elements.ContextMenu;

public partial class AccountManagerWindow : WpfUiWindow, IComponentConnector
{
	public AccountManagerWindow()
	{
		InitializeComponent();
		base.DataContext = new AccountBackupsViewModel();
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
