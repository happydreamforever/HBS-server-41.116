using System;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class DebugCommand : Command
{
	internal byte[] data;

	internal string hexString;

	public DebugCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		data = Reader.ReadBytes();
		string text = BitConverter.ToString(data);
		hexString = text.Replace("-", "");
	}

	internal override void Process()
	{
		Console.WriteLine("Data: " + hexString);
	}
}
