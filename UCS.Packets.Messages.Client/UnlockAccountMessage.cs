using System.Linq;
using System.Security.Cryptography;
using UCS.Core;
using UCS.Helpers;
using UCS.Helpers.Binary;
using UCS.Logic.Enums;
using UCS.Packets.Messages.Server;
using UCS.Utilities.Sodium;

namespace UCS.Packets.Messages.Client;

internal class UnlockAccountMessage : Message
{
	internal long UserID;

	internal string UserToken;

	internal string UnlockCode;

	public UnlockAccountMessage(Device device, Reader reader)
		: base(device, reader)
	{
		Device.PlayerState = State.LOGGED;
	}

	internal override void Decrypt()
	{
		Device.Keys.SNonce.Increment();
		byte[] array = Sodium.Decrypt(new byte[16].Concat(Reader.ReadBytes(Length)).ToArray(), Device.Keys.SNonce, Device.Keys.PublicKey);
		if (array == null)
		{
			throw new CryptographicException("Tried to decrypt an incomplete message.");
		}
		Reader = new Reader(array);
		Length = (int)Reader.BaseStream.Length;
	}

	internal override void Decode()
	{
		UserID = Reader.ReadInt64();
		UserToken = Reader.ReadString();
		UnlockCode = Reader.ReadString();
	}

	internal override void Process()
	{
		new UnlockAccountOkMessage(Device)
		{
			UserID = UserID,
			UserToken = UserToken
		};
		Logger.WriteDebug($"UserID: {UserID}");
		Logger.WriteDebug("UserToken: " + UserToken);
		Logger.WriteDebug("UnlockCode: " + UnlockCode);
	}
}
