using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Enums;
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

		bool settledAttack = SettleNpcAttackBattle();

		new OwnHomeDataMessage(Device).Send();
		if (settledAttack)
		{
			new AvatarStreamMessage(Device).Send();
			new CanProceedMessage(Device).Send();
		}
	}

	// An attack battle ends here too: BattleEndScreen::buttonClicked
	// (0x235bbe) is one of the five GoHomeMessage construction sites, and
	// 30.125 reports nothing else about the fight. AttackResultMessage (14116)
	// does not exist in this client — its getMessageType returns 14101, the
	// factory builds GoHomeMessage for type 14101, and its constructors have
	// no callers — so the star/destruction-driven settling in
	// AttackResultMessage.Process is dead code on 30.125 and the reward must
	// be granted here, before the OwnHomeData below re-sends the resource
	// list (24101 carries Avatar.Encode; anything credited after that send is
	// invisible, and anything never credited is taken back by it).
	//
	// The granted amount is the tile's loot bundle (NpcTileLoot) — the exact
	// numbers the map wire showed the attacker as "Chance to get" and the
	// battle drew its loot pool from (setLootForAttacker reads the node
	// bundle). The client sends no outcome, so the full bundle is granted
	// whether or not the base fell; the numbers on screen never contradict
	// the bars afterwards. Boss islands and outposts have no bundle and
	// settle through their own flows.
	private bool SettleNpcAttackBattle()
	{
		if (Device.PlayerState != State.IN_BATTLE)
		{
			return false;
		}

		// A Hammerman defence arms the same IN_BATTLE state (raised in
		// HomeBattleReplayDataMessage) and its wave was resolved above. The
		// flags used to stay set until relogin; clear them so the next fight
		// cannot inherit them. No material reward — defending grants stage
		// progress only.
		if (Device.PendingBattleIsHammermanDefence)
		{
			Device.ClearPendingBattle();
			Device.PlayerState = State.LOGGED;
			Logger.WriteDebug("[GoHome] cleared leftover hammerman-defence battle state.");
			return true;
		}

		if (!Device.PendingBattleIsNpc || Device.PendingBattleTargetId == 0L)
		{
			return false;
		}
		ClientAvatar attacker = Device.Player.Avatar;
		long tile = Device.PendingBattleTargetId;
		int[] loot = NpcTileLoot.ForTile(tile);
		int total = loot[1] + loot[2] + loot[3] + loot[4];
		if (total > 0)
		{
			attacker.Resource_Resource1 = AddCapped(attacker.Resource_Resource1, loot[1], attacker.Cap_Resource1);
			attacker.Resource_Resource2 = AddCapped(attacker.Resource_Resource2, loot[2], attacker.Cap_Resource2);
			attacker.Resource_Resource3 = AddCapped(attacker.Resource_Resource3, loot[3], attacker.Cap_Resource3);
			attacker.Resource_Resource4 = AddCapped(attacker.Resource_Resource4, loot[4], attacker.Cap_Resource4);
			Logger.Write($"[GoHome] battle loot credited for tile {tile}: +{NpcTileLoot.Describe(loot)} -> " +
				$"{attacker.Resource_Resource1}/{attacker.Resource_Resource2}/{attacker.Resource_Resource3}/{attacker.Resource_Resource4} " +
				"(caps applied; a full bar means the overflow was dropped)");
		}
		else
		{
			Logger.WriteDebug($"[GoHome] battle settle for tile {tile}: tile carries no loot bundle (boss island or outpost), nothing material to grant.");
		}
		Device.ClearPendingBattle();
		Device.PlayerState = State.LOGGED;
		VictoryPointManager.PersistAvatar(attacker);
		return true;
	}

	private static int AddCapped(int current, int amount, int cap)
	{
		if (amount <= 0)
		{
			return current;
		}
		long total = (long)current + amount;
		if (cap > 0 && total > cap)
		{
			total = cap;
		}
		return total > int.MaxValue ? int.MaxValue : (int)total;
	}
}
