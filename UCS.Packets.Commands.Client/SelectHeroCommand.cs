using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class SelectHeroCommand : Command
{
	internal new int ExecuteSubTick;

	internal int CharacterID;

	public SelectHeroCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		ExecuteSubTick = Reader.ReadInt32();
		CharacterID = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Device.Player.Avatar.Commodity_SelectedHero = CharacterID;
		Logger.WriteDebug($"ExecuteSubTick -> {ExecuteSubTick}");
		Logger.WriteDebug($"CharacterID -> {CharacterID}");
	}
}
