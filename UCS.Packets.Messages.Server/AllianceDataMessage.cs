using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.List;
using UCS.Logic.Clan;

namespace UCS.Packets.Messages.Server;

// 24301 (0x5eed) AllianceData -> one AllianceFullEntry (header + members).
internal class AllianceDataMessage : Message
{
	internal Alliance Alliance;

	public AllianceDataMessage(Device client)
		: base(client)
	{
		Identifier = 24301;
	}

	internal override void Encode()
	{
		Alliance a = Alliance ?? new Alliance { AllianceId = Device.Player.Avatar.AllianceId, AllianceName = Device.Player.Avatar.AllianceName };
		a.RefreshMemberStats();
		AllianceCodec.EncodeFullEntry(Data, a);
		// The task force screen is drawn from this message alone, and two of its four
		// buttons (Stats, Members) exist only while slot 6 (totalAmountOfStartedMissions)
		// is >= 1 — see AllianceCodec.FullEntrySlots. Printing the same array that was
		// encoded is what makes a "only Leave and Edit" report decidable from the console.
		Logger.Write($"[Alliance] 24301 for alliance {a.AllianceId} '{a.AllianceName}' " +
			$"(type {a.AllianceType}, {a.NumberOfMembers} member(s)); " +
			$"nextSize, intel, startedMissions, opSuccessRate, lastStartedMissionId, " +
			$"totalStartedMissions, totalOpSuccessRate, highestForcePoints, mostStartedMissionId, " +
			$"highestRankingPosition, ageInDays = " +
			string.Join(", ", AllianceCodec.FullEntrySlots(a)));
	}
}

// 24328 (0x5f08) AllianceDataFailed -> Int reason. Sent when AskForAllianceData
// references an alliance id that no longer exists.
internal class AllianceDataFailedMessage : Message
{
	internal int Reason;

	public AllianceDataFailedMessage(Device client)
		: base(client)
	{
		Identifier = 24328;
	}

	internal override void Encode()
	{
		Data.AddInt(Reason);
	}
}
