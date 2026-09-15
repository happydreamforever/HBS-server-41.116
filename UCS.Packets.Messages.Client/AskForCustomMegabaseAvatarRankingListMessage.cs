using System.Collections.Generic;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// 14409 — friends megabase ranking (RankingMenu screen 6, the megabase
// "Friends" tab). Payload (AskForCustomMegabaseAvatarRankingListMessage
// ::encode @0x3227b0): int MegabaseInfoValue, int AvatarIdCount,
// long AvatarId × count (the client's friend list plus the local player).
internal class AskForCustomMegabaseAvatarRankingListMessage : Message
{
	private int MegabaseInfoValue;

	private readonly List<long> AvatarIds = new List<long>();

	public AskForCustomMegabaseAvatarRankingListMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		MegabaseInfoValue = Reader.ReadInt32();
		int count = Reader.ReadInt32();
		// The client caps the list at 1000 (decode @0x32284c); mirror that here.
		if (count > 1000)
		{
			count = 1000;
		}
		for (int i = 0; i < count; i++)
		{
			AvatarIds.Add(Reader.ReadInt64());
		}
	}

	internal override void Process()
	{
		Logger.WriteDebug($"MegabaseInfoValue -> {MegabaseInfoValue}");
		Logger.WriteDebug($"AvatarIdCount     -> {AvatarIds.Count}");
		new AvatarRankingListMessage(Device)
		{
			RankingType = UCS.Logic.Manager.RankingListManager.RankingTypeCustomMegabase,
			AvatarIds = AvatarIds
		}.Send();
	}
}
