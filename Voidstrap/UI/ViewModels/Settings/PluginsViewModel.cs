using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using CommunityToolkit.Mvvm.Input;
using ICSharpCode.SharpZipLib.Zip;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace Voidstrap.UI.ViewModels.Settings;

public class PluginsViewModel : INotifyPropertyChanged
{
	private class PlayAreaSession
	{
		public List<PluginModel> Plugins { get; set; }

		public string SelectedPlugin { get; set; }
	}

	private bool _suppressCodeSync;

	private PluginModel _selectedPlugin;

	private PluginModel _selectedPublicPlugin;

	private string _pluginXamlCode;

	private string _pluginCsCode;

	private FrameworkElement _pluginPreview;

	private string _newPluginName;

	private readonly string AutoSavePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Voidstrap", "autosave_plugin.zip");

	private readonly string PluginSessionPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Voidstrap", "plugin_session.json");

	public ObservableCollection<PluginModel> LoadedPlugins { get; } = new ObservableCollection<PluginModel>();

	public ObservableCollection<PluginModel> PublicPlugins { get; } = new ObservableCollection<PluginModel>();

	public PluginModel SelectedPlugin
	{
		get
		{
			return _selectedPlugin;
		}
		set
		{
			if (SetProperty(ref _selectedPlugin, value, "SelectedPlugin"))
			{
				RunPluginCommand.NotifyCanExecuteChanged();
			}
			SavePlayArea();
		}
	}

