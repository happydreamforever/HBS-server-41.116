using UCS.Core.Network;
using UCS.Helpers.List;
using UCS.Logic.Clan;

namespace UCS.Packets.Messages.Server;

// 24377 SabotageCostMessage: a single int32 the client stores at
// MessageManager+0x90 - the cost the sabotage button's availability gate
// compares against MessageManager+0x84 (intel). The MessageManager ctor never
// initializes +0x90, so a client that has not received this message compares
// intel against garbage and the button only ever toasts "not enough intel"
// (the dead-button root cause). The server must therefore push the current
// cost proactively - login, home return, scouting a coop base, op start - and
// again after every processed sabotage (the cost escalates per op).
internal class SabotageCostMessage : Message
{
	internal int SabotageCost;

	public SabotageCostMessage(Device client)
		: base(client)
	{
		Identifier = 24377;
	}

	internal static void SendCurrent(Device client)
	{
		Alliance alliance = AllianceManager.Get(client.Player.Avatar.AllianceId);
		new SabotageCostMessage(client)
		{
			SabotageCost = CoopMissionCatalog.GetSabotageCost(alliance?.CoopMission)
		}.Send();
	}

	internal override void Encode()
	{
		Data.AddInt(SabotageCost);
	}
}
