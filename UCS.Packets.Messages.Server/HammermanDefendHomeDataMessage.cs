using System;
using Newtonsoft.Json;
using UCS.Helpers.List;
using UCS.Logic.Enums;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

// Trailer +0x50 becomes LogicLevel+0x110 and selects the native event AI.
internal class HammermanDefendHomeDataMessage : Message
{
    internal HammermanArmyPredictor.Fleet Fleet;
    private bool encoded;

    public HammermanDefendHomeDataMessage(Device device) : base(device) { Identifier = 24107; }

    internal override void Encode()
    {
        if (encoded) return;
        var avatar = Device.Player.Avatar;
        avatar.homeBaseManager.ProcessHomeBase();
        avatar.CalculateAvatarExp();
        avatar.refreshTrapLevel();
        Data.AddInt(0);
        Data.AddLong(DateTime.UtcNow.Ticks);
        Data.AddString(avatar.Layout);
        Data.AddCompressed(avatar.homeBaseManager.jsonObject.ToString(Formatting.None));
        Data.AddRange(avatar.EncodeHammermanBattleAvatar());
        Data.AddRange(avatar.EncodeHammermanBattleAvatar(Fleet));
        Data.AddInt(1); // loadDirectAttackState, patched to start the defence AI
        Data.AddInt(0);
        Data.AddInt(-1); // no attacked island / PvP tile
        Data.AddInt(0);
        Data.AddInt(HammermanLiveDefence.Marker | avatar.HammermanStage); // message +0x50 -> LogicLevel +0x110
        Data.AddInt(ClientTimeManager.GetClientUnixTime(avatar.UserID)); // message +0x54 -> LogicGameMode +0x28
        Data.AddInt(0);
        Data.AddInt(0);
        Device.PlayerState = State.IN_BATTLE;
        encoded = true; // Send invokes Encode again; retain the pre-charge snapshot.
    }
}
