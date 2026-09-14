using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Manager;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal sealed class StartDeepseaCommand : Command
{
	internal int TileIndex;
	internal int MissionIndex;

	public StartDeepseaCommand(Reader reader, Device device, int id)
		: base(reader, device, id)
	{
	}

	internal override void Decode()
	{
		TileIndex = Reader.ReadInt32();
		MissionIndex = Reader.ReadInt32();
		base.Decode();
	}

	internal override void Process()
	{
		ClientAvatar avatar = Device.Player?.Avatar;
		PlayerMapState map = avatar?.EnsurePlayerMapState();
		if (avatar == null || map == null)
		{
			return;
		}
		if (map.DeepseaMissionTileIndex >= 0)
		{
			Logger.WriteDebug($"[Deepsea] start rejected: player {avatar.UserID} already has an active dive.");
			return;
		}
		if (!DeepseaMissionManager.TryCreateSite(avatar, TileIndex, out DeepseaSite site, out string error))
		{
			Logger.WriteDebug($"[Deepsea] start rejected for player {avatar.UserID}: {error}.");
			return;
		}
		if (MissionIndex < 0 || MissionIndex >= site.Missions.Count)
		{
			Logger.WriteDebug($"[Deepsea] start rejected: mission index {MissionIndex} is outside the generated site.");
			return;
		}

		DeepseaMission mission = site.Missions[MissionIndex];
		int completedMask = map.GetDeepseaCompletedMissionMask(TileIndex);
		if ((completedMask & (1 << MissionIndex)) != 0)
		{
			Logger.WriteDebug($"[Deepsea] start rejected: mission {MissionIndex} at tile {TileIndex} is already complete.");
			return;
		}
		if (mission.RequiredDepth > site.SubmarineMaxDepth)
		{
			Logger.WriteDebug($"[Deepsea] start rejected: depth {mission.RequiredDepth} exceeds submarine max {site.SubmarineMaxDepth}.");
			return;
		}
		if (avatar.Resource_Resource1 < mission.GoldCost)
		{
			Logger.WriteDebug($"[Deepsea] start rejected: gold {avatar.Resource_Resource1} is below cost {mission.GoldCost}.");
			return;
		}

		avatar.Resource_Resource1 -= mission.GoldCost;
		int serverNow = ClientTimeManager.GetServerUnixTime();
		int clientNow = ClientTimeManager.GetClientSecondsOfDay(avatar.UserID);
		int completedAfterStart = DeepseaMissionManager.CountCompletedMissions(completedMask | (1 << MissionIndex));
		map.StartDeepseaMission(TileIndex, MissionIndex, mission.DurationSeconds,
			mission.MissionQuota - completedAfterStart, clientNow, serverNow);
		DeepseaMissionManager.Persist(Device.Player);
		new OwnHomeDataMessage(Device).Send();
		Logger.Write($"[Deepsea] dive started: player={avatar.UserID}, tile={TileIndex}, siteDepth={site.SiteDepth}, " +
			$"mission={MissionIndex}, missionDepth={mission.RequiredDepth}, duration={mission.DurationSeconds}s " +
			$"({DeepseaMissionManager.FormatDuration(mission.DurationSeconds)}), goldCost={mission.GoldCost}, " +
			$"quota={mission.MissionQuota}, rewards=[{DeepseaMissionManager.FormatRewards(mission)}].");
	}
}
