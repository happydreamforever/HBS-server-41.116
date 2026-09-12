using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

// LogicJoinAllianceCommand (commandType 1). Wire: LogicLong allianceId, String name,
// Int badge, Bool isLeader, Int id (!= -1), Int executeSubTick. On the client it sets the
// avatar's alliance id/name/badge/role. Sent via AvailableServerCommandMessage when a
// player joins so the client immediately knows it is in the force (without relying on the
// next OwnHomeData / a relog).
internal class JoinAllianceCommand : Command
{
	internal long AllianceId;

	internal string AllianceName = "";

	internal int Badge;

	internal bool IsLeader;

	public JoinAllianceCommand(Device Device)
		: base(Device)
	{
		Identifier = 1;
	}

	public JoinAllianceCommand(Reader Reader, Device Device, int Identifier)
		: base(Reader, Device, Identifier)
	{
		base.Identifier = 1;
	}

	internal override void Decode()
	{
		AllianceId = Reader.ReadInt64();
		AllianceName = Reader.ReadString();
		Badge = Reader.ReadInt32();
		IsLeader = Reader.ReadBoolean();
		base.Decode();
	}

	internal override void Encode()
	{
		Data.AddLong(AllianceId);
		Data.AddString(AllianceName);
		Data.AddInt(Badge);
		Data.AddBool(IsLeader);
		Data.AddInt(123); // LogicServerCommand id (must be != -1)
		base.Encode();
	}
}
