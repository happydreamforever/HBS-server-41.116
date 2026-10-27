using UCS.Database;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;
using UCS.Logic.Clan.StreamEntry.Entries;

namespace UCS.Packets.Messages.Server;

internal class AllianceStreamMessage : Message
{
	internal string Name;

	public AllianceStreamMessage(Device client)
		: base(client)
	{
		Identifier = 24311;
	}

	public static byte[] UniversalLoadAndEncodeFromJObject(JObject jobj)
	{
		int num = jobj.Value<int>("StreamEntryType");
		List<byte> list = new List<byte>();
		switch (num)
		{
		case 2:
		{
			ChatStreamEntry chatStreamEntry = new ChatStreamEntry();
			chatStreamEntry.LoadFromJObject(jobj);
			list.AddRange(chatStreamEntry.Encode);
			break;
		}
		case 3:
		{
			JoinRequestAllianceStreamEntry joinRequestAllianceStreamEntry = new JoinRequestAllianceStreamEntry();
			joinRequestAllianceStreamEntry.LoadFromJObject(jobj);
			list.AddRange(joinRequestAllianceStreamEntry.Encode);
			break;
		}
		case 4:
		{
			AllianceEventStreamEntry allianceEventStreamEntry = new AllianceEventStreamEntry();
			allianceEventStreamEntry.LoadFromJObject(jobj);
			list.AddRange(allianceEventStreamEntry.Encode);
			break;
		}
		default:
			throw new Exception($"未知的AllianceStreamEntryType: {num}");
		}
		return Enumerable.ToArray(list);
	}

    private static readonly object StreamStoreLock = new object();

    internal static void UpdateStoredStream(Action<JObject> update)
    {
        lock (StreamStoreLock)
        {
            JObject stream = JObject.Parse(GameStateStore.ReadAssetOrState("Config/alliance_stream.json"));
            update(stream);
            GameStateStore.WriteAllText("Config/alliance_stream.json", stream.ToString());
        }
    }

	internal override void Encode()
	{
		JObject jObject = JObject.Parse(GameStateStore.ReadAssetOrState("Config/alliance_stream.json"));
		JArray jArray = jObject.Value<JArray>("entries");
		int num = 0;
		List<byte> list = new List<byte>();
		for (int i = 0; i < jArray.Count; i++)
		{
			byte[] collection = UniversalLoadAndEncodeFromJObject(jArray.Value<JObject>(i));
			num++;
			list.AddRange(collection);
		}
		Data.AddInt(num);
		Data.AddRange(list);
	}
}
