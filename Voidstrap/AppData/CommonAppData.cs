using System.Collections.Generic;
using System.IO;
using Voidstrap.Models.Persistable;

namespace Voidstrap.AppData;

public abstract class CommonAppData
{
	private IReadOnlyDictionary<string, string> _commonMap { get; } = new Dictionary<string, string>
	{
		{ "Libraries.zip", "" },
		{ "redist.zip", "" },
		{ "shaders.zip", "shaders\\" },
		{ "ssl.zip", "ssl\\" },
		{ "WebView2.zip", "" },
		{ "WebView2RuntimeInstaller.zip", "WebView2RuntimeInstaller\\" },
		{ "content-avatar.zip", "content\\avatar\\" },
		{ "content-configs.zip", "content\\configs\\" },
		{ "content-fonts.zip", "content\\fonts\\" },
		{ "content-sky.zip", "content\\sky\\" },
		{ "content-sounds.zip", "content\\sounds\\" },
		{ "content-textures2.zip", "content\\textures\\" },
		{ "content-models.zip", "content\\models\\" },
		{ "content-textures3.zip", "PlatformContent\\pc\\textures\\" },
		{ "content-terrain.zip", "PlatformContent\\pc\\terrain\\" },
		{ "content-platform-fonts.zip", "PlatformContent\\pc\\fonts\\" },
		{ "content-platform-dictionaries.zip", "PlatformContent\\pc\\shared_compression_dictionaries\\" },
		{ "extracontent-luapackages.zip", "ExtraContent\\LuaPackages\\" },
		{ "extracontent-translations.zip", "ExtraContent\\translations\\" },
		{ "extracontent-models.zip", "ExtraContent\\models\\" },
		{ "extracontent-textures.zip", "ExtraContent\\textures\\" },
		{ "extracontent-places.zip", "ExtraContent\\places\\" }
	};

	public virtual string ExecutableName { get; }

	public string Directory => Path.Combine(Paths.Versions, string.IsNullOrEmpty(State.VersionGuid) ? "" : State.VersionGuid);

	public string ExecutablePath => Path.Combine(Directory, ExecutableName);

	public virtual AppState State { get; }

	public virtual IReadOnlyDictionary<string, string> PackageDirectoryMap { get; set; }

	public CommonAppData()
	{
		if (PackageDirectoryMap == null)
		{
			PackageDirectoryMap = _commonMap;
			return;
		}
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		foreach (KeyValuePair<string, string> item in _commonMap)
		{
			dictionary[item.Key] = item.Value;
		}
		foreach (KeyValuePair<string, string> item2 in PackageDirectoryMap)
		{
			dictionary[item2.Key] = item2.Value;
		}
		PackageDirectoryMap = dictionary;
	}
}
