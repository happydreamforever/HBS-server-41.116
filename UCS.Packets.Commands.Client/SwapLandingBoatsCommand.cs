using Newtonsoft.Json.Linq;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class SwapLandingBoatsCommand : Command
{
	internal int BuildingIndexA;

	internal int BuildingIndexB;

	internal int CommandEndValue;

	public SwapLandingBoatsCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		BuildingIndexA = Reader.ReadInt32();
		BuildingIndexB = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		JObject jsonObject = Device.Player.homeBaseManager.jsonObject;
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		int num6 = 0;
		int num7 = 0;
		int num8 = 0;
		if (BuildingIndexA >= 500000000 && BuildingIndexA < 501000000)
		{
			num = BuildingIndexA - 500000000;
			num5 = BuildingIndexB - 500000000;
			num2 = (int)jsonObject["buildings"][num]["x"];
			num3 = (int)jsonObject["buildings"][num]["y"];
			num4 = (int)jsonObject["buildings"][num]["boat_index"];
			num6 = (int)jsonObject["buildings"][num5]["x"];
			num7 = (int)jsonObject["buildings"][num5]["y"];
			num8 = (int)jsonObject["buildings"][num5]["boat_index"];
			jsonObject["buildings"][num]["x"] = num6;
			jsonObject["buildings"][num]["y"] = num7;
			jsonObject["buildings"][num]["boat_index"] = num8;
			jsonObject["buildings"][num5]["x"] = num2;
			jsonObject["buildings"][num5]["y"] = num3;
			jsonObject["buildings"][num5]["boat_index"] = num4;
		}
	}
}
