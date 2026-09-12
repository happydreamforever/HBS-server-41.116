using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace UCS.Helpers;

public class ConfigurationManager
{
	public static Dictionary<string, string> AppSettings;

	public static void Initialize()
	{
		string[] array = File.ReadAllLines("Config/server.properties");
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		string[] array2 = array;
		foreach (string text in array2)
		{
			if (!text.StartsWith("#") && new Regex("\\S").Match(text).Success)
			{
				if (!text.Contains("="))
				{
					Console.WriteLine("Reading server.properties failed!");
					Thread.Sleep(5000);
					Environment.Exit(0);
				}
				string text2 = text.Split('=')[0];
				string text3 = text;
				int num = text2.Length + 1;
				string value = text3.Substring(num, text3.Length - num);
				dictionary.Add(text2, value);
			}
		}
		AppSettings = dictionary;
		Console.WriteLine($"{dictionary.Count} server properties loaded!");
	}
}
