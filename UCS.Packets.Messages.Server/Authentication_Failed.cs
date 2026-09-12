using System.Collections.Generic;
using System.Linq;
using UCS.Core;
using UCS.Core.Crypto;
using UCS.Helpers;
using UCS.Helpers.List;
using UCS.Logic.Enums;
using UCS.Utilities.Blake2B;
using UCS.Utilities.Sodium;

namespace UCS.Packets.Messages.Server;

internal class Authentication_Failed : Message
{
	internal string ContentUrl;

	internal int ErrorCode;

	internal int RemainingTime;

	internal string Reason;

	internal string RedirectDomain;

	internal string ResourceFingerprintData;

	internal string UpdateURL;

	public Authentication_Failed(Device client)
		: base(client)
	{
		Identifier = 20103;
		UpdateURL = ConfigurationManager.AppSettings["UpdateUrl"];
		Version = 2;
	}

	internal override void Encode()
	{
		Data.AddInt(ErrorCode);
		Data.AddString(ResourceFingerprintData);
		Data.AddString(null);
		Data.AddString(ContentUrl);
		Data.AddString(UpdateURL);
		Data.AddString(Reason);
		Data.AddInt(RemainingTime);
		Logger.WriteDebug($"State: {Device.PlayerState}");
	}

	internal override void Encrypt()
	{
		if (Device.PlayerState >= State.LOGIN)
		{
			Blake2BHasher blake2BHasher = new Blake2BHasher();
			blake2BHasher.Update(Device.Keys.SNonce);
			blake2BHasher.Update(Device.Keys.PublicKey);
			blake2BHasher.Update(Key.PublicKey);
			byte[] nonce = blake2BHasher.Finish();
			byte[] packet = Device.Keys.RNonce.Concat(Device.Keys.PublicKey).Concat(Data).ToArray();
			Data = new List<byte>(Sodium.Encrypt(packet, nonce, Key.PrivateKey, Device.Keys.PublicKey));
		}
		Length = Data.Count;
	}
}
