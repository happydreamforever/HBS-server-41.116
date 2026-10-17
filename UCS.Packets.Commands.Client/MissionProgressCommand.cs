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
		// Note: for megabase attacks this command arrives at battle START (the
		// 586/596/585/595 intro cluster), before NpcDataMessage even arms the
		// battle — it is not a win signal. The reward print lives in
		// GoHomeMessage's battle settle instead.
	}
}
