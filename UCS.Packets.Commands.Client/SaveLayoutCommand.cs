using UCS.Helpers.Binary;
using UCS.Logic.Manager;

namespace UCS.Packets.Commands.Client;

internal class SaveLayoutCommand : Command
{
	internal int CommandEndValue;

	internal int LayoutIndex;

	internal string LayoutName;

	public SaveLayoutCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		LayoutIndex = Reader.ReadInt32();
		LayoutName = Reader.ReadString();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		LoadoutStore.SaveLayout(Device.Player.homeBaseManager, LayoutIndex, LayoutName);
	}
}
