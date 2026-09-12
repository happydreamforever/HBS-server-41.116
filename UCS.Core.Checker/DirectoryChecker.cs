using System.Collections.Generic;
using System.IO;

namespace UCS.Core.Checker;

internal class DirectoryChecker
{
	public static List<string> badwords = new List<string>();

	public DirectoryChecker()
	{
		Directorys();
		Files();
		LoadFilter();
	}

	public static void LoadFilter()
	{
		if (File.Exists("filter.ucs"))
		{
			StreamReader streamReader = new StreamReader("filter.ucs");
			string text = "";
			while ((text = streamReader.ReadLine()) != null)
			{
				badwords.Add(text);
			}
		}
	}

	public static void Directorys()
	{
		string[] array = new string[6] { "Logs", "Patch", "Tools", "Library", "Gamefiles", "Gamefiles/update" };
		string[] array2 = array;
		foreach (string path in array2)
		{
			if (!Directory.Exists(path))
			{
				Directory.CreateDirectory(path);
			}
		}
	}

	public static void Files()
	{
	}
}
