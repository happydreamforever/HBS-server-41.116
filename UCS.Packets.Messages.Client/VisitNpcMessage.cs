using System;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class VisitNpcMessage : Message
{
	internal int NPCGlobalID;

	internal int TileIndex;

	public VisitNpcMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		NPCGlobalID = Reader.ReadInt32();
		TileIndex = Reader.ReadInt32();
	}

	internal override void Process()
	{
		new NpcDataMessage(Device)
		{
			LevelID = TileIndex,
			CoopBaseTileIndex = -1,
			ScoutMode = true
		}.Send();
		Console.WriteLine($"NPCGlobalID from VisitNpcMessage: {NPCGlobalID}");
		Console.WriteLine($"TileIndex from VisitNpcMessage: {TileIndex}");
	}
}
