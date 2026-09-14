using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class HomeBattleReplayFailedMessage : Message
{
    internal int Reason;

    public HomeBattleReplayFailedMessage(Device client)
        : base(client)
    {
        Identifier = 24116;
    }

    internal override void Encode()
    {
        Data.AddInt(Reason);
    }
}
