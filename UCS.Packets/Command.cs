using System.Collections.Generic;
using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets;

internal class Command
{
	public const int MaxEmbeddedDepth = 10;

	internal List<byte> Data;

	internal int Depth;

	internal Device Device;

	internal int Identifier;

	internal Reader Reader;

	internal int ExecuteSubTick;

	internal Command(Device Device)
	{
		this.Device = Device;
		Data = new List<byte>();
	}

	internal Command(Reader Reader, Device Device, int Identifier)
	{
		this.Identifier = Identifier;
		this.Device = Device;
		this.Reader = Reader;
	}

	internal virtual void Decode()
	{
		ExecuteSubTick = Reader.ReadInt32();
	}

	internal virtual void Encode()
	{
		Data.AddInt(ExecuteSubTick);
	}

	internal virtual void Process()
	{
	}
}
