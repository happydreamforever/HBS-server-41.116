using UCS.Database;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;
using UCS.Logic;
using UCS.Logic.Enums;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

internal class VisitedHomeDataMessage : Message
{
	internal int TileIndex = -1;

	internal long PlayerID = 0L;

	public VisitedHomeDataMessage(Device client)
		: base(client)
	{
		Identifier = 24113;
	}

	internal override void Encode()
	{
		// Archipelago bases are scouted by MAP ADDRESS, not avatar id: the client
		// sends PlayerID = region<<32|node (8589934592 = region 2 node 0, tile
		// 512) alongside the TileIndex. A placed PvP target must resolve to its
		// real saved owner here, before the pending battle is armed below — the
		// old fallback then served the VISITOR'S OWN home as the scouted base,
		// and the client crashes visiting itself.
		if (PlayerID >= 0x100000000L)
		{
			long ownerId = PvpTargetStore.OpponentFor(Device.Player.Avatar.UserID, TileIndex);
			if (ownerId > 0)
			{
				Logger.Write($"[PvpTarget] scouting tile {TileIndex} (map address {PlayerID}) -> owner " +
					$"{ownerId} '{PvpTargetStore.OpponentName(ownerId)}'.");
				PlayerID = ownerId;
			}
			else
			{
				Logger.Write($"[PvpTarget] scouting tile {TileIndex} (map address {PlayerID}): no placed owner " +
					"on this tile, leaving the address unresolved.");
			}
		}
		// High-Scores "Visit" (PlayerRankItem) sends the SAME 14113 as the map
		// scout but with TileIndex = -1 — a ranked player has no archipelago
		// tile. Echoing -1 back makes the client's 24113 handler feed
		// setGameMode a -1 tile, which renders the view-only visit HUD (no
		// Attack! button, no victory-reward panel), while the map scout of the
		// very same base gets the full scout HUD from its real tile. Echo the
		// default placement tile as a sentinel instead: the client enters the
		// exact scout state, and PendingBattleIsVisit (set below) makes the
		// Attack! press on that screen resolve to THIS visited player through
		// the pending target rather than the sentinel tile's own placement.
		bool rankingVisit = TileIndex == -1 && PlayerID > 0L && PlayerID < 0x100000000L;
		if (rankingVisit)
		{
			TileIndex = PvpTargetStore.DefaultTile;
			Logger.Write($"[VisitAttack] ranking visit of {PlayerID} '{PvpTargetStore.OpponentName(PlayerID)}': " +
				$"echoing sentinel tile {TileIndex} so the client opens the scout HUD.");
		}
		Device.PlayerState = State.VISIT;
		Device.Player.Avatar.CalculateAvatarExp();
		// P1/P2: remember the visited player so the next attack can replay against them
		Device.ClearPendingBattle();
		Device.PendingBattleTargetId = PlayerID;
		Device.PendingBattleIsNpc = false;
		Data.AddInt(28);
		Data.AddInt(TileIndex);
		Data.AddInt(-1688110061);
		Data.AddHexa("0000000000A124D9");
		// WORKAROUND: when the client sends VisitHomeMessage with PlayerID=0
		// (because the previous AllianceDataMessage misaligned the member data
		// and the client's avatarId lookup returned 0), fall back to the
		// visiting player's own home instead of crashing the client on a
		// null home for player 0. This unblocks testing while the real
		// EncodeFullEntry fix is in progress.
		if (PlayerID == 0L || !GameStateStore.Exists($"Saves/pp/{PlayerID}.json"))
		{
			Logger.WriteDebug($"VistedHomeDataMessage: PlayerID {PlayerID} missing, falling back to visitor's own home ({Device.Player.Avatar.UserID})");
			PlayerID = Device.Player.Avatar.UserID;
		}
		// Armed after the fallback above: the fallback can reassign PlayerID to
		// the visitor's own id, and a self-visit must never route an attack
		// through the pending target.
		Device.PendingBattleIsVisit = rankingVisit && PlayerID != Device.Player.Avatar.UserID;
		ClientAvatar clientAvatar = new ClientAvatar();
		if (PlayerID == Device.Player.Avatar.UserID)
		{
			clientAvatar = Device.Player.Avatar;
			Device.Player.Avatar.homeBaseManager.ProcessHomeBase();
		}
		else
		{
			clientAvatar.homeBaseManager = new HomeBaseManager(PlayerID, "testtesttoken");
			clientAvatar.LoadFromJSONHBSimple(PlayerID, "testtesttoken");
		}
		string input = clientAvatar.homeBaseManager.jsonObject.ToString();
		Regex regex = new Regex("\\s");
		string value = regex.Replace(input, "");
		Data.AddString(clientAvatar.Layout);
		Data.AddCompressed(value);
		byte[] ownerAvatar = clientAvatar.Encode;
		// 24113 gate: between the owner and visitor avatars the client reads ONE
		// BIT (VisitedHomeDataMessage::decode @ libg 0x320fa6 ->
		// ByteStream::readBoolean). The owner avatar ends with the map trailer's
		// DeepseaUpgrading boolean, so the shared bit cursor is still mid-byte
		// there and the gate consumes BIT 1 of that final byte — never a fresh
		// gate byte of its own (an AddBool(true) written here is skipped
		// unread and only shifts the stream by one byte). Setting bit 1 of the
		// avatar's last byte IS the gate: the visitor avatar then follows
		// directly, and its first read (AddLong UserID) is a byte read that
		// resets the cursor — exactly why 24107's back-to-back avatars decode
		// fine. With the gate bit 0 the visitor decodes as null (no decode
		// error is logged) and the visit scene crashes reading null+0xb8.
		SetVisitorGateBit(ownerAvatar);
		Data.AddRange(ownerAvatar);
		JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
		Data.AddRange(Device.Player.Avatar.Encode);
		Data.AddInt((int)TimeManager.getLocalTimeStamp());
		Data.AddRange(TestValueManager.ReadJToken(jObject["VisitedHomeDataMessage_end"]));
		Logger.Write("End of VisitedHomeDataMessage");
	}

	// The visitor gate bit rides the owner avatar's final byte (see Encode):
	// that byte is the map trailer's DeepseaUpgrading boolean (0x00/0x01).
	// Anything else means the avatar encode's tail changed and the gate
	// placement must be re-derived from LogicClientAvatar::decode before a
	// visit can work again.
	private static void SetVisitorGateBit(byte[] avatar)
	{
		byte last = avatar[avatar.Length - 1];
		if (last > 1)
		{
			Logger.Write("VisitedHomeDataMessage: owner avatar ends with byte 0x" + last.ToString("X2") +
				", not a boolean - the visitor gate bit cannot be set and the client will crash on the visit. " +
				"The avatar encode no longer ends with the map's DeepseaUpgrading boolean.");
			return;
		}
		avatar[avatar.Length - 1] = (byte)(last | 2);
	}
}
