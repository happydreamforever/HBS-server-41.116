using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class VisitHomeMessage : Message
{
	internal long PlayerID;

	internal int TileIndex;

	public VisitHomeMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		// Wire format is LogicLong PlayerID (8B) + Int32 TileIndex (4B) = 12 bytes.
		// Verified via raw byte logging: 00 00 00 00 00 00 00 00 FF FF FF FE
		// = LogicLong(0,0) + Int32(-2). The handler is correct; the PlayerID
		// is genuinely 0 in the wire because the previous AllianceDataMessage
		// misaligned the member data, so the client's avatarId lookup returned 0.
		PlayerID = Reader.ReadInt64();
		TileIndex = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"VisitHomeMessage.PlayerID -> {PlayerID}");
		Logger.WriteDebug($"VisitHomeMessage.TileIndex -> {TileIndex}");
		new VisitedHomeDataMessage(Device)
		{
			PlayerID = PlayerID,
			TileIndex = TileIndex
		}.Send();
	}
}
