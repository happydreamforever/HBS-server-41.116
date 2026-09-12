using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

internal class AddMapTileCommand : Command
{
	internal int TileIndex;

	internal long PlayerID;

	internal string TileName;

	internal int NodeType;

	internal int Param_17;

	internal int Param_18;

	internal int TileLevel;

	internal int Param_22;

	internal int VictoryPoint;

	public AddMapTileCommand(Device Device)
		: base(Device)
	{
		Identifier = 7;
	}

	public AddMapTileCommand(Reader Reader, Device Device, int Identifier)
		: base(Reader, Device, Identifier)
	{
		base.Identifier = 7;
	}

	internal override void Decode()
	{
		TileIndex = Reader.ReadInt32();
		Reader.ReadBoolean();
		PlayerID = Reader.ReadInt64();
		TileName = Reader.ReadString();
		NodeType = Reader.ReadInt32();
		Param_17 = Reader.ReadInt32();
		Param_18 = Reader.ReadInt32();
		TileLevel = Reader.ReadInt32();
		Param_22 = Reader.ReadInt32();
		VictoryPoint = Reader.ReadInt32();
		Reader.ReadInt32();
		base.Decode();
	}

	internal override void Encode()
	{
		Data.AddInt(TileIndex);
		Data.AddBool(_Value: true);
		Data.AddLong(PlayerID);
		Data.AddString(TileName);
		Data.AddInt(NodeType);
		Data.AddInt(Param_17);
		Data.AddInt(Param_18);
		Data.AddInt(TileLevel);
		Data.AddInt(Param_22);
		Data.AddInt(VictoryPoint);
		Data.AddInt(123);
		base.Encode();
	}

	internal override void Process()
	{
	}
}
