using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic;
using UCS.Logic.Enums;
using UCS.Logic.Manager;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class AttackTileMessage : Message
{
	internal int LevelID;

	internal byte[] data_ba;

	public AttackTileMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		LevelID = Reader.ReadInt32();
		data_ba = new byte[0];
	}

	internal override void Process()
	{
		// A High-Scores "Visit" scout: the visited player has no archipelago
		// tile, so the tile below is the SENTINEL VisitedHomeDataMessage echoed
		// (PvpTargetStore.DefaultTile) — resolving it through the placement
		// store would serve the sentinel tile's own opponent, not the player
		// being visited. While the visit is still open (PlayerState stays
		// VISIT), route the Attack! press to the pending visited player — the
		// same saved-base-on-the-24133-wire shape the placed-PvP branch uses.
		long attacker = Device.Player.Avatar.UserID;
		if (Device.PendingBattleIsVisit && Device.PlayerState == State.VISIT &&
			!Device.PendingBattleIsNpc && Device.PendingBattleTargetId > 0L &&
			Device.PendingBattleTargetId != attacker)
		{
			long visitedId = Device.PendingBattleTargetId;
			Logger.Write($"[VisitAttack] attack from a ranking visit (tile {LevelID}) -> visited player " +
				$"{visitedId} '{PvpTargetStore.OpponentName(visitedId)}'; serving their saved base on the NPC battle wire (24133).");
			new NpcDataMessage(Device)
			{
				LevelID = LevelID,
				AttackPlayerID = visitedId
			}.Send();
			Device.ClearPendingBattle();
			Device.PendingBattleTargetId = visitedId;
			Device.PendingBattleIsNpc = false;
			Device.PendingBattleBonusEligible = visitedId != attacker;
			return;
		}
		// The placed PvP target sits on an ordinary npc_base tile and this
		// client attacks it through AttackTileMessage(LevelID = tile), not
		// through AttackPlayerCommand: resolve the tile to its real saved owner
		// here. The battle must still be served on the 24133 NPC wire — a
		// map-tile attack is answered with the NPC battle shape, whose +0x54
		// battle tile feeds the level loader's node lookup. Answering with
		// EnemyHomeDataMessage (24107) instead leaves that loader without its
		// tile context and the client idle-blocks on the loading screen (engine
		// threads parked in libg, no CPU spin, no crash — the battle never
		// starts). NpcDataMessage.AttackPlayerID swaps in the owner's saved
		// level file, so the fight happens on their real base.
		long pvpOwner = PvpTargetStore.OpponentFor(attacker, LevelID);
		if (pvpOwner > 0 && !PvpTargetStore.IsDestroyed(attacker, LevelID))
		{
			Logger.Write($"[PvpTarget] attacking tile {LevelID} -> owner {pvpOwner} " +
				$"'{PvpTargetStore.OpponentName(pvpOwner)}'; serving their saved base on the NPC battle wire (24133).");
			ChargeRetaliateDiamonds(attacker);
			new NpcDataMessage(Device)
			{
				LevelID = LevelID,
				AttackPlayerID = pvpOwner
			}.Send();
			// 24133 just armed an NPC battle against the tile; re-arm it as the
			// placed PvP target (the same fields EnemyHomeDataMessage sets) so
			// the patched client's confirmed 14101 victory report settles as
			// PvP: BonusLoot.Matches, the [ChanceToGet] credit and
			// MarkPvpTargetDestroyed -> "Find new opponent" on the next login.
			// A destroyed tile keeps the NPC face until RematchMakePlayerCommand
			// replaces the opponent.
			Device.ClearPendingBattle();
			Device.PendingBattleTargetId = pvpOwner;
			Device.PendingBattleIsNpc = false;
			Device.PendingBattleBonusEligible = pvpOwner != attacker;
			return;
		}
		// Plain "Enemy Base" npc islands: EnemyBasePlayerId pins a real saved
		// player behind them (scout and attack both serve their actual base).
		// The battle arms exactly like the placed-PvP branch above so the
		// confirmed victory settles as PvP and lands in that player's battle
		// log with the retaliate path.
		if (EnemyBaseTarget.IsEnemyBaseTile(Device, LevelID) && EnemyBaseTarget.PlayerExists())
		{
			long enemyId = EnemyBaseTarget.PlayerId();
			Logger.Write($"[EnemyBase] attacking tile {LevelID} -> enemy player {enemyId} " +
				$"'{PvpTargetStore.OpponentName(enemyId)}'; serving their saved base on the NPC battle wire (24133).");
			new NpcDataMessage(Device)
			{
				LevelID = LevelID,
				AttackPlayerID = enemyId
			}.Send();
			Device.ClearPendingBattle();
			Device.PendingBattleTargetId = enemyId;
			Device.PendingBattleIsNpc = false;
			Device.PendingBattleBonusEligible = true;
			return;
		}
		if (LevelID == 0)
		{
			new NpcDataMessage(Device)
			{
				LevelID = LevelID,
				LayoutOverride = Device.Player.Avatar.Layout
			}.Send();
		}
		else
		{
			new NpcDataMessage(Device)
			{
				LevelID = LevelID
			}.Send();
		}
	}

	// The retaliate button costs 10 diamonds. The patched client pays
	// predictively (LogicClientAvatar::useDiamonds inside the rewritten
	// popover handler) exactly like the stock game's predictive spends, so it
	// must NOT receive a diamond sync here - a 24111/type 5 correction would
	// apply on top of its local deduction and double-count. The server just
	// mirrors the spend into the authoritative save (modified clients that
	// skipped the client-side gate lose the diamonds silently; a player the
	// server believes too poor still gets the attack, the client-side gate is
	// what keeps the button honest). Placed-PvP targets only: plain "Enemy
	// Base" islands and npc attacks stay free.
	private const int RetaliateCost = 10;

	private void ChargeRetaliateDiamonds(long attacker)
	{
		ClientAvatar avatar = Device.Player?.Avatar;
		if (avatar == null)
		{
			return;
		}
		lock (ResourcesManager.GetPlayerLock(avatar.UserID))
		{
			int previous = avatar.Resource_Diamonds;
			int charged = Math.Min(RetaliateCost, previous);
			if (charged <= 0)
			{
				Logger.Write($"[Retaliate] no diamonds to charge: player={attacker}, balance={previous}.");
				return;
			}
			avatar.Resource_Diamonds = previous - charged;
			try
			{
				PlayerSaveMysqlMirror.Save(Device.Player);
			}
			catch (Exception ex)
			{
				avatar.Resource_Diamonds = previous;
				Logger.WriteError($"[Retaliate] charge persist failed for player {attacker}: {ex}");
				return;
			}
			Logger.Write($"[Retaliate] charged {charged} diamonds: player={attacker}, balance={previous} -> {avatar.Resource_Diamonds}.");
		}
	}
}
