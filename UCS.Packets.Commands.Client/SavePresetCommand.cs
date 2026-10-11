using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Logic.Manager;

namespace UCS.Packets.Commands.Client;

internal class SavePresetCommand : Command
{
	internal int CommandEndValue;

	internal int PresetIndex;

	internal string PresetName;

	public SavePresetCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		PresetIndex = Reader.ReadInt32();
		PresetName = Reader.ReadString();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		LoadoutStore.SaveTroopPreset(Device.Player.homeBaseManager, Device.Player.Avatar,
			PresetIndex, PresetName);
	}
}
