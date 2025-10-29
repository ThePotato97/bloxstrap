using System.IO;
using System.Linq;

namespace Voidstrap.Models.Entities;

public class ModPresetFileData
{
	public string FilePath { get; private set; }

	public string FullFilePath => Path.Combine(Paths.Mods, FilePath);

	public FileStream FileStream => File.OpenRead(FullFilePath);

	public string ResourceIdentifier { get; private set; }

	public Stream ResourceStream => Resource.GetStream(ResourceIdentifier);

	public byte[] ResourceHash { get; private set; }

	public ModPresetFileData(string contentPath, string resource)
	{
		FilePath = contentPath;
		ResourceIdentifier = resource;
		using Stream inputStream = ResourceStream;
		ResourceHash = App.MD5Provider.ComputeHash(inputStream);
	}

	public bool HashMatches()
	{
		if (!File.Exists(FullFilePath))
		{
			return false;
		}
		using FileStream inputStream = FileStream;
		return App.MD5Provider.ComputeHash(inputStream).SequenceEqual(ResourceHash);
	}
}
