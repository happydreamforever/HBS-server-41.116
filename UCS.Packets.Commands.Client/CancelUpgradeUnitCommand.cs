using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class CancelUpgradeUnitCommand : Command
{
	internal int BuildingIndex;

	internal int CommandEndValue;

	public CancelUpgradeUnitCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		BuildingIndex = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"BuildingIndex -> {BuildingIndex}");
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");

		JObject homeJson = Device.Player.homeBaseManager.jsonObject;
		JArray buildings = (JArray)homeJson["buildings"];

		if (BuildingIndex < 0 || BuildingIndex >= buildings.Count)
		{
			Logger.WriteWarning($"CancelUpgradeUnitCommand: BuildingIndex={BuildingIndex} out of range.");
			return;
		}

		JObject armory = (JObject)buildings[BuildingIndex];
		if (armory["unit_upg"] == null)
		{
			Logger.WriteWarning($"CancelUpgradeUnitCommand: No unit_upg found on building at index {BuildingIndex}.");
			return;
		}

		armory.Remove("unit_upg");
		Logger.WriteDebug($"CancelUpgradeUnitCommand: Cancelled upgrade on building at index {BuildingIndex}.");

		Device.Player.homeBaseManager.ProcessAndSave();
	}
}
