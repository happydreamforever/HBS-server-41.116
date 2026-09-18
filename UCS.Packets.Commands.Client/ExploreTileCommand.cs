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
		if (!playerMapState.TryExploreRegion(RegionId, Device.Player.homeBaseManager))
		{
			Console.WriteLine($"ExploreTileCommand: region {RegionId} rejected by server map state");
			return;
		}
		PlayerSaveMysqlMirror.Save(Device.Player);
		// The client applied this explore locally (LogicExploreTileCommand::
		// makeExplore, libg 0x2b18a8) and created the region's nodes itself.
		// For a deep-sea node it seeds the node with a client-local value
		// (LogicLevel+0xd4, read through LogicMapNode::setData -> node+0x44,
		// the seed LogicPlayerMap::createDeepseaMissions rolls the missions
		// from), so the dive list the player first sees is generated from a
		// seed the server never chose — and changes to the server's node
		// record (subtype slot = nodeIndex) on the next login. Resend the home
		// now so the client's map is immediately the server's node data; the
		// dive list then matches the list the server validates and re-encodes
		// on every later login. StartDeepseaCommand.Process sends this same
		// message mid-session for the same reason.
		new OwnHomeDataMessage(Device).Send();
	}
}
