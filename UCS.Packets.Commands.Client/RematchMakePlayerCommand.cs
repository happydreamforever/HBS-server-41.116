using System;
using System.Collections.Generic;
using System.IO;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Enums;
using UCS.Logic.Manager;
using UCS.Packets.Commands.Server;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

// LogicRematchMakePlayerCommand, client command 598 (getCommandType 0x2b39ab).
// The 30.125 client offers the third map-popup button "Find new opponent"
// (TID_REMATCHMAKE_BUTTON, PlayerActionMenu ctor 0x252454, ButtonType 4) on a
// base tile whose LogicMapNode+0x44 marker is -2 - the "destroyed, needs a
// replacement" state - and its confirmation adds this command with the tile
// index. The client-side execute (0x2b393d) only validates: the node must
// exist, its type must be 1 (PlayerBase) or 2 (PlayerOutpost), and the marker
// must be -2; it changes nothing on the map.
//
// The server completes the loop with server command 7 (AddMapTileCommand).
// The wire's Param_17 lands exactly in LogicMapNode+0x44 (for npc_outposts it
// is the producing resource - see PlayerMapState.GetNodeSubtype), so the
// replacement tile must NOT carry -2 again: the old handler sent -2, and the
// fresh opponent was born destroyed - the "Find new opponent" button came back
// on the very tile it had just replaced, so the loop never completed. A live
// tile carries the node's position inside its region there (that is what the
// login blob writes into the slot for every non-unique node), hence
// Param_17 = TileIndex & 0xFF.
//
// The opponent is a REAL saved avatar (Saves/pp/<id>.json), never the requester
// and never a phantom id: the old handler rolled 0..MaxPlayerID, and
// LoadFromJSONHBSimple answers a missing file with the banned starting_pp
// shell, so most rolls produced a level-0 ghost as the new opponent. If this
// server hosts a single account, the requester's own base is the mirror
// opponent, which is what the old handler's self-hit branch did.
internal class RematchMakePlayerCommand : Command
{
	private static readonly Random Rng = new Random();

	internal int TileIndex;

	public RematchMakePlayerCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		TileIndex = Reader.ReadInt32();
		base.Decode();
	}

	internal override void Process()
	{
		int regionIndex = TileIndex >> 8;
		int nodeIndex = TileIndex & 0xFF;

		ClientAvatar opponent = PickOpponent();
		Logger.Write($"[Rematch] player {Device.Player.Avatar.UserID} asked for a new opponent on tile " +
			$"{TileIndex} (region {regionIndex}, node {nodeIndex}); picked {opponent.UserID} " +
			$"'{opponent.AvatarName}' (level {opponent.AvatarLevel}, {opponent.m_vScore} VP).");

		// The same button also sits on the scout screen of the destroyed base.
		// There the client is still in the VISIT scene of the very node this
		// command replaces: swapping the occupant under the live scene nulls
		// the avatar the scene re-reads and it dies on the GL thread (SIGSEGV,
		// fault 0xb8 - the same null-avatar deref as a failed 24113 visitor
		// decode), while the identical command lands cleanly on the map screen.
		// Push the client home first - the same 24101 its own "return home"
		// button is answered with from a visit (Encode sets the state back to
		// LOGGED) - and drop the visit's pending-battle arming, so the tile
		// swap arrives in the proven map-popup context.
		if (Device.PlayerState == State.VISIT)
		{
			Logger.Write("[Rematch] request came from the scout screen (state VISIT); sending the client " +
				"home before the tile swap so the visit scene is gone when it lands.");
			Device.ClearPendingBattle();
			new OwnHomeDataMessage(Device).Send();
		}

		new AvailableServerCommandMessage(Device)
		{
			server_command = new AddMapTileCommand(Device)
			{
				TileIndex = TileIndex,
				PlayerID = opponent.UserID,
				TileName = opponent.AvatarName,
				NodeType = (int)MapNodeType.PlayerBase,
				// A live tile: node+0x44 must not be -2, or the client keeps the
				// "Find new opponent" button on the replacement itself. This is
				// the same value the login blob writes into the slot (the node's
				// position inside its region).
				Param_17 = nodeIndex,
				Param_18 = -1,
				TileLevel = opponent.AvatarLevel,
				Param_22 = -1,
				VictoryPoint = opponent.m_vScore
			}
		}.Send();

		// Persist the replacement so the next login blob encodes the tile alive
		// under the new owner. The old handler's swap lived only in the client's
		// session map — the relogin rebuilt the archipelago from regions.csv and
		// resurrected the destroyed face.
		PvpTargetStore.ReplaceOpponent(Device.Player.Avatar.UserID, TileIndex, opponent.UserID);
	}

	// A random REAL saved avatar other than the requester; the requester's own
	// avatar is the mirror fallback when it is the only account on the server.
	// Ids below 100000 are system shells ("Commander") - picking one put a
	// level-1 ghost on the tile (PvpTargetStore.PickOpponent already guards
	// with id >= 100000; keep the two pickers identical).
	private ClientAvatar PickOpponent()
	{
		List<long> candidates = new List<long>();
		for (int id = 100000; id <= ObjectManager.MaxPlayerID; id++)
		{
			if (id != Device.Player.Avatar.UserID && File.Exists($"Saves/pp/{id}.json"))
			{
				candidates.Add(id);
			}
		}

		long pick = candidates.Count > 0
			? candidates[Rng.Next(candidates.Count)]
			: Device.Player.Avatar.UserID;

		ClientAvatar avatar = new ClientAvatar();
		avatar.homeBaseManager = new HomeBaseManager(pick, "testtesttoken");
		avatar.LoadFromJSONHBSimple(pick, "testtesttoken");
		return avatar;
	}
}
