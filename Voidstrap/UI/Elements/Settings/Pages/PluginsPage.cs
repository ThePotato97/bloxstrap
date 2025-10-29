using System.Windows.Markup;
using Voidstrap.UI.ViewModels.Settings;
using Wpf.Ui.Controls;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class PluginsPage : UiPage, IComponentConnector
{
	public PluginsPage()
	{
		InitializeComponent();
		base.DataContext = new PluginsViewModel();
	}
}
