using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Manager;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class StartHammerManAttackMessage : Message
{
    internal byte[] data;

    internal string hexString;

    public StartHammerManAttackMessage(Device device, Reader reader)
        : base(device, reader)
    {
    }

    internal override void Decode()
    {
    }

    internal override void Process()
    {
        if (!HammermanEventManager.ReplayConfigExists())
        {
            Logger.WriteDebug($"StartHammerManAttack: missing {HammermanEventManager.ReplayConfigPath}");
            new HomeBattleReplayFailedMessage(Device) { Reason = 0 }.Send();
            return;
        }

        long playerId = Device.Player.Avatar.UserID;

        // Pressing Defend on wave N means the player has already played wave N-1,
        // so settle that attempt first -- this is what actually advances the
        // event. Doing it here (rather than waiting for a message the client
        // never sends) means the replay below is already the next wave's.
        if (Device.Player.Avatar.ResolvePendingHammermanDefence())
        {
            VictoryPointManager.PersistAvatar(Device.Player.Avatar);
        }

        Logger.WriteDebug($"StartHammerManAttack: preparing Hammerman wave {Device.Player.Avatar.HammermanStage} " +
            $"replay against player {playerId}");

        // What the client's own Defend panel will show for this wave. It is built
        // client-side from csv/events.csv + csv/characters.csv and is not the replay
        // below, so logging it is the only way to compare the two.
        HammermanArmyPredictor.LogFleet(Device.Player.Avatar.HammermanStage, playerId);

        new HomeBattleReplayDataMessage(Device)
        {
            TargetPlayerId = playerId,
            IsHammermanDefence = true
        }.Send();
    }
}
