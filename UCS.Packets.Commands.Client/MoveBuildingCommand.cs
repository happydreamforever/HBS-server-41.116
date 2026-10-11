using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Core.Network;
using UCS.Files.CSV_Logic;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal class MoveBuildingCommand : Command
{
	internal int BuildingID;

	internal int X;

	internal int Y;

	internal int CommandEndValue;

	public MoveBuildingCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		X = Reader.ReadInt32();
		Y = Reader.ReadInt32();
		BuildingID = Reader.ReadInt32();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		JObject jsonObject = Device.Player.homeBaseManager.jsonObject;
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		if (BuildingID >= 500000000 && BuildingID < 501000000)
		{
			num = BuildingID - 500000000;
			num2 = (int)jsonObject["buildings"][num]["x"];
			num3 = (int)jsonObject["buildings"][num]["y"];
			num4 = (int)jsonObject["buildings"][num]["data"];
			int num5 = (int)jsonObject["buildings"][num]["lvl"];
			int num6 = ((Buildings)CSVManager.Tables.GetWithGlobalID(num4)).Width[num5];
			int num7 = ((Buildings)CSVManager.Tables.GetWithGlobalID(num4)).Height[num5];
			if (X == 15 && Y == 5 && num4 == 1000000)
			{
				jsonObject["buildings"][num]["lvl"] = 0;
				new ServerErrorMessage(Device, 200).Send();
				return;
			}
			if (X == 15 && Y == 5)
			{
				JArray jArray = (JArray)jsonObject["buildings"];
				jArray.RemoveAt(num);
				new ServerErrorMessage(Device, 200).Send();
				return;
			}
			if (X == 14 && Y == 6)
			{
				jsonObject["buildings"][num]["lvl"] = 0;
				new ServerErrorMessage(Device, 200).Send();
				return;
			}
			foreach (JToken item in (IEnumerable<JToken>)jsonObject["buildings"])
			{
				if ((int)item["x"] == X && (int)item["y"] == Y)
				{
					item["x"] = num2;
					item["y"] = num3;
					SyncSavedLayoutPosition(jsonObject, item, num2, num3);
				}
			}
			jsonObject["buildings"][num]["x"] = X;
			jsonObject["buildings"][num]["y"] = Y;
			SyncSavedLayoutPosition(jsonObject, jsonObject["buildings"][num], X, Y);
		}
		else if (BuildingID >= 504000000 && BuildingID < 505000000)
		{
			num = BuildingID - 504000000;
			num2 = (int)jsonObject["traps"][num]["x"];
			num3 = (int)jsonObject["traps"][num]["y"];
			if (X == 15 && Y == 5)
			{
				JArray jArray2 = (JArray)jsonObject["traps"];
				jArray2.RemoveAt(num);
				return;
			}
			foreach (JToken item2 in (IEnumerable<JToken>)jsonObject["traps"])
			{
				if ((int)item2["x"] == X && (int)item2["y"] == Y)
				{
					item2["x"] = num2;
					item2["y"] = num3;
					SyncSavedLayoutPosition(jsonObject, item2, num2, num3);
				}
			}
			jsonObject["traps"][num]["x"] = X;
			jsonObject["traps"][num]["y"] = Y;
			SyncSavedLayoutPosition(jsonObject, jsonObject["traps"][num], X, Y);
		}
		else if (BuildingID >= 506000000 && BuildingID < 507000000)
		{
			num = BuildingID - 506000000;
			num2 = (int)jsonObject["decos"][num]["x"];
			num3 = (int)jsonObject["decos"][num]["y"];
			if (X == 15 && Y == 5)
			{
				JArray jArray3 = (JArray)jsonObject["decos"];
				jArray3.RemoveAt(num);
				return;
			}
			foreach (JToken item3 in (IEnumerable<JToken>)jsonObject["decos"])
			{
				if ((int)item3["x"] == X && (int)item3["y"] == Y)
				{
					item3["x"] = num2;
					item3["y"] = num3;
					SyncSavedLayoutPosition(jsonObject, item3, num2, num3);
				}
			}
			jsonObject["decos"][num]["x"] = X;
			jsonObject["decos"][num]["y"] = Y;
			SyncSavedLayoutPosition(jsonObject, jsonObject["decos"][num], X, Y);
		}
		Console.WriteLine($"From (X,Y) -> ({num2}, {num3})");
		Console.WriteLine($"To   (X,Y) -> ({X}, {Y})");
		Console.WriteLine($"ID -> {BuildingID}");
		Console.WriteLine($"Index -> {num}");
	}

	// Saved base layouts keep their per-slot positions in "l<idx>x"/"l<idx>y"
	// (written by SaveLayoutCommand). A move made while such a layout is active
	// (LoadLayoutCommand stores "hbActiveLayout") has to update the slot too,
	// or switching away and back would resurrect the pre-move position. Objects
	// without a saved position for the active slot are left alone, so homes
	// that never used layouts keep their old single-position behaviour.
	private static void SyncSavedLayoutPosition(JObject home, JToken item, int newX, int newY)
	{
		int active = home.Value<int?>("hbActiveLayout") ?? -1;
		if (active < 0)
		{
			return;
		}
		string xKey = "l" + active + "x";
		string yKey = "l" + active + "y";
		if (item[xKey] != null && item[yKey] != null)
		{
			item[xKey] = newX;
			item[yKey] = newY;
		}
	}
}
