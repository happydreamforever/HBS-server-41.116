using System;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;
using UCS.Logic.Combat;
using UCS.Logic.Manager;

namespace UCS.Packets.Messages.Server;

// P3: Task Force war info. Reports the player's current war (if any) — opponent
// alliance, phase, score, remaining attacks. Wire format is a JSON blob in a
// string field because the exact binary format isn't decompiled; the client
// reads it via a test_values.json fallback path.
internal class WarInfoMessage : Message
{
    internal long AllianceId = 0L;

    public WarInfoMessage(Device client) : base(client)
    {
        Identifier = 24400;
    }

    internal override void Encode()
    {
        long aid = AllianceId != 0L ? AllianceId : Device.Player.Avatar.AllianceId;
        WarState war = WarManager.FindActiveWarForAlliance(aid);
        long myRemaining = 0;
        long opponentAlliance = 0;
        int myScore = 0, opponentScore = 0;
        WarPhase phase = WarPhase.Ended;
        if (war != null)
        {
            myRemaining = WarManager.RemainingAttacks(war, Device.Player.Avatar.UserID);
            opponentAlliance = (war.AllianceA == aid) ? war.AllianceB : war.AllianceA;
            phase = war.Phase;
            myScore = war.AllianceScores.GetOrZero(aid);
            opponentScore = war.AllianceScores.GetOrZero(opponentAlliance);
        }
        JObject body = new JObject
        {
            { "alliance_id", aid },
            { "has_war", war != null },
            { "war_id", war?.WarId ?? 0L },
            { "opponent_alliance_id", opponentAlliance },
            { "phase", phase.ToString() },
            { "my_score", myScore },
            { "opponent_score", opponentScore },
            { "my_attacks_remaining", myRemaining },
            { "war_end_utc", war == null ? "" : war.WarEnd.ToString("o") }
        };
        Data.AddString(body.ToString(Newtonsoft.Json.Formatting.None));
        Logger.Write($"[War] WarInfoMessage for alliance {aid} war={war?.WarId} phase={phase} myScore={myScore}");
    }
}
