using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using Newtonsoft.Json.Linq;
using UCS.Files;

namespace UCS.Core;

internal class CSVManager
{
	internal static readonly Dictionary<int, string> Gamefiles = new Dictionary<int, string>();

	internal static Gamefiles Tables;

	public CSVManager()
	{
		try
		{
			Gamefiles.Add(1, "Gamefiles/csv/buildings.csv");
			Gamefiles.Add(2, "Gamefiles/csv/locales.csv");
			Gamefiles.Add(3, "Gamefiles/csv/resources.csv");
			Gamefiles.Add(4, "Gamefiles/csv/characters.csv");
			Gamefiles.Add(8, "Gamefiles/csv/obstacles.csv");
			Gamefiles.Add(11, "Gamefiles/csv/experience_levels.csv");
			Gamefiles.Add(12, "Gamefiles/csv/traps.csv");
			Gamefiles.Add(14, "Gamefiles/csv/globals.csv");
			Gamefiles.Add(17, "Gamefiles/csv/npcs.csv");
			Gamefiles.Add(18, "Gamefiles/csv/decos.csv");
			Gamefiles.Add(26, "Gamefiles/csv/spells.csv");
			Gamefiles.Add(27, "Gamefiles/csv/hints.csv");
			Gamefiles.Add(29, "Gamefiles/csv/artifacts.csv");
			Gamefiles.Add(30, "Gamefiles/csv/artifact_bonuses.csv");
			Gamefiles.Add(35, "Gamefiles/csv/resource_ships.csv");
			Gamefiles.Add(38, "Gamefiles/csv/regions.csv");
			Gamefiles.Add(54, "Gamefiles/csv/hero_abilities.csv");
			Tables = new Gamefiles();
			foreach (KeyValuePair<int, string> gamefile in Gamefiles)
			{
				Tables.Initialize(new Table(gamefile.Value), gamefile.Key);
				Console.WriteLine("successfully loaded " + gamefile.Value);
			}
			Logger.Say("CSV Tables  have been succesfully loaded. (" + Gamefiles.Count + ")");
		}
		catch (Exception ex)
		{
			Logger.Say();
			Logger.Error("Error loading Gamefiles. Looks like you have :");
			Logger.Error("     -> Edited the Files Wrong");
			Logger.Error("     -> Made mistakes by deleting values");
			Logger.Error("     -> Entered too High or Low value");
			Logger.Error("     -> Please check to these errors");
			Logger.Error(null);
			Logger.Error(ex.ToString());
			Console.ReadKey();
			Environment.Exit(0);
		}
	}

	public static void DownloadLatestCSVFiles()
	{
		try
		{
			string text = "http://df70a89d32075567ba62-1e50fe9ed7ef652688e6e5fff773074c.r40.cf1.rackcdn.com/" + ObjectManager.FingerPrint.sha + "/";
			bool flag;
			while (true)
			{
				Logger.Say("Do you want to download only CSV Files or all (Includes SC...)? Y = Yes, N = No.");
				Logger.Say("", write: true);
				string text2 = Console.ReadLine().ToUpper();
				if (text2 == "Y")
				{
					flag = true;
					break;
				}
				if (text2 == "N")
				{
					flag = false;
					break;
				}
			}
			WebClient webClient = new WebClient();
			string json = webClient.DownloadString(new Uri(text + "fingerprint.json"));
			JObject jObject = JObject.Parse(json);
			JArray jArray = (JArray)jObject["files"];
			foreach (JObject item in jArray)
			{
				string text3 = item["file"].ToObject<string>();
				string[] array = text3.Split('/');
				if (flag)
				{
					if (array[0] == "csv")
					{
						DownloadFile(text, text3, array[0], array[1], HasSubFolder: false, IsCSV: true);
					}
					else if (array[0] == "logic")
					{
						DownloadFile(text, text3, array[0], array[1], HasSubFolder: false, IsCSV: true);
					}
				}
				else if (array[0] != "sfx")
				{
					DownloadFile(text, text3, array[0], array[1]);
				}
			}
			Logger.Say("All Files has been succesfully downloaded!");
		}
		catch (Exception)
		{
			Logger.WriteDebug("jfoshiuwhfbjdsnkihfjsadkjghjgkow~!!");
		}
	}

	public static void DownloadFile(string _Link, string _Sublink, string _Folder, string _FileName, bool HasSubFolder = false, bool IsCSV = false)
	{
		try
		{
			string uriString = _Link + _Sublink;
			if (!Directory.Exists("Gamefiles/update/" + _Folder))
			{
				Directory.CreateDirectory("Gamefiles/update/" + _Folder);
			}
			if (!HasSubFolder)
			{
				WebClient webClient = new WebClient();
				Logger.Say("Downloading '" + _FileName + "'... ", write: true);
				webClient.DownloadFile(new Uri(uriString), "Gamefiles/update/" + _Folder + "/" + _FileName);
				Console.ForegroundColor = ConsoleColor.Blue;
				Console.WriteLine("DONE");
				Console.ResetColor();
			}
		}
		catch (Exception value)
		{
			Console.WriteLine(value);
		}
	}
}
