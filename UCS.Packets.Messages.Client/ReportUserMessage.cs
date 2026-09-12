using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Messages.Client;

internal class ReportUserMessage : Message
{
	internal long EntryID;

	internal long PlayerID;

	public ReportUserMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		EntryID = Reader.ReadInt64();
		PlayerID = Reader.ReadInt64();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"ReportUserMessage.EntryID -> {EntryID}");
		Logger.WriteDebug($"ReportUserMessage.PlayerID -> {PlayerID}");
	}
}
