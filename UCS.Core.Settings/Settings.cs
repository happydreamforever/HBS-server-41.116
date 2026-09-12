using UCS.Helpers;

namespace UCS.Core.Settings;

internal class Settings
{
	internal static int MaintenanceTimeLeft;

	internal static bool UsePatch;

	internal static string UpdateURL;

	internal static string PatchURL;

	internal static string ClientVersion;

	public Settings()
	{
		MaintenanceTimeLeft = Utils.ParseConfigInt("MaintenanceTimeLeft");
		UpdateURL = Utils.ParseConfigString("UpdateUrl");
		ClientVersion = Utils.ParseConfigString("ClientVersion");
		UsePatch = Utils.ParseConfigBoolean("useCustomPatch");
		PatchURL = Utils.ParseConfigString("PatchURL");
		Logger.Say("Config File has been loaded.");
	}
}
