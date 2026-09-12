using System.Linq;
using UCS.Core;
using UCS.Core.Crypto;
using UCS.Helpers.List;
using UCS.Logic.Enums;
using UCS.Packets.Messages.Client;

namespace UCS.Packets.Messages.Server;

internal class HandshakeSuccess : Message
{
	public HandshakeSuccess(Device client, SessionRequest cka)
		: base(client)
	{
		Identifier = 20100;
		Device.PlayerState = State.SESSION_OK;
	}

	internal override void Encode()
	{
		Data.AddInt(24);
		Data.AddRange(Key.NonceKey);
		Logger.WriteDebug("HandShakeSuccess key: " + Key.NonceKey.ToList().BytesToHexa());
	}
}
