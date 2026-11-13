using System;
using System.Security.Cryptography;

namespace UCS.Packets;

internal class Crypto : IDisposable
{
	internal byte[] PublicKey;

	internal byte[] RNonce;

	internal byte[] SNonce;
	internal byte[] Challenge;
	internal byte[] SessionKey;
	internal bool ChallengeIssued;
	internal bool LoginValidated;
	internal bool Established;

	internal Crypto()
	{
		PublicKey = new byte[32];
		SNonce = new byte[24];
		RNonce = new byte[24];
		Challenge = new byte[24];
		SessionKey = new byte[32];
		using (RandomNumberGenerator random = RandomNumberGenerator.Create())
		{
			random.GetBytes(Challenge);
			random.GetBytes(RNonce);
			random.GetBytes(SessionKey);
		}
	}

	void IDisposable.Dispose()
	{
		SNonce = null;
		RNonce = null;
		PublicKey = null;
		Challenge = null;
		SessionKey = null;
	}
}
