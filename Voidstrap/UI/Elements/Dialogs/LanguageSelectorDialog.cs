using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows.Markup;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels.Dialogs;

namespace Voidstrap.UI.Elements.Dialogs;

public partial class LanguageSelectorDialog : WpfUiWindow, IComponentConnector
{
	public LanguageSelectorDialog()
	{
		LanguageSelectorViewModel languageSelectorViewModel = (LanguageSelectorViewModel)(base.DataContext = new LanguageSelectorViewModel());
		InitializeComponent();
		languageSelectorViewModel.CloseRequestEvent += delegate
		{
			Close();
		};
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
