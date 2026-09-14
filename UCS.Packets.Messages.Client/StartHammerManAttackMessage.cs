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
        long playerId = Device.Player.Avatar.UserID;
        Logger.WriteDebug($"StartHammerManAttack: loading player {playerId} home with attack source 5");
        new EnemyHomeDataMessage(Device)
        {
            EnemyPlayerID = playerId,
            IsHammermanDefence = true
        }.Send();
    }
}
