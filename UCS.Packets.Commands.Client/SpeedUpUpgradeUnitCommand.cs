using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files.CSV_Logic;
using UCS.Helpers.Binary;
using UCS.Logic.DataSlots;

namespace UCS.Packets.Commands.Client;

internal class SpeedUpUpgradeUnitCommand : Command
{
	internal byte UnknownByte;

	internal int BuildingIndex;

	internal int CommandEndValue;

	public SpeedUpUpgradeUnitCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		UnknownByte = Reader.ReadByte();
		BuildingIndex = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"UnknownByte -> {UnknownByte}");
		Logger.WriteDebug($"BuildingIndex -> {BuildingIndex}");
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");

		JObject homeJson = Device.Player.homeBaseManager.jsonObject;
		JArray buildings = (JArray)homeJson["buildings"];

		if (BuildingIndex < 0 || BuildingIndex >= buildings.Count)
		{
			Logger.WriteWarning($"SpeedUpUpgradeUnitCommand: BuildingIndex={BuildingIndex} out of range.");
			return;
		}

		JObject armory = (JObject)buildings[BuildingIndex];
		JToken unitUpgToken = armory["unit_upg"];
		if (unitUpgToken == null)
		{
			Logger.WriteWarning($"SpeedUpUpgradeUnitCommand: No unit_upg found on building at index {BuildingIndex}.");
			return;
		}

		JObject unitUpg = (JObject)unitUpgToken;
		int upgradeGlobalID = unitUpg.Value<int>("id");
		int globalType = upgradeGlobalID / 1000000;

		armory.Remove("unit_upg");

		switch (globalType)
		{
		case 4:
		case 3:
		{
			int currentLevel = Device.Player.Avatar.CharacterLevel.GetValueByGlobalID(upgradeGlobalID);
			Device.Player.Avatar.CharacterLevel.SetValueByGlobalID(upgradeGlobalID, currentLevel + 1);
			int xp = GetXpGain(((Characters)CSVManager.Tables.GetWithGlobalID(upgradeGlobalID)).XpGain, currentLevel);
			Device.Player.Avatar.AvatarExp += xp;
			break;
		}
		case 26:
		case 25:
		{
			int currentLevel = Device.Player.Avatar.SpellLevel.GetValueByGlobalID(upgradeGlobalID);
			Device.Player.Avatar.SpellLevel.SetValueByGlobalID(upgradeGlobalID, currentLevel + 1);
			int xp = GetXpGain(((Spells)CSVManager.Tables.GetWithGlobalID(upgradeGlobalID)).XpGain, currentLevel);
			Device.Player.Avatar.AvatarExp += xp;
			break;
		}
		case 12:
		case 11:
		{
			int currentLevel = Device.Player.Avatar.TrapLevel.GetValueByGlobalID(upgradeGlobalID);
			Device.Player.Avatar.TrapLevel.SetValueByGlobalID(upgradeGlobalID, currentLevel + 1);
			int xp = GetXpGain(((Traps)CSVManager.Tables.GetWithGlobalID(upgradeGlobalID)).XpGain, currentLevel);
			Device.Player.Avatar.AvatarExp += xp;
			break;
		}
		default:
			Logger.WriteWarning($"SpeedUpUpgradeUnitCommand: Unsupported globalType={globalType}, id={upgradeGlobalID}");
			break;
		}

		Logger.WriteDebug($"SpeedUpUpgradeUnitCommand: Completed upgrade id={upgradeGlobalID}, type={globalType}");

		Device.Player.homeBaseManager.ProcessAndSave();
	}

	private static int GetXpGain(int[] xpGain, int currentLevel)
	{
		if (xpGain == null || xpGain.Length == 0 || currentLevel < 0)
		{
			return 0;
		}
		if (currentLevel >= xpGain.Length)
		{
			return xpGain[xpGain.Length - 1];
		}
		return xpGain[currentLevel];
	}
}
