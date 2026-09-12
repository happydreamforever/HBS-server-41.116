using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class MissionProgressCommand : Command
{
	internal int MissionID;

	internal int CommandEndValue;

	public MissionProgressCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		MissionID = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"MissionID -> {MissionID}");
		Console.WriteLine($"CommandEndValue -> {CommandEndValue}");
	}
}
