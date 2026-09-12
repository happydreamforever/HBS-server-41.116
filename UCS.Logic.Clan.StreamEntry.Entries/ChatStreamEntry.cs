using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.Clan.StreamEntry.Entries;

public class ChatStreamEntry : AllianceStreamEntry
{
	public string ChatMessage;

	public override byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddRange(base.Encode);
			list.AddString(ChatMessage);
			return list.ToArray();
		}
	}

	public override JObject SaveToJObject
	{
		get
		{
			JObject saveToJObject = base.SaveToJObject;
			saveToJObject["ChatMessage"] = ChatMessage;
			return saveToJObject;
		}
	}

	public ChatStreamEntry()
	{
		StreamEntryType = 2;
	}

	public override void LoadFromJObject(JObject jobj)
	{
		base.LoadFromJObject(jobj);
		ChatMessage = jobj.Value<string>("ChatMessage");
	}
}
