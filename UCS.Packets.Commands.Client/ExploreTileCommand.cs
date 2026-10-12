using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal class ExploreTileCommand : Command
{
	internal int RegionId;

	internal int EndCommandValue;

	public ExploreTileCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		RegionId = Reader.ReadInt32();
		EndCommandValue = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Console.WriteLine($"RegionId -> {RegionId}");
		Console.WriteLine($"EndCommandValue -> {EndCommandValue}");
		PlayerMapState playerMapState = Device.Player.Avatar.EnsurePlayerMapState();
		// playerId lets the explore log name the placed PvP base when the
		// region contains the player's target tile.
		if (!playerMapState.TryExploreRegion(RegionId, Device.Player.homeBaseManager, Device.Player.Avatar.UserID))
		{
			Console.WriteLine($"ExploreTileCommand: region {RegionId} rejected by server map state");
			return;
		}
		PlayerSaveMysqlMirror.Save(Device.Player);
		// The reveal animation labels the new tiles with the client's own
		// getNpcForPlayer pick (per-player RNG the server cannot reproduce).
		// A home-data refresh re-decodes the map with the server's node
		// strings right after the reveal, and PlayerMapItem::setName applies
		// them mid-session (the rematch flow relies on exactly this), so the
		// labels settle on the server's binding instead of waiting for the
		// next login.
		new OwnHomeDataMessage(Device).Send();
	}
}
