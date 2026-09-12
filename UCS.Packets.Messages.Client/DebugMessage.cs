using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Messages.Client;

internal class DebugMessage : Message
{
	internal string Name;

	internal byte[] data;

	internal string hexString;

	public DebugMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		data = Reader.ReadBytes(999999);
		string text = BitConverter.ToString(data);
		hexString = text.Replace("-", "");
	}

	internal override void Process()
	{
		Console.WriteLine("Data: " + hexString);
	}
}
