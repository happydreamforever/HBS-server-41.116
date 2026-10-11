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
		if (PlayerID == 0L || !File.Exists($"Saves/pp/{PlayerID}.json"))
		{
			Logger.WriteDebug($"VistedHomeDataMessage: PlayerID {PlayerID} missing, falling back to visitor's own home ({Device.Player.Avatar.UserID})");
			PlayerID = Device.Player.Avatar.UserID;
		}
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
		Data.AddRange(clientAvatar.Encode);
		// 24113 gate: between the owner and visitor avatars the client reads ONE
		// bit (VisitedHomeDataMessage::decode @ libg 0x320fa6 ->
		// ByteStream::readBoolean: a fresh byte, bit 0). 24107 has no gate here,
		// which is why its two back-to-back avatar encodes work. Without the
		// byte the gate consumes the first byte of the visitor avatar's
		// AddLong(UserID) (= 0), the visitor avatar stays null and the client
		// crashes entering the visit.
		Data.AddBool(true);
		JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
		Data.AddRange(Device.Player.Avatar.Encode);
		Data.AddInt((int)TimeManager.getLocalTimeStamp());
		Data.AddRange(TestValueManager.ReadJToken(jObject["VisitedHomeDataMessage_end"]));
		Logger.Write("End of VisitedHomeDataMessage");
	}
}
