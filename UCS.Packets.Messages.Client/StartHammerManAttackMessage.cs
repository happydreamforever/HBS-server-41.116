using System.IO;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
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
        if (!File.Exists("Config/hammerman_replay.json"))
        {
            Logger.WriteDebug("StartHammerManAttack: missing Config/hammerman_replay.json");
            new HomeBattleReplayFailedMessage(Device) { Reason = 0 }.Send();
            return;
        }

        long playerId = Device.Player.Avatar.UserID;
        Logger.WriteDebug($"StartHammerManAttack: preparing Hammerman replay against player {playerId}");
        new HomeBattleReplayDataMessage(Device)
        {
            TargetPlayerId = playerId,
            IsHammermanDefence = true
        }.Send();
    }
}
