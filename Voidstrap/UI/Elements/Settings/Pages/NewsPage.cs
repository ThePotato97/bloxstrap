using System.Windows.Markup;
using Voidstrap.UI.ViewModels.Settings;
using Wpf.Ui.Controls;

namespace Voidstrap.UI.Elements.Settings.Pages;

public partial class NewsPage : UiPage, IComponentConnector
{
	private readonly NewsViewModel _viewModel = new NewsViewModel();

	public NewsPage()
	{
		InitializeComponent();
		base.Loaded += delegate
		{
			if (!(base.DataContext is NewsViewModel))
			{
				base.DataContext = _viewModel;
			}
		};
	}
}
