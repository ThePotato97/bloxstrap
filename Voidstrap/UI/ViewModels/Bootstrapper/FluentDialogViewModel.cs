using System;
using System.Windows.Media;
using Voidstrap.Enums;
using Voidstrap.Extensions;
using Wpf.Ui.Appearance;

namespace Voidstrap.UI.ViewModels.Bootstrapper;

public class FluentDialogViewModel : BootstrapperDialogViewModel
{
	public BackgroundType WindowBackdropType { get; set; } = BackgroundType.Mica;

	public SolidColorBrush BackgroundColourBrush { get; set; } = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));

	[Obsolete("Do not use this! This is for the designer only.", true)]
	public FluentDialogViewModel()
	{
	}

	public FluentDialogViewModel(IBootstrapperDialog dialog, bool aero)
		: base(dialog)
	{
		WindowBackdropType = (aero ? BackgroundType.Aero : BackgroundType.Mica);
		if (aero)
		{
			BackgroundColourBrush = ((App.Settings.Prop.Theme.GetFinal() == Voidstrap.Enums.Theme.Light) ? new SolidColorBrush(Color.FromArgb(128, 225, 225, 225)) : new SolidColorBrush(Color.FromArgb(128, 30, 30, 30)));
		}
	}
}
