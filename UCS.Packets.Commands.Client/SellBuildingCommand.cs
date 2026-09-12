using System;
using Newtonsoft.Json.Linq;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class SellBuildingCommand : Command
{
	internal int ObjectIndex;

	internal int CommandEndValue;

	public SellBuildingCommand(Reader Reader, Device Device, int ID)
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
		JArray jArray = (JArray)jsonObject["buildings"];
		jArray[ObjectIndex - 500000000]["hb_del"] = true;
		Console.WriteLine($"ObjectIndex -> {ObjectIndex}");
		Console.WriteLine($"CommandEndValue -> {CommandEndValue}");
	}
}
