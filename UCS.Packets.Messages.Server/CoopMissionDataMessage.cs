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
			// Same trailing slot as below: the client's current-mission id.
			Data.AddInt(-1);
			return;
		}
		Data.AddInt(mission.MissionId);
		Data.AddInt(mission.StartTime);
		Data.AddInt(mission.State);
		// EffectiveEndTime, never the raw field: the client gates its coop
		// UI on this reading > 0, and an expired value turns every coop
		// attack entry in the battle log into a tile -1 (sidebar SIGSEGV).
		Data.AddInt(mission.EffectiveEndTime);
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
		// The trailing int is NOT remaining seconds: libg's 24166 handler
		// (MessageManager::receiveMessage +0xa07) copies it to MessageManager
		// +0x94, the id isCurrentMission compares every coop stream entry
		// against. A remaining-time value there made every entry read as "not
		// the current mission", so the battle-log sidebar grouped it at tile
		// -1 and indexed its 150-item list with it (out of bounds -1/150 ->
		// SIGSEGV on opening the log). The client derives the countdown from
		// the end time above; it never needs a remaining-seconds field.
		Data.AddInt(mission.MissionId);
	}
}
