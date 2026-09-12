using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

internal class DebugServerMessage : Message
{
	private JObject MessageData;

	public DebugServerMessage(Device client)
		: base(client)
	{
		string json = File.ReadAllText("Config/debug_server_message.jsonc");
		MessageData = JObject.Parse(json);
		Identifier = MessageData.Value<ushort>("MessageType");
	}

	internal override void Encode()
	{
		List<byte> list = TestValueManager.ReadJToken(MessageData["ByteStream"]);
		Logger.WriteDebug("DebugServerMessage Data: " + list.BytesToHexa());
		Data.AddRange(list);
	}
}
