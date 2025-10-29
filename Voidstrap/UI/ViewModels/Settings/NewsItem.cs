using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;

namespace Voidstrap.UI.ViewModels.Settings;

public class NewsItem : ObservableObject
{
	[ObservableProperty]
	private string title = string.Empty;

	[ObservableProperty]
	[NotifyPropertyChangedFor("IsNew")]
	[NotifyPropertyChangedFor("AgeLabel")]
	private DateTime date;

	[ObservableProperty]
	[NotifyPropertyChangedFor("Tags")]
	[NotifyPropertyChangedFor("DisplayContent")]
	private string content = string.Empty;

	[ObservableProperty]
	private string imageUrl = string.Empty;

	[ObservableProperty]
	private BitmapImage? image;

	public ObservableCollection<string> Tags => new ObservableCollection<string>((from m in Regex.Matches(content ?? string.Empty, "(https?://[^\\s]+)")
		select m.Value.TrimEnd('.', ',', ')') into u
		where Uri.IsWellFormedUriString(u, UriKind.Absolute)
		select u).Distinct().ToList());

	public string DisplayContent => Regex.Replace(content ?? string.Empty, "https?://[^\\s]+", "").Trim();

	public bool IsNew => (DateTime.UtcNow - Date.ToUniversalTime()).TotalHours < 24.0;

	public string AgeLabel
	{
		get
		{
			if (!IsNew)
			{
				return "OLD";
			}
			return "NEW";
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string Title
	{
		get
		{
			return title;
		}
		[MemberNotNull("title")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(title, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Title);
				title = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Title);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public DateTime Date
	{
		get
		{
			return date;
		}
		set
		{
			if (!EqualityComparer<DateTime>.Default.Equals(date, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Date);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsNew);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.AgeLabel);
				date = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Date);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsNew);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.AgeLabel);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string Content
	{
		get
		{
			return content;
		}
		[MemberNotNull("content")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(content, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Content);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Tags);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.DisplayContent);
				content = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Content);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Tags);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.DisplayContent);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string ImageUrl
	{
		get
		{
			return imageUrl;
		}
		[MemberNotNull("imageUrl")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(imageUrl, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ImageUrl);
				imageUrl = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ImageUrl);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public BitmapImage? Image
	{
		get
		{
			return image;
		}
		set
		{
			if (!EqualityComparer<BitmapImage>.Default.Equals(image, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Image);
				image = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Image);
			}
		}
	}
}
