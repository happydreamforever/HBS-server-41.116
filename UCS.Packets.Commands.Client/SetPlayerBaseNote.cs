using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class SetPlayerBaseNote : Command
{
	internal int UnknownInt;

	internal string Note;

	internal new int ExecuteSubTick;

	public SetPlayerBaseNote(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
		Identifier = 588;
	}

	internal override void Decode()
	{
		UnknownInt = Reader.ReadInt32();
		Note = Reader.ReadString();
		ExecuteSubTick = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"UnknownInt -> {UnknownInt}");
		Logger.WriteDebug("Note -> " + Note);
		Logger.WriteDebug($"ExecuteSubTick -> {ExecuteSubTick}");
	}
}
