using System;
using System.IO;
using System.Text;

namespace UCS.Helpers.Binary;

public class Reader : BinaryReader
{
	public bool EndOfStream => BaseStream.Length == BaseStream.Position;

	public Reader(byte[] _Buffer)
		: base(new MemoryStream(_Buffer))
	{
	}

	public override int Read(byte[] _Buffer, int _Offset, int _Count)
	{
		return BaseStream.Read(_Buffer, 0, _Count);
	}

	public byte[] ReadArray()
	{
		int num = ReadInt32();
		if (num == -1 || num < -1 || num > BaseStream.Length - BaseStream.Position)
		{
			return null;
		}
		return ReadBytesWithEndian(num, _Endian: false);
	}

	public override bool ReadBoolean()
	{
		byte b = ReadByte();
		return b switch
		{
			0 => false, 
			1 => true, 
			_ => throw new NotSupportedException("Attempted to read a byte [" + b + "] but and convert it to boolean, but is out of boolean range."), 
		};
	}

	public override byte ReadByte()
	{
		return (byte)BaseStream.ReadByte();
	}

	public byte[] ReadBytes()
	{
		int num = ReadInt32();
		if (num == -1)
		{
			return null;
		}
		return ReadBytes(num);
	}

	public override short ReadInt16()
	{
		return (short)ReadUInt16();
	}

	public int ReadInt24()
	{
		byte[] array = ReadBytesWithEndian(3, _Endian: false);
		return (array[0] << 16) | (array[1] << 8) | array[2];
	}

	public override int ReadInt32()
	{
		return (int)ReadUInt32();
	}

	public override long ReadInt64()
	{
		return (long)ReadUInt64();
	}

	public override string ReadString()
	{
		int num = ReadInt32();
		if (num == -1 || num < -1 || num > BaseStream.Length - BaseStream.Position)
		{
			return null;
		}
		byte[] bytes = ReadBytesWithEndian(num, _Endian: false);
		return Encoding.UTF8.GetString(bytes);
	}

	public override ushort ReadUInt16()
	{
		byte[] value = ReadBytesWithEndian(2);
		return BitConverter.ToUInt16(value, 0);
	}

	public uint ReadUInt24()
	{
		return (uint)ReadInt24();
	}

	public override uint ReadUInt32()
	{
		byte[] value = ReadBytesWithEndian(4);
		return BitConverter.ToUInt32(value, 0);
	}

	public override ulong ReadUInt64()
	{
		byte[] value = ReadBytesWithEndian(8);
		return BitConverter.ToUInt64(value, 0);
	}

	public long Seek(long _Offset, SeekOrigin _Origin = SeekOrigin.Current)
	{
		return BaseStream.Seek(_Offset, _Origin);
	}

	private byte[] ReadBytesWithEndian(int _Count, bool _Endian = true)
	{
		byte[] array = new byte[_Count];
		BaseStream.Read(array, 0, _Count);
		if (BitConverter.IsLittleEndian && _Endian)
		{
			Array.Reverse(array);
		}
		return array;
	}
}
