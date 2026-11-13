using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using UCS.Core;
using UCS.Core.Crypto;
using UCS.Utilities.Blake2B;
using UCS.Helpers;
using UCS.Helpers.Binary;
using UCS.Helpers.List;
using UCS.Logic.Enums;
using UCS.Utilities.Sodium;

namespace UCS.Packets;

internal class Message
{
	internal List<byte> Data;

	internal Device Device;

	internal ushort Identifier;

	internal int Length;

	internal int Offset;

	internal Reader Reader;

	internal ushort Version;

	// Wire bytes cached by Gateway for the duration of a (possibly chunked)
	// send. ToBytes rebuilds its array on every access, so a multi-chunk send
	// must capture it once and keep slicing the same array.
	internal byte[] SendBytes;

	internal byte[] ToBytes
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddUShort(Identifier);
			list.AddUInt24(Length);
			list.AddUShort(Version);
			list.AddRange(Data);
			return list.ToArray();
		}
	}

	internal Message(Device Device)
	{
		this.Device = Device;
		Data = new List<byte>(2048);
	}

	internal Message(Device Device, Reader Reader)
	{
		this.Device = Device;
		this.Reader = Reader;
	}

	internal virtual void Decode()
	{
	}

	internal virtual void Encode()
	{
	}

	internal virtual void Process()
	{
	}

	// Runs after the encoded bytes have reached the socket. A message that has to
	// follow itself with a server command (OwnHomeDataMessage and the Trader state)
	// does that here rather than in Process, which runs before the client can have
	// seen the message it belongs to.
	internal virtual void AfterSend()
	{
	}

	internal virtual void Decrypt()
	{
		if (!Device.Keys.Established)
			throw new CryptographicException("Message received before authentication completed.");
		if (Device.PlayerState >= State.LOGGED)
		{
			Device.Keys.SNonce.Increment();
			byte[] cipher = new byte[16].Concat(Reader.ReadBytes(Length)).ToArray();
			byte[] array = Sodium.Decrypt(cipher, Device.Keys.SNonce, Device.Keys.SessionKey);
			if (array == null)
			{
				throw new CryptographicException("Tried to decrypt an incomplete message.");
			}
			Device.ConsecutiveDecryptFailures = 0;
			Reader = new Reader(array);
			Length = (int)Reader.BaseStream.Length;
		}
	}

	internal void EncryptLoginReply()
	{
		if (!Device.Keys.LoginValidated)
			throw new CryptographicException("Cannot box a reply before login validation.");
		var hash = new Blake2BHasher();
		hash.Update(Device.Keys.SNonce);
		hash.Update(Device.Keys.PublicKey);
		hash.Update(Key.PublicKey);
		byte[] plain = Device.Keys.RNonce.Concat(Device.Keys.SessionKey).Concat(Data).ToArray();
		Data = new List<byte>(Sodium.Encrypt(plain, hash.Finish(), Key.PrivateKey, Device.Keys.PublicKey));
		Length = Data.Count;
	}

	internal virtual void Encrypt()
	{
		if (Device.PlayerState >= State.LOGGED)
		{
			Device.Keys.RNonce.Increment();
			Data = new List<byte>(Sodium.Encrypt(Data.ToArray(), Device.Keys.RNonce, Device.Keys.SessionKey).Skip(16).ToArray());
		}
		Length = Data.Count;
	}

	internal void setDevice(Device device)
	{
		Device = device;
	}
}
