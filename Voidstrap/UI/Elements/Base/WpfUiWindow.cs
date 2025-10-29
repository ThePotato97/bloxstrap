using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using Voidstrap.Enums;
using Voidstrap.Extensions;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Mvvm.Contracts;
using Wpf.Ui.Mvvm.Services;

namespace Voidstrap.UI.Elements.Base;

public abstract class WpfUiWindow : UiWindow, IDisposable
{
	private readonly IThemeService _themeService = new ThemeService();

	private ThemeType? _lastAppliedTheme;

	private bool _disposed;

	protected WpfUiWindow()
	{
		ApplyTheme();
	}

	public void ApplyTheme()
	{
		Voidstrap.Enums.Theme final = App.Settings.Prop.Theme.GetFinal();
		ThemeType themeType = ((final != Voidstrap.Enums.Theme.Light) ? ThemeType.Dark : ThemeType.Light);
		if (_lastAppliedTheme != themeType)
		{
			_lastAppliedTheme = themeType;
			_themeService.SetTheme(themeType);
			_themeService.SetSystemAccent();
			string name = Enum.GetName(typeof(Voidstrap.Enums.Theme), final);
			if (name != null)
			{
				Uri source = new Uri("pack://application:,,,/UI/Style/" + name + ".xaml");
				ReplaceThemeDictionary(new ResourceDictionary
				{
					Source = source
				});
			}
		}
	}

	private void ReplaceThemeDictionary(ResourceDictionary newDict)
	{
		if (Application.Current != null)
		{
			Collection<ResourceDictionary> mergedDictionaries = Application.Current.Resources.MergedDictionaries;
			ResourceDictionary resourceDictionary = mergedDictionaries.FirstOrDefault((ResourceDictionary rd) => rd.Source?.ToString().Contains("/UI/Style/") ?? false);
			if (resourceDictionary != null)
			{
				mergedDictionaries.Remove(resourceDictionary);
			}
			mergedDictionaries.Add(newDict);
		}
	}

	protected override void OnSourceInitialized(EventArgs e)
	{
		base.OnSourceInitialized(e);
		if ((App.Settings.Prop.WPFSoftwareRender || App.LaunchSettings.NoGPUFlag.Active) && PresentationSource.FromVisual(this) is HwndSource hwndSource)
		{
			hwndSource.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
		}
	}

	protected override void OnClosed(EventArgs e)
	{
		Dispose();
		base.OnClosed(e);
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			if (_themeService is IDisposable disposable)
			{
				disposable.Dispose();
			}
			_disposed = true;
		}
	}
}
