using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using UCS.Core;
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
		if (Device.PlayerState >= State.LOGGED)
		{
			Device.Keys.SNonce.Increment();
			byte[] cipher = new byte[16].Concat(Reader.ReadBytes(Length)).ToArray();
			byte[] array = Sodium.Decrypt(cipher, Device.Keys.SNonce, Device.Keys.PublicKey);
			if (array == null)
			{
				// The protocol steps the nonce by 2 per message; if a message is
				// lost or counted twice anywhere in either pipeline the counters
				// sit a bounded number of steps apart and every following frame
				// fails to open. Probe the nearby nonces and ADOPT the one that
				// opens the box - that resynchronizes the session instead of
				// leaving it cryptographically dead until the next relogin.
				byte[] resync = TryNearbyNonce(cipher);
				if (resync != null)
				{
					array = resync;
					Logger.Write($"[Crypto] resynced the send nonce for player {Device.Player?.Avatar?.UserID} after a decrypt miss.");
				}
			}
			if (array == null)
			{
				throw new CryptographicException("Tried to decrypt an incomplete message.");
			}
			Device.ConsecutiveDecryptFailures = 0;
			Reader = new Reader(array);
			Length = (int)Reader.BaseStream.Length;
		}
	}

	// Probes nonces within +/- 32 steps (steps of 2) of the failed one and
	// leaves the winning nonce in Device.Keys.SNonce. Returns the opened
	// plaintext, or null when nothing nearby opens (a genuinely foreign key -
	// e.g. the client kept an old session's nonce line after re-logging on a
	// second socket, which no window can bridge).
	private byte[] TryNearbyNonce(byte[] cipher)
	{
		byte[] failed = Device.Keys.SNonce;
		for (int step = 1; step <= 16; step++)
		{
			for (int sign = -1; sign <= 1; sign += 2)
			{
				byte[] candidate = ShiftNonce(failed, sign * step * 2);
				if (candidate == null)
				{
					continue;
				}
				byte[] opened = Sodium.Decrypt(cipher, candidate, Device.Keys.PublicKey);
				if (opened != null)
				{
					Array.Copy(candidate, failed, failed.Length);
					return opened;
				}
			}
		}
		return null;
	}

	// Returns a copy of the nonce shifted by delta (little-endian, matching
	// Utils.Increment), or null when the shift would underflow below zero.
	private static byte[] ShiftNonce(byte[] nonce, int delta)
	{
		byte[] result = (byte[])nonce.Clone();
		if (delta >= 0)
		{
			int carry = delta;
			for (int i = 0; i < result.Length && carry != 0; i++)
			{
				int sum = result[i] + (carry & 0xFF);
				result[i] = (byte)sum;
				carry = (carry >> 8) + (sum >> 8);
			}
			return result;
		}
		int borrow = -delta;
		for (int i = 0; i < result.Length && borrow != 0; i++)
		{
			int cur = result[i] - (borrow & 0xFF);
			if (cur < 0)
			{
				cur += 256;
				borrow = (borrow >> 8) + 1;
			}
			else
			{
				borrow >>= 8;
			}
			result[i] = (byte)cur;
		}
		return borrow == 0 ? result : null;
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
