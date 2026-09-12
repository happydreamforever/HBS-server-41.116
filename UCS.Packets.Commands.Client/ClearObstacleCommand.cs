using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class ClearObstacleCommand : Command
{
	internal int value1;

	internal int value2;

	internal int ObjectIndex;

	internal byte value3;

	internal int value4;

	public ClearObstacleCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		value1 = Reader.ReadInt32();
		value2 = Reader.ReadInt32();
		ObjectIndex = Reader.ReadInt32();
		value3 = Reader.ReadByte();
		value4 = Reader.ReadInt32();
	}

	internal override void Process()
	{
		JObject jsonObject = Device.Player.homeBaseManager.jsonObject;
		JArray jArray = (JArray)jsonObject["obstacles"];
		jArray[ObjectIndex - 503000000]["hb_del"] = true;
		Logger.WriteDebug($"ObjectIndex -> {ObjectIndex}");
		Logger.WriteDebug($"value1 -> {value1}, value2 -> {value2}");
	}
}
