using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading.Tasks;

namespace Voidstrap;

public class DarkTexturesInstaller
{
	private static readonly string DownloadUrl = "https://cocajola.com/wp-content/uploads/2024/09/dark-textures-rivals.zip";

	public static async Task DownloadAndExtractAsync()
	{
		string modsPath = Path.Combine(Paths.Mods, "PlatformContent", "pc", "textures");
		Directory.CreateDirectory(modsPath);
		string tempZip = Path.Combine(Path.GetTempPath(), "dark-textures-rivals.zip");
		using (HttpClient client = new HttpClient())
		{
			await File.WriteAllBytesAsync(tempZip, await client.GetByteArrayAsync(DownloadUrl));
		}
		string text = Path.Combine(Path.GetTempPath(), "dark-textures-temp");
		if (Directory.Exists(text))
		{
			Directory.Delete(text, recursive: true);
		}
		ZipFile.ExtractToDirectory(tempZip, text);
		string path = Directory.GetDirectories(text)[0];
		string[] directories = Directory.GetDirectories(path);
		foreach (string text2 in directories)
		{
			string text3 = Path.Combine(modsPath, Path.GetFileName(text2));
			if (Directory.Exists(text3))
			{
				string[] directories2 = Directory.GetDirectories(text2, "*", SearchOption.AllDirectories);
				foreach (string path2 in directories2)
				{
					string relativePath = Path.GetRelativePath(text2, path2);
					Directory.CreateDirectory(Path.Combine(text3, relativePath));
				}
				directories2 = Directory.GetFiles(text2, "*.*", SearchOption.AllDirectories);
				foreach (string text4 in directories2)
				{
					string relativePath2 = Path.GetRelativePath(text2, text4);
					string destFileName = Path.Combine(text3, relativePath2);
					File.Copy(text4, destFileName, overwrite: true);
				}
			}
			else
			{
				Directory.Move(text2, text3);
			}
		}
		directories = Directory.GetFiles(path);
		foreach (string text5 in directories)
		{
			string destFileName2 = Path.Combine(modsPath, Path.GetFileName(text5));
			File.Copy(text5, destFileName2, overwrite: true);
		}
		File.Delete(tempZip);
		Directory.Delete(text, recursive: true);
	}
}
