using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace Voidstrap.UI.Elements.Controls;

[ContentProperty("InnerContent")]
public partial class OptionControl : UserControl, IComponentConnector
{
	public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register("Header", typeof(string), typeof(OptionControl));

	public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register("Description", typeof(string), typeof(OptionControl));

	public static readonly DependencyProperty HelpLinkProperty = DependencyProperty.Register("HelpLink", typeof(string), typeof(OptionControl));

	public static readonly DependencyProperty InnerContentProperty = DependencyProperty.Register("InnerContent", typeof(object), typeof(OptionControl));

	public string Header
	{
		get
		{
			return (string)GetValue(HeaderProperty);
		}
		set
		{
			SetValue(HeaderProperty, value);
		}
	}

	public string Description
	{
		get
		{
			return (string)GetValue(DescriptionProperty);
		}
		set
		{
			SetValue(DescriptionProperty, value);
		}
	}

	public string HelpLink
	{
		get
		{
			return (string)GetValue(HelpLinkProperty);
		}
		set
		{
			SetValue(HelpLinkProperty, value);
		}
	}

	public object InnerContent
	{
		get
		{
			return GetValue(InnerContentProperty);
		}
		set
		{
			SetValue(InnerContentProperty, value);
		}
	}

	public OptionControl()
	{
		InitializeComponent();
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
