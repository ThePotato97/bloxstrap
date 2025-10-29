using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Markup;
using Voidstrap.Integrations;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels.ContextMenu;

namespace Voidstrap.UI.Elements.ContextMenu;

public partial class ChatLogs : WpfUiWindow, IComponentConnector
{
	public ChatLogs(ActivityWatcher watcher)
	{
		ChatLogsViewModel chatLogsViewModel = new ChatLogsViewModel(watcher);
		chatLogsViewModel.RequestCloseEvent += delegate
		{
			Close();
		};
		base.DataContext = chatLogsViewModel;
		InitializeComponent();
	}

	private void ChatLogsDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
