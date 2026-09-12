using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class InboxListMessage : Message
{
	public InboxListMessage(Device client)
		: base(client)
	{
		Identifier = 24445;
	}

	internal override void Encode()
	{
		JObject jObject = JObject.Parse(File.ReadAllText("Config/inbox.json"));
		JArray jArray = jObject.Value<JArray>("entries");
		int num = 0;
		List<byte> list = new List<byte>();
		for (int i = 0; i < jArray.Count; i++)
		{
			if (!jArray[i].Value<bool>("Deprecated"))
			{
				num++;
				list.AddString(jArray[i].Value<string>("IconExportName"));
				list.AddString(jArray[i].Value<string>("Title"));
				list.AddString(jArray[i].Value<string>("Text"));
				list.AddString(jArray[i].Value<string>("ButtonText"));
				list.AddString(jArray[i].Value<string>("URL"));
				list.AddInt(jArray[i].Value<int>("CountdownInSeconds"));
				list.AddBool(jArray[i].Value<bool>("HasCountdown"));
			}
		}
		Data.AddInt(num);
		Data.AddRange(list);
	}
}
