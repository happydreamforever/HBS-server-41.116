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
		Data.AddLong(Device.Player.Avatar.UserID);
		Data.AddLong(Device.Player.Avatar.UserID);
		Data.AddString(Device.Player.Avatar.UserToken);
		Data.AddString(string.Empty);
		Data.AddString(null);
		Data.AddInt(ServerMajorVersion);
		Data.AddInt(ServerBuild);
		Data.AddInt(ContentVersion);
		Data.AddString("prod");
		Data.AddString(string.Empty);
		Data.AddString("30HB");
		Data.AddString(string.Empty);
		Data.AddString(string.Empty);
		Data.AddByte(0);
		Data.AddString(string.Empty);
		Data.AddInt(0);
	}

	internal override void Encrypt()
	{
		Blake2BHasher blake2BHasher = new Blake2BHasher();
		blake2BHasher.Update(Device.Keys.SNonce);
		blake2BHasher.Update(Device.Keys.PublicKey);
		blake2BHasher.Update(Key.PublicKey);
		byte[] nonce = blake2BHasher.Finish();
		byte[] packet = Device.Keys.RNonce.Concat(Device.Keys.PublicKey).Concat(Data).ToArray();
		Data = new List<byte>(Sodium.Encrypt(packet, nonce, Key.PrivateKey, Device.Keys.PublicKey));
		Length = Data.Count;
	}
}
