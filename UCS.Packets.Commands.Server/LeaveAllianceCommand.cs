using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

// LogicLeaveAllianceCommand (commandType 2). Wire: LogicLong allianceId, Int id (the
// client asserts != -1), Int executeSubTick. On the client it clears the avatar's
// alliance iff avatar.allianceId == allianceId. Sent via AvailableServerCommandMessage
// so the leaver/kicked player's LogicClientAvatar actually drops the alliance (otherwise
// the client keeps thinking it is in a force and refuses to join another).
internal class LeaveAllianceCommand : Command
{
	internal long AllianceId;

	public LeaveAllianceCommand(Device Device)
		: base(Device)
	{
		Identifier = 2;
	}

	public LeaveAllianceCommand(Reader Reader, Device Device, int Identifier)
		: base(Reader, Device, Identifier)
	{
		base.Identifier = 2;
	}

	internal override void Decode()
	{
		AllianceId = Reader.ReadInt64();
		base.Decode();
	}

	internal override void Encode()
	{
		Data.AddLong(AllianceId);
		Data.AddInt(123); // LogicServerCommand id (must be != -1)
		base.Encode();
	}
}
