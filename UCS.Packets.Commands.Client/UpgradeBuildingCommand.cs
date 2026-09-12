using System;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Core.Network;
using UCS.Files.CSV_Logic;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal class UpgradeBuildingCommand : Command
{
	internal int ObjectIndex;

	internal bool IsInstant;

	internal int CommandEndValue;

	public UpgradeBuildingCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		ObjectIndex = Reader.ReadInt32();
		IsInstant = Reader.ReadBoolean();
		CommandEndValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"ObjectIndex -> {ObjectIndex}");
		Console.WriteLine($"IsInstant -> {IsInstant}");
		Console.WriteLine($"CommandEndValue -> {CommandEndValue}");
		JObject jsonObject = Device.Player.homeBaseManager.jsonObject;
		int num = ObjectIndex - 500000000;
		JObject buildingObj = (JObject)jsonObject["buildings"][num];
		int globalID = buildingObj.Value<int>("data");
		int currentLevel = buildingObj.Value<int>("lvl");
		int targetLevel = currentLevel + 1;

		// Total build time for the next level, in seconds.
		// Buildings without a CSV entry default to 1 second so they still tick.
		int totalTime = GamePlayUtil.BuildTimeToSeconds(globalID, currentLevel);
		if (totalTime < 1) totalTime = 1;

		// Instant upgrade (Gem speed-up of an already-finishing timer, OR dev cheat).
		// The lvl bump happens immediately and no const_t is written.
		if (IsInstant)
		{
			buildingObj["lvl"] = targetLevel;
			if (buildingObj["const_t"] != null) buildingObj.Remove("const_t");
			var buildingData = (Buildings)CSVManager.Tables.GetWithGlobalID(globalID);
			if (buildingData.XpGain != null && targetLevel < buildingData.XpGain.Length)
				Device.Player.Avatar.AvatarExp += buildingData.XpGain[targetLevel];
		}
		else
		{
			// Normal upgrade: write the countdown timer. The building is
			// already at the displayed Level (currentLevel + 1). We remove
			// "prot_t" so the client distinguishes this as an upgrade rather
			// than a fresh construction (which carries prot_t = 99999).
			buildingObj["lvl"] = targetLevel;
			buildingObj["const_t"] = totalTime;
			// Upgrades don't carry the prot_t flag.
			if (buildingObj["prot_t"] != null) buildingObj.Remove("prot_t");
		}

		Device.Player.homeBaseManager.ProcessAndSave();
	}
}
