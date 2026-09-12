using System;
using System.Collections.Generic;
using UCS.Core;
using UCS.Core.Crypto;
using UCS.Helpers.List;
using UCS.Utilities.Blake2B;
using UCS.Utilities.TweetNaCl;

namespace UCS.Packets.GLCryptography;

internal class GLSodium
{
	internal class Keys
	{
		internal static readonly Dictionary<int, byte[]> PublicKeys = new Dictionary<int, byte[]> { 
		{
			6,
			new byte[32]
			{
				246, 224, 124, 2, 183, 40, 223, 238, 154, 132,
				146, 4, 178, 172, 26, 48, 4, 174, 60, 225,
				145, 9, 42, 233, 174, 81, 136, 219, 65, 118,
				133, 40
			}
		} };
	}

	internal byte[] OriginalPublicKey;

	internal byte[] PublicKey;

	internal byte[] SecretKey;

	internal byte[] PublicSharedKey;

	internal byte[] SecretSharedKey;

	internal byte[] SessionKey;

	internal byte[] RNonce;

	internal byte[] SNonce;

	internal Blake2BHasher Blake2;

	internal bool Authentified;

	internal bool Logged;

	public GLSodium()
	{
		OriginalPublicKey = Key.PublicKey;
	}

	public byte[] Decrypt(int MessageType, byte[] Data)
	{
		switch (MessageType)
		{
		case 10100:
			return Data;
		case 10101:
			return DecryptLogin(Data);
		default:
			if (Logged)
			{
				if (Data.Length >= 16)
				{
					for (int i = 0; i < SNonce.Length; i++)
					{
						if (SNonce[i] != byte.MaxValue)
						{
							SNonce[i]++;
						}
					}
					byte[] array = new byte[Data.Length + 16];
					Buffer.BlockCopy(Data, 0, array, 16, Data.Length);
					int num = xsalsa20poly1305.crypto_secretbox_open(array, array, array.Length, RNonce, SecretSharedKey);
					if (num == 0)
					{
						byte[] array2 = new byte[Data.Length - 16];
						Buffer.BlockCopy(array, 32, array2, 0, array2.Length);
						return array2;
					}
					Logger.WriteError("Unable to decrypt data with secret box method. Error : " + num);
				}
				else
				{
					Logger.WriteError("Unable to decrypt data with secret box method. Message is too small.");
				}
				return null;
			}
			return Data;
		}
	}

	public byte[] Encrypt(int MessageType, byte[] Data)
	{
		switch (MessageType)
		{
		case 20100:
			Authentified = true;
			return Data;
		case 20103:
		case 20104:
			if (!Logged)
			{
				return EncryptLoginResponse(Data);
			}
			break;
		}
		if (Logged)
		{
			for (int i = 0; i < SNonce.Length; i++)
			{
				if (SNonce[i] != byte.MaxValue)
				{
					SNonce[i]++;
				}
			}
			byte[] array = new byte[Data.Length + 32];
			Buffer.BlockCopy(Data, 0, array, 32, Data.Length);
			int num = xsalsa20poly1305.crypto_secretbox(array, array, array.Length, SNonce, SecretSharedKey);
			if (num == 0)
			{
				byte[] array2 = new byte[array.Length - 16];
				Buffer.BlockCopy(array, 16, array2, 0, array.Length - 16);
				return array2;
			}
			Logger.WriteError("Unable to create a secret box. Error : " + num);
			return null;
		}
		return Data;
	}

	private byte[] DecryptLogin(byte[] Data)
	{
		Authentified = true;
		SessionKey = "000000000000000000000000000000000000000000000000".HexaToBytes();
		Logger.WriteDebug("GLSodium.DecryptLogin ...");
		Logger.WriteDebug($"DataLength Before Decryption: {Data.Length}");
		Logger.WriteDebug($"GLSodium.Authentified: {Authentified}");
		Logger.WriteDebug($"GLSodium.OriginalPublicKey: {OriginalPublicKey}");
		if (Data.Length >= 96 && Authentified && OriginalPublicKey != null && !Logged)
		{
			PublicKey = new byte[32];
			SecretKey = new byte[32];
			PublicSharedKey = new byte[32];
			RNonce = new byte[24];
			Logger.Write("Public Key : " + BitConverter.ToString(PublicKey));
			Array.Copy(Data, 0, PublicKey, 0, 32);
			int num = curve25519xsalsa20poly1305.crypto_box_beforenm(PublicSharedKey, OriginalPublicKey, PublicKey);
			if (num == 0)
			{
				Blake2 = new Blake2BHasher();
				Blake2.Update(PublicKey);
				Blake2.Update(OriginalPublicKey);
				byte[] n = Blake2.Finish();
				byte[] array = new byte[Data.Length - 32 + 16];
				Buffer.BlockCopy(Data, 32, array, 16, Data.Length - 32);
				num = curve25519xsalsa20poly1305.crypto_box_afternm(array, array, n, PublicSharedKey);
				if (num == 0)
				{
					byte[] array2 = new byte[24];
					Array.Copy(array, 32, array2, 0, 24);
					if (SessionKey.Equals(array2))
					{
						Array.Copy(array, 56, RNonce, 0, 24);
						byte[] array3 = new byte[array.Length - 80];
						Buffer.BlockCopy(array, 80, array3, 0, array3.Length);
						return array3;
					}
					Logger.WriteError("Unable to decrypt packet. Error : Invalid session key.");
				}
				else
				{
					Logger.WriteError("Unable to decrypt packet. Error : " + num);
				}
			}
			else
			{
				Logger.WriteError("Unable to generate shared key. Error : " + num);
			}
		}
		return null;
	}

	private byte[] EncryptLoginResponse(byte[] Data)
	{
		if (Authentified)
		{
			Blake2.Init();
			Blake2.Update(RNonce);
			Blake2.Update(PublicKey);
			Blake2.Update(OriginalPublicKey);
			byte[] n = Blake2.Finish();
			byte[] array = new byte[Data.Length + 88];
			SNonce = new byte[24];
			SecretSharedKey = new byte[32];
			Resources.Random.NextBytes(SNonce);
			Resources.Random.NextBytes(SecretSharedKey);
			Array.Copy(SNonce, 0, array, 32, 24);
			Array.Copy(SecretSharedKey, 0, array, 56, 32);
			Buffer.BlockCopy(Data, 0, array, 88, Data.Length);
			int num = curve25519xsalsa20poly1305.crypto_box_afternm(array, array, n, PublicSharedKey);
			if (num == 0)
			{
				Logged = true;
				OriginalPublicKey = null;
				PublicSharedKey = null;
				SessionKey = null;
				PublicKey = null;
				Blake2 = null;
				byte[] array2 = new byte[array.Length - 16];
				Buffer.BlockCopy(array, 16, array2, 0, array.Length - 16);
				return array2;
			}
			Logger.WriteError("Unable to create a public box. Error : " + num + ".");
		}
		return Data;
	}
}
