using System;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;
using UCS.Logic;
using UCS.Logic.Enums;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

internal class EnemyHomeDataMessage : Message
{
	internal long EnemyPlayerID;

	// Attack source 5 is the player-defence path selected by
	// GameMode::initiateHammermanAttack. Keep the normal attack payload
	// configurable, but encode this path explicitly so an old output
	// Config/test_values.json cannot change its packet framing.
	internal bool IsHammermanDefence;

	public EnemyHomeDataMessage(Device client)
		: base(client)
	{
		Identifier = 24107;
	}

	internal override void Encode()
	{
		Device.PlayerState = State.IN_BATTLE;
		Device.PendingBattleTargetId = EnemyPlayerID;
		Device.PendingBattleIsNpc = false;
		Device.Player.Avatar.CalculateAvatarExp();
		Data.AddInt(0);
		if (!File.Exists($"Saves/pp/{EnemyPlayerID}.json"))
		{
			Logger.WriteDebug($"EnemyHomeDataMessage: EnemyPlayerID {EnemyPlayerID} 不存在！");
			EnemyPlayerID = 0L;
		}
		ClientAvatar clientAvatar = new ClientAvatar();
		if (EnemyPlayerID == Device.Player.Avatar.UserID)
		{
			clientAvatar = Device.Player.Avatar;
			Device.Player.Avatar.homeBaseManager.ProcessHomeBase();
		}
		else
		{
			clientAvatar.homeBaseManager = new HomeBaseManager(EnemyPlayerID, "testtesttoken");
			clientAvatar.LoadFromJSONHBSimple(EnemyPlayerID, "testtesttoken");
		}
		string input = clientAvatar.homeBaseManager.jsonObject.ToString();
		Regex regex = new Regex("\\s");
		string value = regex.Replace(input, "");
		Data.AddLong(DateTime.UtcNow.Ticks);
		Data.AddString(clientAvatar.Layout);
		Data.AddCompressed(value);
		Data.AddRange(clientAvatar.Encode);
		Data.AddRange(Device.Player.Avatar.Encode);
		if (IsHammermanDefence)
		{
			Data.AddInt(5); // AttackSource: player defence event
			Data.AddInt(0); // AvatarStreamEntryId
			Data.AddInt(0); // TileIndex: the player's home tile
			Data.AddInt(0);
			Data.AddInt(0);
			Data.AddInt(0);
			Data.AddInt(0);
			Data.AddInt(0);
			Logger.WriteDebug($"Hammerman Strikes Back: sent home battle data with attack source 5 for player {Device.Player.Avatar.UserID}.");
		}
		else
		{
			JObject jObject = JObject.Parse(File.ReadAllText("Config/test_values.json"));
			Data.AddRange(TestValueManager.ReadJToken(jObject["EnemyHomeDataMessage_end"]));
		}
		Logger.WriteDebug("enemy home data test started");
	}
}
