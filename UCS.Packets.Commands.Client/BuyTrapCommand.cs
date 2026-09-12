using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class BuyTrapCommand : Command
{
	internal int CommandEndValue;

	internal int TrapID;

	internal int X;

	internal int Y;

	public BuyTrapCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		X = Reader.ReadInt32();
		Y = Reader.ReadInt32();
		TrapID = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		JObject jsonObject = Device.Player.homeBaseManager.jsonObject;
		JObject item = new JObject
		{
			{ "data", TrapID },
			{ "lvl", 0 },
			{ "x", X },
			{ "y", Y }
		};
		JArray jArray = (JArray)jsonObject["traps"];
		jArray.Add(item);
		Logger.WriteDebug($"X -> {X}");
		Logger.WriteDebug($"Y -> {Y}");
		Logger.WriteDebug($"ID -> {TrapID}");
		Logger.WriteDebug($"CommandEndValue -> {CommandEndValue}");
	}
}
