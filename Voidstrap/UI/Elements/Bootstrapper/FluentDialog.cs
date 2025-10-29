using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Markup;
using System.Windows.Shell;
using System.Windows.Threading;
using Voidstrap.Extensions;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.Elements.Bootstrapper.Base;
using Voidstrap.UI.ViewModels.Bootstrapper;

namespace Voidstrap.UI.Elements.Bootstrapper;

public partial class FluentDialog : WpfUiWindow, IBootstrapperDialog, IComponentConnector
{
	private readonly FluentDialogViewModel _viewModel;

	private bool _isClosing;

	public Voidstrap.Bootstrapper? Bootstrapper { get; set; }

	public string? CustomBackgroundPath { get; set; }

	public string Message
	{
		get
		{
			return _viewModel.Message;
		}
		set
		{
			SetProperty("Message", value, delegate(string v)
			{
				_viewModel.Message = v;
			});
		}
	}

	public ProgressBarStyle ProgressStyle
	{
		get
		{
			if (!_viewModel.ProgressIndeterminate)
			{
				return ProgressBarStyle.Continuous;
			}
			return ProgressBarStyle.Marquee;
		}
		set
		{
			SetProperty("ProgressIndeterminate", value == ProgressBarStyle.Marquee, delegate(bool v)
			{
				_viewModel.ProgressIndeterminate = v;
			});
		}
	}

	public int ProgressMaximum
	{
		get
		{
			return _viewModel.ProgressMaximum;
		}
		set
		{
			SetProperty("ProgressMaximum", value, delegate(int v)
			{
				_viewModel.ProgressMaximum = v;
			});
		}
	}

	public int ProgressValue
	{
		get
		{
			return _viewModel.ProgressValue;
		}
		set
		{
			SetProperty("ProgressValue", value, delegate(int v)
			{
				_viewModel.ProgressValue = v;
			});
		}
	}

	public TaskbarItemProgressState TaskbarProgressState
	{
		get
		{
			return _viewModel.TaskbarProgressState;
		}
		set
		{
			SetProperty("TaskbarProgressState", value, delegate(TaskbarItemProgressState v)
			{
				_viewModel.TaskbarProgressState = v;
			});
		}
	}

	public double TaskbarProgressValue
	{
		get
		{
			return _viewModel.TaskbarProgressValue;
		}
		set
		{
			SetProperty("TaskbarProgressValue", value, delegate(double v)
			{
				_viewModel.TaskbarProgressValue = v;
			});
		}
	}

	public bool CancelEnabled
	{
		get
		{
			return _viewModel.CancelEnabled;
		}
		set
		{
			_viewModel.CancelEnabled = value;
			_viewModel.OnPropertyChanged("CancelEnabled");
			_viewModel.OnPropertyChanged("CancelButtonVisibility");
		}
	}

	public FluentDialog(bool aero)
	{
		InitializeComponent();
		_viewModel = new FluentDialogViewModel(this, aero);
		base.DataContext = _viewModel;
		AudioPlayerHelper.PlayStartupAudio();
		base.Closed += delegate
		{
			AudioPlayerHelper.StopAudio();
		};
		base.Title = App.Settings.Prop.BootstrapperTitle;
		base.Icon = App.Settings.Prop.BootstrapperIcon.GetIcon().GetImageSource();
		if (aero)
		{
			base.AllowsTransparency = true;
		}
		string text = Directory.GetFiles(Paths.Base, "bootstrapper_bg.*").FirstOrDefault();
		if (text != null)
		{
			CustomBackgroundPath = text;
		}
		SetBackgroundImage();
		BackgroundEvents.BackgroundChanged += delegate(string path)
		{
			base.Dispatcher.Invoke(delegate
			{
				ChangeBackground(path);
			});
		};
	}

	private void SetBackgroundImage()
	{
		BackgroundManager.SetBackgroundAsync(BackgroundImage, CustomBackgroundPath);
	}

	public async void ChangeBackground(string? newPath)
	{
		CustomBackgroundPath = newPath;
		await BackgroundManager.SetBackgroundAsync(BackgroundImage, CustomBackgroundPath);
	}

	private void UiWindow_Closing(object sender, CancelEventArgs e)
	{
		if (!_isClosing)
		{
			Bootstrapper?.Cancel();
			e.Cancel = true;
		}
	}

	public void ShowBootstrapper()
	{
		ShowDialog();
	}

	public void CloseBootstrapper()
	{
		_isClosing = true;
		base.Dispatcher.InvokeAsync(base.Close, DispatcherPriority.Background);
	}

	public void ShowSuccess(string message, Action? callback = null)
	{
		BaseFunctions.ShowSuccess(message, callback);
	}

	private void SetProperty<T>(string propertyName, T value, Action<T> setter)
	{
		setter(value);
		_viewModel.OnPropertyChanged(propertyName);
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