	public PluginModel SelectedPublicPlugin
	{
		get
		{
			return _selectedPublicPlugin;
		}
		set
		{
			if (SetProperty(ref _selectedPublicPlugin, value, "SelectedPublicPlugin"))
			{
				LoadPublicPluginCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public string PluginXamlCode
	{
		get
		{
			return _pluginXamlCode;
		}
		set
		{
			if (SetProperty(ref _pluginXamlCode, value, "PluginXamlCode"))
			{
				UpdateLivePreview();
				AutoSavePlugin();
			}
		}
	}

	public string PluginCsCode
	{
		get
		{
			return _pluginCsCode;
		}
		set
		{
			if (SetProperty(ref _pluginCsCode, value, "PluginCsCode"))
			{
				AutoFixPluginCode();
				UpdateLivePreview();
				AutoSavePlugin();
			}
		}
	}

	public FrameworkElement PluginPreview
	{
		get
		{
			return _pluginPreview;
		}
		set
		{
			SetProperty(ref _pluginPreview, value, "PluginPreview");
		}
	}

	public string NewPluginName
	{
		get
		{
			return _newPluginName;
		}
		set
		{
			if (SetProperty(ref _newPluginName, value, "NewPluginName"))
			{
				AddPluginCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public RelayCommand CompileAndLoadPluginCommand { get; }

	public RelayCommand SavePluginCommand { get; }

	public RelayCommand NewPluginCommand { get; }

	public RelayCommand LoadPublicPluginCommand { get; }

	public RelayCommand RefreshPublicPluginsCommand { get; }

	public RelayCommand RunPluginCommand { get; }

	public RelayCommand AddPluginCommand { get; }

	public event PropertyChangedEventHandler PropertyChanged;

	protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}

	protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
	{
		if (EqualityComparer<T>.Default.Equals(field, value))
		{
			return false;
		}
		field = value;
		OnPropertyChanged(propertyName);
		return true;
	}

	public PluginsViewModel()
	{
		CompileAndLoadPluginCommand = new RelayCommand(CompileAndLoadPlugin);
		SavePluginCommand = new RelayCommand(SavePlugin);
		NewPluginCommand = new RelayCommand(NewPlugin);
		LoadPublicPluginCommand = new RelayCommand(LoadPublicPlugin, () => SelectedPublicPlugin != null);
		RefreshPublicPluginsCommand = new RelayCommand(RefreshPublicPlugins);
		RunPluginCommand = new RelayCommand(RunSelectedPlugin, CanRunPlugin);
		AddPluginCommand = new RelayCommand(AddPluginByName, CanAddPlugin);
		LoadedPlugins.CollectionChanged += delegate
		{
			SavePlayArea();
		};
		AutoLoadPlugin();
		LoadPlayArea();
		if (string.IsNullOrWhiteSpace(PluginXamlCode))
		{
			NewPlugin();
		}
	}

	private void UpdateLivePreview()
	{
		if (string.IsNullOrWhiteSpace(PluginXamlCode))
		{
			PluginPreview = null;
			return;
		}
		try
		{
			object obj = XamlReader.Parse(PluginXamlCode);
			if (obj is Window window)
			{
				PluginPreview = new UserControl
				{
					Content = window.Content
				};
			}
			else if (obj is FrameworkElement content)
			{
				PluginPreview = new UserControl
				{
					Content = content
				};
			}
			else
			{
				PluginPreview = null;
			}
		}
		catch
		{
			PluginPreview = null;
		}
	}

	private void AutoFixPluginCode()
	{
		if (!string.IsNullOrWhiteSpace(PluginCsCode))
		{
			if (!PluginCsCode.Contains("using System;"))
			{
				PluginCsCode = "using System;\n" + PluginCsCode;
			}
			if (!PluginCsCode.Contains("using System.Windows;"))
			{
				PluginCsCode = "using System.Windows;\n" + PluginCsCode;
			}
		}
	}

	private void SavePlayArea()
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(PluginSessionPath));
			string contents = JsonSerializer.Serialize(new
			{
				Plugins = LoadedPlugins.Select((PluginModel p) => new { p.Name, p.Author, p.Description, p.PluginXaml }).ToList(),
				SelectedPlugin = SelectedPlugin?.Name
			}, new JsonSerializerOptions
			{
				WriteIndented = true
			});
			File.WriteAllText(PluginSessionPath, contents);
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Failed to save play area: " + ex.Message);
		}
	}

	private void LoadPlayArea()
	{
		try
		{
			if (!File.Exists(PluginSessionPath))
			{
				return;
			}
			string json = File.ReadAllText(PluginSessionPath);
			PlayAreaSession session = JsonSerializer.Deserialize<PlayAreaSession>(json);
			if (session?.Plugins == null)
			{
				return;
			}
			LoadedPlugins.Clear();
			foreach (PluginModel plugin in session.Plugins)
			{
				LoadedPlugins.Add(new PluginModel
				{
					Name = plugin.Name,
					Author = plugin.Author,
					Description = plugin.Description,
					PluginXaml = plugin.PluginXaml
				});
			}
			if (!string.IsNullOrEmpty(session.SelectedPlugin))
			{
				SelectedPlugin = LoadedPlugins.FirstOrDefault((PluginModel p) => p.Name == session.SelectedPlugin);
				if (SelectedPlugin != null)
				{
					PluginXamlCode = SelectedPlugin.PluginXaml;
				}
			}
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Failed to load play area: " + ex.Message);
		}
	}

	private void ConvertXamlToCSharp()
	{
		if (string.IsNullOrWhiteSpace(PluginXamlCode))
		{
			return;
		}
		try
		{
			string value = "GeneratedPlugin";
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("using System;");
			stringBuilder.AppendLine("using System.Collections.Generic;");
			stringBuilder.AppendLine("using System.Windows;");
			stringBuilder.AppendLine("using System.Windows.Controls;");
			stringBuilder.AppendLine("using System.Windows.Markup;");
			stringBuilder.AppendLine("using System.Windows.Media;");
			stringBuilder.AppendLine();
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder2);
			handler.AppendLiteral("public class ");
			handler.AppendFormatted(value);
			handler.AppendLiteral(" : Window");
			stringBuilder3.AppendLine(ref handler);
			stringBuilder.AppendLine("{");
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
			handler.AppendLiteral("    public ");
			handler.AppendFormatted(value);
			handler.AppendLiteral("()");
			stringBuilder4.AppendLine(ref handler);
			stringBuilder.AppendLine("    {");
			stringBuilder.AppendLine("        InitializeComponent();");
			stringBuilder.AppendLine("    }");
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("    private void InitializeComponent()");
			stringBuilder.AppendLine("    {");
			stringBuilder.AppendLine("        var xaml = @\"" + PluginXamlCode.Replace("\"", "\"\"") + "\";");
			stringBuilder.AppendLine("        var parsed = (Window)XamlReader.Parse(xaml);");
			stringBuilder.AppendLine("        this.Content = parsed.Content;");
			stringBuilder.AppendLine("        this.Title = parsed.Title;");
			stringBuilder.AppendLine("        this.Width = parsed.Width;");
			stringBuilder.AppendLine("        this.Height = parsed.Height;");
			stringBuilder.AppendLine("        this.Loaded += (s, e) => AttachButtonHandlers(this);");
			stringBuilder.AppendLine("    }");
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("    private void AttachButtonHandlers(DependencyObject root)");
			stringBuilder.AppendLine("    {");
			stringBuilder.AppendLine("        foreach (var btn in FindVisualChildren<Button>(root))");
			stringBuilder.AppendLine("        {");
			stringBuilder.AppendLine("            btn.Click -= Button_Click;");
			stringBuilder.AppendLine("            btn.Click += Button_Click;");
			stringBuilder.AppendLine("        }");
			stringBuilder.AppendLine("    }");
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("    private void Button_Click(object sender, RoutedEventArgs e)");
			stringBuilder.AppendLine("    {");
			stringBuilder.AppendLine("        if (sender is Button b)");
			stringBuilder.AppendLine("            MessageBox.Show($\"{b.Content} clicked!\", \"Plugin\", MessageBoxButton.OK);");
			stringBuilder.AppendLine("    }");
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject");
			stringBuilder.AppendLine("    {");
			stringBuilder.AppendLine("        if (parent == null) yield break;");
			stringBuilder.AppendLine("        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)");
			stringBuilder.AppendLine("        {");
			stringBuilder.AppendLine("            var child = VisualTreeHelper.GetChild(parent, i);");
			stringBuilder.AppendLine("            if (child is T t) yield return t;");
			stringBuilder.AppendLine("            foreach (var sub in FindVisualChildren<T>(child)) yield return sub;");
			stringBuilder.AppendLine("        }");
			stringBuilder.AppendLine("    }");
			stringBuilder.AppendLine("}");
			PluginCsCode = stringBuilder.ToString();
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Error generating C#: " + ex.Message);
		}
	}

	private void CompileAndLoadPlugin()
	{
		try
		{
			Assembly assembly = CompileCSharp(PluginCsCode);
			if (!(assembly == null))
			{
				Type type = assembly.GetTypes().FirstOrDefault((Type t) => typeof(Window).IsAssignableFrom(t));
				if (type == null)
				{
					Frontend.ShowMessageBox("No Window-derived plugin class found.");
					return;
				}
				if (!(Activator.CreateInstance(type) is Window instance))
				{
					Frontend.ShowMessageBox("Failed to create plugin instance.");
					return;
				}
				PluginModel pluginModel = new PluginModel
				{
					Name = (string.IsNullOrWhiteSpace(NewPluginName) ? "New Plugin" : NewPluginName),
					Instance = instance,
					PluginXaml = PluginXamlCode
				};
				LoadedPlugins.Add(pluginModel);
				SelectedPlugin = pluginModel;
			}
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Error loading plugin: " + ex.Message);
		}
	}

	private Assembly CompileCSharp(string code)
	{
		try
		{
			SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(code);
			CSharpCompilation cSharpCompilation = CSharpCompilation.Create(Path.GetRandomFileName(), references: from a in AppDomain.CurrentDomain.GetAssemblies()
				where !a.IsDynamic && !string.IsNullOrEmpty(a.Location)
				select MetadataReference.CreateFromFile(a.Location), syntaxTrees: new SyntaxTree[1] { syntaxTree }, options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
			using MemoryStream memoryStream = new MemoryStream();
			EmitResult emitResult = cSharpCompilation.Emit(memoryStream);
			if (!emitResult.Success)
			{
				string text = string.Join("\n", emitResult.Diagnostics.Where((Diagnostic d) => d.Severity == DiagnosticSeverity.Error));
				Frontend.ShowMessageBox("Compilation failed:\n" + text);
				return null;
			}
			memoryStream.Seek(0L, SeekOrigin.Begin);
			return Assembly.Load(memoryStream.ToArray());
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Compilation exception: " + ex.Message);
			return null;
		}
	}

	private void SavePlugin()
	{
		try
		{
			AutoSavePlugin();
			Frontend.ShowMessageBox("Plugin saved successfully!");
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Save failed: " + ex.Message);
		}
	}

	private void AutoSavePlugin()
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(AutoSavePath));
			using FileStream baseOutputStream = File.Create(AutoSavePath);
			using ZipOutputStream zipOutputStream = new ZipOutputStream(baseOutputStream);
			byte[] bytes = Encoding.UTF8.GetBytes(PluginXamlCode ?? "");
			byte[] bytes2 = Encoding.UTF8.GetBytes(PluginCsCode ?? "");
			zipOutputStream.PutNextEntry(new ZipEntry("Plugin.xaml"));
			zipOutputStream.Write(bytes, 0, bytes.Length);
			zipOutputStream.PutNextEntry(new ZipEntry("Plugin.cs"));
			zipOutputStream.Write(bytes2, 0, bytes2.Length);
			zipOutputStream.Finish();
			SavePlayArea();
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Auto-save failed: " + ex.Message);
		}
	}

	private void AutoLoadPlugin()
	{
		try
		{
			if (!File.Exists(AutoSavePath))
			{
				return;
			}
			using FileStream baseInputStream = File.OpenRead(AutoSavePath);
			using ZipInputStream zipInputStream = new ZipInputStream(baseInputStream);
			string text = null;
			string text2 = null;
			ZipEntry nextEntry;
			while ((nextEntry = zipInputStream.GetNextEntry()) != null)
			{
				using MemoryStream memoryStream = new MemoryStream();
				zipInputStream.CopyTo(memoryStream);
				string text3 = Encoding.UTF8.GetString(memoryStream.ToArray());
				if (nextEntry.Name.EndsWith(".xaml"))
				{
					text = text3;
				}
				else if (nextEntry.Name.EndsWith(".cs"))
				{
					text2 = text3;
				}
			}
			if (!string.IsNullOrEmpty(text))
			{
				PluginXamlCode = text;
			}
			if (!string.IsNullOrEmpty(text2))
			{
				PluginCsCode = text2;
			}
		}
		catch (Exception ex)
		{
			Frontend.ShowMessageBox("Auto-load failed: " + ex.Message);
		}
	}

	private void NewPlugin()
	{
		_suppressCodeSync = false;
		NewPluginName = $"NewPlugin_{DateTime.Now:MMddHHmm}";
		PluginXamlCode = "\r\n<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"\r\n        xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"\r\n        Title=\"New Plugin\" Width=\"300\" Height=\"200\">\r\n    <StackPanel VerticalAlignment=\"Center\" HorizontalAlignment=\"Center\">\r\n        <TextBlock Text=\"Hello, World!\" FontSize=\"16\" HorizontalAlignment=\"Center\"/>\r\n        <Button Content=\"Click Me!\" Margin=\"5\"/>\r\n    </StackPanel>\r\n</Window>";
		ConvertXamlToCSharp();
		UpdateLivePreview();
		AutoSavePlugin();
		SavePlayArea();
		Frontend.ShowMessageBox("New plugin template created!");
	}

	private void LoadPublicPlugin()
	{
		if (SelectedPublicPlugin != null)
		{
			LoadedPlugins.Add(new PluginModel
			{
				Name = SelectedPublicPlugin.Name,
				Author = SelectedPublicPlugin.Author,
				Description = SelectedPublicPlugin.Description
			});
		}
	}

	private void RefreshPublicPlugins()
	{
		Frontend.ShowMessageBox("Public plugin list refreshed!");
	}

	private void RunSelectedPlugin()
	{
		SelectedPlugin?.Run();
	}

	private bool CanRunPlugin()
	{
		return SelectedPlugin != null;
	}

	private void AddPluginByName()
	{
		if (string.IsNullOrWhiteSpace(NewPluginName))
		{
			Frontend.ShowMessageBox("Please enter a plugin name.");
			return;
		}
		PluginModel pluginModel = new PluginModel
		{
			Name = NewPluginName
		};
		LoadedPlugins.Add(pluginModel);
		SelectedPlugin = pluginModel;
		NewPluginName = string.Empty;
		SavePlayArea();
	}

	private bool CanAddPlugin()
	{
		return !string.IsNullOrWhiteSpace(NewPluginName);
	}
}
