using System.Collections.Generic;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.List;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

// Entry format verified against the 30.125 client (AvatarRankingEntry::decode
// @0x322bba on top of RankingEntry::decode @0x322fe0):
//   long PlayerID, string PlayerName, int Order, int Score, int PreviousOrder,
//   int ExpLevel, int NumberOnePosCounter, long VisitPlayerID, string Region,
//   bool HasAlliance, [long AllianceID, string AllianceName, int AllianceBadgeData],
//   ... repeated per entry, then int RankingType.
// The client routes the response to a ranking screen by RankingType
// (RankingMenu table @0x5b96d0): 1 global VP, 0 local VP, 4 global megabase,
// 3 local megabase, 2 task force megabase, 5 friends megabase.
internal class AvatarRankingListMessage : Message
{
	public int RankingType;

	public long AllianceId;

	public List<long> AvatarIds;

	public AvatarRankingListMessage(Device client)
		: base(client)
	{
		Identifier = 24403;
	}

	internal override void Encode()
	{
		List<AvatarRankingEntryData> entries;
		try
		{
			entries = RankingListManager.BuildEntries(RankingType, AllianceId, AvatarIds);
		}
		catch (System.Exception ex)
		{
			Logger.WriteDebug("ExceptionTracer发现了异常！");
			Logger.WriteDebug("【异常类型】 " + ex.ToString());
			Logger.WriteDebug("【异常来源】 " + ex.Message);
			Logger.WriteDebug("【错误源】 " + ex.Source);
			Logger.WriteDebug("【堆栈信息】 " + ex.StackTrace);
			Logger.WriteDebug("异常报告完毕！");
			entries = new List<AvatarRankingEntryData>();
		}
		Data.AddInt(entries.Count);
		foreach (AvatarRankingEntryData entry in entries)
		{
			Data.AddLong(entry.PlayerID);
			Data.AddString(entry.PlayerName);
			Data.AddInt(entry.Order);
			Data.AddInt(entry.Score);
			Data.AddInt(entry.PreviousOrder);
			Data.AddInt(entry.Level);
			Data.AddInt(entry.NumberOnePosCounter);
			Data.AddLong(entry.VisitPlayerID);
			Data.AddString(entry.Region);
			Data.AddBool(entry.AllianceID != 0);
			if (entry.AllianceID != 0)
			{
				Data.AddLong(entry.AllianceID);
				Data.AddString(entry.AllianceName);
				Data.AddInt(entry.AllianceBadgeData);
			}
		}
		Data.AddInt(RankingType);
	}
}
