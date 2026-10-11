using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class LoadLayoutCommand : Command
{
	internal int CommandEndValue;

	internal int LayoutIndex;

	public LoadLayoutCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		LayoutIndex = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"LayoutIndex -> {LayoutIndex}");
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");

		if (LayoutIndex < 0 || LayoutIndex > 5 || Device.Player?.homeBaseManager == null)
		{
			return;
		}

		// The client applied the slot's positions locally
		// (LogicLoadLayoutCommand::calculatePositions -> setObjectPosition);
		// mirror it into the home JSON so the server keeps seeing the base the
		// player is actually on, and remember the active slot so a later
		// MoveBuildingCommand can update the saved positions (see there).
		// Buildings, traps and decos all carry slot positions; obstacles and
		// resource ships never do.
		JObject home = Device.Player.homeBaseManager.jsonObject;
		string xKey = "l" + LayoutIndex + "x";
		string yKey = "l" + LayoutIndex + "y";
		foreach (string section in new[] { "buildings", "traps", "decos" })
		{
			if (home[section] is not JArray items)
			{
				continue;
			}
			foreach (JObject item in items)
			{
				if (item[xKey] != null && item[yKey] != null)
				{
					item["x"] = item.Value<int>(xKey);
					item["y"] = item.Value<int>(yKey);
				}
			}
		}
		home["hbActiveLayout"] = LayoutIndex;
		Device.Player.homeBaseManager.SaveHomeBase();
	}
}
