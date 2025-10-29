using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Voidstrap.Integrations;
using Voidstrap.UI.Elements.Base;
using Voidstrap.UI.ViewModels.ContextMenu;

namespace Voidstrap.UI.Elements.ContextMenu;

public partial class MusicPlayer : WpfUiWindow, IComponentConnector, IStyleConnector
{
	private readonly ActivityWatcher? _activityWatcher;

	private readonly MusicPlayerViewModel _viewModel;

	public MusicPlayer()
		: this(null)
	{
	}

	public MusicPlayer(ActivityWatcher? activityWatcher)
	{
		InitializeComponent();
		_activityWatcher = activityWatcher;
		_viewModel = new MusicPlayerViewModel();
		base.DataContext = _viewModel;
		base.Loaded += MusicPlayer_Loaded;
	}

	private void TrackTitleEdit_KeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Return && sender is TextBox)
		{
			Keyboard.ClearFocus();
			e.Handled = true;
		}
	}

	private void MusicPlayer_Loaded(object sender, RoutedEventArgs e)
	{
		object obj = FindName("SearchBox");
		TextBox searchBox = obj as TextBox;
		if (searchBox != null)
		{
			searchBox.TextChanged += delegate
			{
				_viewModel.SearchQuery = searchBox.Text;
				UpdateFilteredLibrary();
			};
		}
		UpdateFilteredLibrary();
	}

	private void UpdateFilteredLibrary()
	{
		string query = _viewModel.SearchQuery?.ToLower() ?? string.Empty;
		List<TrackItem> list = _viewModel.MusicLibrary.Where((TrackItem t) => (!string.IsNullOrEmpty(t.Title) && t.Title.ToLower().Contains(query)) || (!string.IsNullOrEmpty(t.Artist) && t.Artist.ToLower().Contains(query))).ToList();
		_viewModel.FilteredMusicLibrary.Clear();
		foreach (TrackItem item in list)
		{
			_viewModel.FilteredMusicLibrary.Add(item);
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.10.0")]
	internal Delegate _CreateDelegate(Type delegateType, string handler)
	{
		return Delegate.CreateDelegate(delegateType, this, handler);
	}
}
