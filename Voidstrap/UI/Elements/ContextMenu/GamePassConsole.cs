using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows.Markup;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels.ContextMenu;

namespace Voidstrap.UI.Elements.ContextMenu;

public partial class GamePassConsole : WpfUiWindow, IComponentConnector
{
	public GamePassConsole(long userId)
	{
		InitializeComponent();
		((GamePassConsoleViewModel)(base.DataContext = new GamePassConsoleViewModel())).LoadGamePassesCommand.Execute(userId);
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
