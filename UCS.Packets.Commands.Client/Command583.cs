using System;
using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class Command583 : Command
{
	internal byte[] RawData;

	public Command583(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		ExecuteSubTick = Reader.ReadInt32();
		long remaining = Reader.BaseStream.Length - Reader.BaseStream.Position;
		RawData = Reader.ReadBytes((int)remaining);
	}

	internal override void Process()
	{
		Logger.Write($"[Command583] tick={ExecuteSubTick} raw_hex={BitConverter.ToString(RawData).Replace("-", "")} len={RawData.Length}");
	}
}