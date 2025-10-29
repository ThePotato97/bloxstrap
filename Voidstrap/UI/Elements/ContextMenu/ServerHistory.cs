using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows.Markup;
using Voidstrap.Integrations;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels.ContextMenu;

namespace Voidstrap.UI.Elements.ContextMenu;

public partial class ServerHistory : WpfUiWindow, IComponentConnector
{
	public ServerHistory(ActivityWatcher watcher)
	{
		ServerHistoryViewModel serverHistoryViewModel = new ServerHistoryViewModel(watcher);
		serverHistoryViewModel.RequestCloseEvent += delegate
		{
			Close();
		};
		base.DataContext = serverHistoryViewModel;
		InitializeComponent();
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
