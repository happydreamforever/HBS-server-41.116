using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Manager;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class GoHomeMessage : Message
{
	internal bool UnknownBool;

	public GoHomeMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		UnknownBool = Reader.ReadBoolean();
	}

	// "Take me back to my own home": the client sends this when it leaves a base
	// it was not standing in, and the reply is a fresh OwnHomeDataMessage.
	//
	// For a Hammerman defence that is the *end* of the battle. The message is
	// constructed in exactly five places in libg.so, and four of them are the way
	// out of a fight -- BattleEndScreen::buttonClicked (0x235bbe: `new(0x34)` ->
	// GoHomeMessage::GoHomeMessage() -> MessageManager::sendMessage), the replay's
	// own CombatHUD::replayReturnPressed (0x20d720) and the three go-home buttons
	// on the map screens; nothing on the battle *entry* path (ModeManager::
	// setReplayMode -> LogicGameMode::loadReplay) builds one. A replay also puts
	// no traffic on the wire while it plays, which is why the message looks
	// adjacent to HomeBattleReplayDataMessage in the server log even though the
	// battle happened in between.
	//
	// Settling here -- before the OwnHomeData below is built -- is what makes the
	// wave advance on screen. ClientAvatar.ResolvePendingHammermanDefence moves
	// HammermanStage, and the OwnHomeData that follows carries the new stage in
	// commodity 17000005 (the value the client generates the whole Defend panel
	// from) and in the stage field of the type-14 map node. Without this the
	// client kept drawing the wave it had just played until the next login or the
	// next Defend press, because a defence reports no result over the wire.
	internal override void Process()
	{
		Logger.WriteDebug($"GoHomeMessage.UnknownBool -> {UnknownBool}");

		ClientAvatar avatar = Device.Player?.Avatar;
		if (avatar != null && avatar.HammermanPendingStage > 0)
		{
			Logger.WriteDebug($"Hammerman Strikes Back: GoHomeMessage ends wave " +
				$"{avatar.HammermanPendingStage} for player {avatar.UserID}, settling before the home refresh.");
			if (avatar.ResolvePendingHammermanDefence())
			{
				VictoryPointManager.PersistAvatar(avatar);
			}
		}

		new OwnHomeDataMessage(Device).Send();
	}
}
