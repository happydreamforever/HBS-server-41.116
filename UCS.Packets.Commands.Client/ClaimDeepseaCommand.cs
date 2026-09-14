using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Manager;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal sealed class ClaimDeepseaCommand : Command
{
	public ClaimDeepseaCommand(Reader reader, Device device, int id)
		: base(reader, device, id)
	{
	}

	internal override void Decode()
	{
		base.Decode();
	}

	internal override void Process()
	{
		ClientAvatar avatar = Device.Player?.Avatar;
		PlayerMapState map = avatar?.EnsurePlayerMapState();
		if (avatar == null || map == null || map.DeepseaMissionTileIndex < 0)
		{
			Logger.WriteDebug("[Deepsea] claim rejected: no active dive.");
			return;
		}

		int serverNow = ClientTimeManager.GetServerUnixTime();
		int clientNow = ClientTimeManager.GetClientSecondsOfDay(avatar.UserID);
		int remaining = map.GetDeepseaRemainingSeconds(clientNow, serverNow);
		if (remaining > 0)
		{
			Logger.WriteDebug($"[Deepsea] claim rejected: {remaining}s remain for player {avatar.UserID}.");
			return;
		}

		int tileIndex = map.DeepseaMissionTileIndex;
		int missionIndex = map.DeepseaMissionIndex;
		if (!DeepseaMissionManager.TryCreateSite(avatar, tileIndex, out DeepseaSite site, out string error) ||
			missionIndex < 0 || missionIndex >= (site?.Missions.Count ?? 0))
		{
			Logger.WriteError($"[Deepsea] claim rejected for player {avatar.UserID}: {error ?? "invalid saved mission index"}.");
			return;
		}

		DeepseaMission mission = site.Missions[missionIndex];
		if (!DeepseaMissionManager.TryApplyRewards(avatar, mission, out string rewards, out error))
		{
			Logger.WriteError($"[Deepsea] claim rejected for player {avatar.UserID}: {error}.");
			return;
		}
		int completedCount = DeepseaMissionManager.CountCompletedMissions(map.GetDeepseaCompletedMissionMask(tileIndex));
		bool exhausted = completedCount >= mission.MissionQuota;
		map.ClaimDeepseaMission(exhausted);
		DeepseaMissionManager.Persist(Device.Player);
		new OwnHomeDataMessage(Device).Send();
		Logger.Write($"[Deepsea] rewards claimed: player={avatar.UserID}, tile={tileIndex}, mission={missionIndex}, " +
			$"rewards=[{rewards}], completed={completedCount}/{mission.MissionQuota}, exhausted={exhausted}.");
	}
}
