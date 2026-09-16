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
		JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
		Data.AddRange(Device.Player.Avatar.Encode);
		Data.AddInt((int)TimeManager.getLocalTimeStamp());
		Data.AddRange(TestValueManager.ReadJToken(jObject["VisitedHomeDataMessage_end"]));
		Logger.Write("End of VisitedHomeDataMessage");
	}
}
