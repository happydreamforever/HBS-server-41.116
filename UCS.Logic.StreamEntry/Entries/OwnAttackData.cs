using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.StreamEntry;

internal sealed class OwnAttackData
{
	public long TargetId;

	public int EvilEventType = -1;

	public int EvilEventStage;

	public int TargetLevel;

	public int TargetMedals;

	public int NumberOnePosCounter;

	public string TargetName = string.Empty;

	public byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddInt(unchecked((int)TargetId));
			list.AddInt(EvilEventType);
			list.AddInt(EvilEventStage);
			list.AddInt(TargetLevel);
			list.AddInt(TargetMedals);
			list.AddInt(NumberOnePosCounter);
			list.AddString(TargetName);
			return list.ToArray();
		}
	}

	public JObject SaveToJObject => new JObject
	{
		{ "TargetId", TargetId },
		{ "EvilEventType", EvilEventType },
		{ "EvilEventStage", EvilEventStage },
		{ "TargetLevel", TargetLevel },
		{ "TargetMedals", TargetMedals },
		{ "NumberOnePosCounter", NumberOnePosCounter },
		{ "TargetName", TargetName }
	};

	public void LoadFromJObject(JObject jobj)
	{
		TargetId = jobj.Value<long>("TargetId");
		EvilEventType = jobj.Value<int>("EvilEventType");
		EvilEventStage = jobj.Value<int>("EvilEventStage");
		TargetLevel = jobj.Value<int>("TargetLevel");
		TargetMedals = jobj.Value<int>("TargetMedals");
		NumberOnePosCounter = jobj.Value<int>("NumberOnePosCounter");
		TargetName = jobj.Value<string>("TargetName") ?? string.Empty;
	}
}
