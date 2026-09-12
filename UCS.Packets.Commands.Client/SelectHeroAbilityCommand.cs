using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Logic.DataSlots;

namespace UCS.Packets.Commands.Client;

internal class SelectHeroAbilityCommand : Command
{
	internal int UnknownValue;

	internal int CharacterID;

	internal int HeroAbilityID;

	public SelectHeroAbilityCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		UnknownValue = Reader.ReadInt32();
		CharacterID = Reader.ReadInt32();
		HeroAbilityID = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Device.Player.Avatar.Commodity_SelectedHero = CharacterID;
		Device.Player.Avatar.HeroSelectedAbilities.SetValueByGlobalID(CharacterID, HeroAbilityID);
		Logger.WriteDebug($"UnknownValue -> {UnknownValue}");
		Logger.WriteDebug($"CharacterID -> {CharacterID}");
		Logger.WriteDebug($"HeroAbilityID -> {HeroAbilityID}");
	}
}
