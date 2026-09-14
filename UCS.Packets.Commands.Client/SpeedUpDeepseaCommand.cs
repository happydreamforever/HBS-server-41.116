using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Manager;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal sealed class SpeedUpDeepseaCommand : Command
{
	internal int TileIndex;

	public SpeedUpDeepseaCommand(Reader reader, Device device, int id)
		: base(reader, device, id)
	{
	}

	internal override void Decode()
	{
		TileIndex = Reader.ReadInt32();
		base.Decode();
	}

	internal override void Process()
	{
		ClientAvatar avatar = Device.Player?.Avatar;
		PlayerMapState map = avatar?.EnsurePlayerMapState();
		if (avatar == null || map == null || map.DeepseaMissionTileIndex < 0)
		{
			Logger.WriteDebug("[Deepsea] diamond finish rejected: no active dive.");
			return;
		}
		if (TileIndex != map.DeepseaMissionTileIndex)
		{
			Logger.WriteDebug($"[Deepsea] diamond finish rejected: command tile {TileIndex} does not match active tile {map.DeepseaMissionTileIndex}.");
			return;
		}

		int serverNow = ClientTimeManager.GetServerUnixTime();
		int clientNow = ClientTimeManager.GetClientSecondsOfDay(avatar.UserID);
		int remaining = map.GetDeepseaRemainingSeconds(clientNow, serverNow);
		int diamondCost = GamePlayUtil.getSpeedUpCostDeepsea(remaining);
		if (diamondCost > avatar.Resource_Diamonds)
		{
			Logger.WriteDebug($"[Deepsea] diamond finish rejected: player={avatar.UserID}, cost={diamondCost}, balance={avatar.Resource_Diamonds}.");
			return;
		}

		avatar.Resource_Diamonds -= diamondCost;
		map.FinishDeepseaMissionImmediately(clientNow, serverNow);
		DeepseaMissionManager.Persist(Device.Player);
		new OwnHomeDataMessage(Device).Send();
		Logger.Write($"[Deepsea] diamond finish accepted: player={avatar.UserID}, tile={TileIndex}, " +
			$"remaining={remaining}s, cost={diamondCost}, balance={avatar.Resource_Diamonds}. The reward is now claimable.");
	}
}
