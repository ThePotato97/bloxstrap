using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using Wpf.Ui.Controls;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class HelpPage : UiPage, IComponentConnector
{
	public HelpPage()
	{
		InitializeComponent();
	}

	private void Expander_Scroll(object sender, ScrollEventArgs e)
	{
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
