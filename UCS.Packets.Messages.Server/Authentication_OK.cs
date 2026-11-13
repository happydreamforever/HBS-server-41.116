using System.Collections.Generic;
using System.Linq;
using UCS.Core.Crypto;
using UCS.Helpers.List;
using UCS.Logic.Enums;
using UCS.Utilities.Blake2B;
using UCS.Utilities.Sodium;

namespace UCS.Packets.Messages.Server;

internal class Authentication_OK : Message
{
	internal int ContentVersion;

	internal int ServerBuild;

	internal int ServerMajorVersion;

	public Authentication_OK(Device client)
		: base(client)
	{
		Identifier = 20104;
		Version = 1;
		Device.PlayerState = State.LOGGED;
	}

	internal override void Encode()
	{
		Data = LoginProtocol41116.Success(Device.Player.Avatar.UserID, Device.Player.Avatar.UserToken,
			ServerMajorVersion, ServerBuild, ContentVersion);
	}

	internal override void Encrypt()
	{
		EncryptLoginReply();
		Device.Keys.Established = true;
	}
}
