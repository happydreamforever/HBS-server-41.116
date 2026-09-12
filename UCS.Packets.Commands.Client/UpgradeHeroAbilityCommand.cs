using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Logic.DataSlots;

namespace UCS.Packets.Commands.Client;

internal class UpgradeHeroAbilityCommand : Command
{
	internal int BuildingIndex;

	internal int CharacterID;

	internal int HeroAbilityID;

	internal int CommandEndValue;

	public UpgradeHeroAbilityCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		BuildingIndex = Reader.ReadInt32();
		CharacterID = Reader.ReadInt32();
		HeroAbilityID = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		int valueByGlobalID = Device.Player.Avatar.HeroAbilityLevel.GetValueByGlobalID(HeroAbilityID);
		if (valueByGlobalID == 0)
		{
			Device.Player.Avatar.HeroAbilityLevel.SetValueByGlobalID(HeroAbilityID, 2);
		}
		else
		{
			Device.Player.Avatar.HeroAbilityLevel.SetValueByGlobalID(HeroAbilityID, valueByGlobalID + 1);
		}
		Logger.WriteDebug($"BuildingIndex -> {BuildingIndex}");
		Logger.WriteDebug($"CharacterID -> {CharacterID}");
		Logger.WriteDebug($"HeroAbilityID -> {HeroAbilityID}");
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");
	}
}
