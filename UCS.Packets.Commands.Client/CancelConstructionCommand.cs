using System;
using Newtonsoft.Json.Linq;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal class CancelConstructionCommand : Command
{
	internal int ObjectIndex;

	internal int CommandEndValue;

	public CancelConstructionCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		ObjectIndex = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		JObject jsonObject = Device.Player.homeBaseManager.jsonObject;
		int num = ObjectIndex - 500000000;
		int num2 = jsonObject["buildings"][num]["data"].Value<int>();
		if (num2 == 1000017)
		{
			new ServerErrorMessage(Device, 403).Send();
		}
		Console.WriteLine($"ObjectIndex -> {ObjectIndex}");
		Console.WriteLine($"CommandEndValue -> {CommandEndValue}");
	}
}
