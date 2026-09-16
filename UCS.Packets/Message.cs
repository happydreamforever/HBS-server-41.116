using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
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
		if (Device.PlayerState >= State.LOGGED)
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
	}

	internal virtual void Encrypt()
	{
		if (Device.PlayerState >= State.LOGGED)
		{
			Device.Keys.RNonce.Increment();
			Data = new List<byte>(Sodium.Encrypt(Data.ToArray(), Device.Keys.RNonce, Device.Keys.PublicKey).Skip(16).ToArray());
		}
		Length = Data.Count;
	}

	internal void setDevice(Device device)
	{
		Device = device;
	}
}
