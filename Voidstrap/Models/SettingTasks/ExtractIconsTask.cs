using System.IO;
using System.Linq;
using System.Reflection;
using Voidstrap.Models.SettingTasks.Base;
using Voidstrap.Resources;
using Voidstrap.Utility;

namespace Voidstrap.Models.SettingTasks;

public class ExtractIconsTask : BoolBaseTask
{
	private static readonly string[] AllowedIconNames = new string[8] { "Icon2008.ico", "Icon2011.ico", "Icon2017.ico", "Icon2019.ico", "Icon2022.ico", "IconVoidstrap.ico", "IconEarly2015.ico", "IconLate2015.ico" };

	private string _path => Path.Combine(Paths.Base, Strings.Paths_Icons);

	public ExtractIconsTask()
		: base("ExtractIcons")
	{
		OriginalState = Directory.Exists(_path);
	}

	public override void Execute()
	{
		if (!Directory.Exists(_path))
		{
			Directory.CreateDirectory(_path);
			Assembly executingAssembly = Assembly.GetExecutingAssembly();
			string[] manifestResourceNames = executingAssembly.GetManifestResourceNames();
			string[] allowedIconNames = AllowedIconNames;
			foreach (string text in allowedIconNames)
			{
				string text2 = "Voidstrap.Resources." + text;
				if (!manifestResourceNames.Contains(text2))
				{
					continue;
				}
				using Stream stream = executingAssembly.GetManifestResourceStream(text2);
				using MemoryStream memoryStream = new MemoryStream();
				stream.CopyTo(memoryStream);
				string text3 = Path.Combine(_path, text);
				Filesystem.AssertReadOnly(text3);
				File.WriteAllBytes(text3, memoryStream.ToArray());
			}
		}
		else if (Directory.Exists(_path))
		{
			NewState = Directory.Exists(_path);
		}
		OriginalState = NewState;
	}
}
