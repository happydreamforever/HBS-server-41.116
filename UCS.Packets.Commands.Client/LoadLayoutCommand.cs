using UCS.Helpers.Binary;
using UCS.Logic.Manager;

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
		LoadoutStore.LoadLayout(Device.Player.homeBaseManager, Device.Player.Avatar, LayoutIndex);
	}
}
