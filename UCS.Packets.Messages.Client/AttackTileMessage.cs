using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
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
		long attacker = Device.Player.Avatar.UserID;
		long pvpOwner = PvpTargetStore.OpponentFor(attacker, LevelID);
		if (pvpOwner > 0 && !PvpTargetStore.IsDestroyed(attacker, LevelID))
		{
			Logger.Write($"[PvpTarget] attacking tile {LevelID} -> owner {pvpOwner} " +
				$"'{PvpTargetStore.OpponentName(pvpOwner)}'; serving their saved base on the NPC battle wire (24133).");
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
}
