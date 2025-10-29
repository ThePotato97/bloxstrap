using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows.Markup;
using Voidstrap.Integrations;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels.ContextMenu;

namespace Voidstrap.UI.Elements.ContextMenu;

public partial class OutputConsole : WpfUiWindow, IComponentConnector
{
	public OutputConsole(ActivityWatcher watcher)
	{
		OutputConsoleViewModel outputConsoleViewModel = new OutputConsoleViewModel(watcher);
		outputConsoleViewModel.RequestCloseEvent = (EventHandler)Delegate.Combine(outputConsoleViewModel.RequestCloseEvent, (EventHandler)delegate
		{
			Close();
		});
		base.DataContext = outputConsoleViewModel;
		InitializeComponent();
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
