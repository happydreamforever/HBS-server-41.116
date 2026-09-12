using System;
using System.Net;
using Newtonsoft.Json.Linq;

namespace UCS.Core.Web;

internal class VersionChecker
{
	public static string GetVersionString()
	{
		try
		{
			string json = new WebClient().DownloadString(new Uri("https://clashoflights.xyz/UCS/version.json"));
			JObject jObject = JObject.Parse(json);
			return (string)jObject["version"];
		}
		catch (Exception)
		{
			return "Error";
		}
	}

	public static string LatestBBVersion()
	{
		try
		{
			return (string)JObject.Parse(new WebClient().DownloadString("http://carreto.pt/tools/android-store-version/?package=com.supercell.boombeach"))["version"];
		}
		catch (Exception)
		{
			return "Couldn't get last BB Version.";
		}
	}
}
