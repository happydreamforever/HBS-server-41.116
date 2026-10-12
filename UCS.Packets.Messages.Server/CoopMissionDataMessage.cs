using System;
using System.Collections.Generic;
using UCS.Helpers.List;
using UCS.Logic.Clan;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

internal class CoopMissionDataMessage : Message
{
	public CoopMissionDataMessage(Device client)
		: base(client)
	{
		Identifier = 24166;
	}

	internal override void Encode()
	{
		Alliance alliance = AllianceManager.Get(Device.Player.Avatar.AllianceId);
		CoopMissionState mission = alliance?.CoopMission;
		if (mission == null || mission.MissionId < 0)
		{
			Data.AddInt(-1);
			Data.AddInt(0);
			Data.AddInt(0);
			Data.AddInt(0);
			Data.AddInt(0);
			Data.AddInt(0);
			Data.AddInt(0);
			Data.AddInt(0);
			return;
		}
		Data.AddInt(mission.MissionId);
		Data.AddInt(mission.StartTime);
		Data.AddInt(mission.State);
		Data.AddInt(mission.EndTime);
		// The client uses this field as the 0-based operation/cluster index
		// on its map (AreaIndex heals alliance saves that still hold the old
		// 0..4 tier value and crashed the coop screen).
		Data.AddInt(mission.AreaIndex);
		Data.AddInt(mission.IntelCost);
		// One CoopMapItem is created per wire base, named a<area+1>_<n>:
		// more bases than the operation's cluster has tiles makes the client
		// dereference the missing clip, so the wire list is capped at the
		// catalog count (this also heals alliances saved with a longer list).
		int baseCount = Math.Min(mission.Bases?.Count ?? 0, CoopMissionCatalog.GetBaseCount(mission.MissionId));
		Data.AddInt(baseCount);
		if (mission.Bases != null)
		{
			int sent = 0;
			foreach (CoopBase coopBase in mission.Bases)
			{
				if (sent >= baseCount)
				{
					break;
				}
				if (coopBase == null)
				{
					continue;
				}
				if (string.IsNullOrEmpty(coopBase.LevelJson))
				{
					coopBase.LevelJson = CoopMissionCatalog.GetLevelJson(coopBase);
				}
				Data.AddRange(coopBase.Encode);
				sent++;
			}
		}
		Data.AddInt(mission.RemainingSecs);
	}
}
