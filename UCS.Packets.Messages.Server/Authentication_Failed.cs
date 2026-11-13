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
		Data = LoginProtocol41116.Failure(ErrorCode, ResourceFingerprintData, ContentUrl,
			UpdateURL, Reason, RemainingTime);
	}

	internal override void Encrypt()
	{
		if (Device.Keys.LoginValidated) EncryptLoginReply();
		else Length = Data.Count;
	}
}
