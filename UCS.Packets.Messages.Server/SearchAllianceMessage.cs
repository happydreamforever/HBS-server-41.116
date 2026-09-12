using System;
using UCS.Core.Network;

namespace UCS.Packets.Messages.Server;

internal class SearchAllianceMessage : Message
{
	internal string Name;

	public SearchAllianceMessage(Device client)
		: base(client)
	{
		Identifier = 24111;
	}

	internal override void Encode()
	{
		Console.WriteLine("SearchAllianceMessage data: " + Name);
		new ServerErrorMessage(Device, 2333).Send();
	}
}
