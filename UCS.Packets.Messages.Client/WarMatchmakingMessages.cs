using System;
using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Logic.Clan;
using UCS.Logic.Combat;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

// P3: Client taps "Start War" — match the alliance against another and create a war.
internal class StartWarMatchmakingMessage : Message
{
    internal long OpponentAllianceId = 0L;

    public StartWarMatchmakingMessage(Device device, Reader reader) : base(device, reader) { }

    internal override void Decode()
    {
        OpponentAllianceId = Reader.ReadInt64();
    }

    internal override void Process()
    {
        long myAid = Device.Player.Avatar.AllianceId;
        if (myAid == 0L) return;
        if (OpponentAllianceId == 0L) OpponentAllianceId = myAid + 1; // dummy opponent
        WarState war = WarManager.CreateWar(myAid, OpponentAllianceId, prepHours: 4, warHours: 24);
        Logger.Write($"[War] matchmaking started alliance={myAid} opponent={OpponentAllianceId} war={war.WarId}");
        new WarInfoMessage(Device) { AllianceId = myAid }.Send();
    }
}

internal class CancelWarMatchmakingMessage : Message
{
    public CancelWarMatchmakingMessage(Device device, Reader reader) : base(device, reader) { }

    internal override void Decode() { }

    internal override void Process()
    {
        Logger.Write("[War] matchmaking cancelled");
    }
}
