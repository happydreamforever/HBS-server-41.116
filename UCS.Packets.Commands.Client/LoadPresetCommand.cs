using UCS.Helpers.Binary;
using UCS.Logic.Manager;

namespace UCS.Packets.Commands.Client;

internal class LoadPresetCommand : Command
{
	internal int CommandEndValue;

	internal int PresetIndex;

	internal bool IsInstant;

	public LoadPresetCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		PresetIndex = Reader.ReadInt32();
		IsInstant = Reader.ReadBoolean();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		// IsInstant only ever matters to the client's own UI (instant refill); the server
		// charges nothing for loading a loadout either way.
		LoadoutStore.LoadTroopPreset(Device.Player.homeBaseManager, Device.Player.Avatar,
			PresetIndex);
	}
}
