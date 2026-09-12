using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

// LogicAllianceSettingsChangedCommand (commandType 4). Wire: LogicLong allianceId,
// Int badge, Int id (!= -1), Int executeSubTick. On the client it updates the avatar's
// alliance badge iff avatar.allianceId == allianceId and fires the allianceSettingsChanged
// game-listener callback (refreshes the alliance UI). Sent to every online member after a
// leader edits the force so their view reflects the change without a relog.
internal class AllianceSettingsChangedCommand : Command
{
	internal long AllianceId;

	internal int Badge;

	public AllianceSettingsChangedCommand(Device Device)
		: base(Device)
	{
		Identifier = 4;
	}

	public AllianceSettingsChangedCommand(Reader Reader, Device Device, int Identifier)
		: base(Reader, Device, Identifier)
	{
		base.Identifier = 4;
	}

	internal override void Decode()
	{
		AllianceId = Reader.ReadInt64();
		Badge = Reader.ReadInt32();
		base.Decode();
	}

	internal override void Encode()
	{
		Data.AddLong(AllianceId);
		Data.AddInt(Badge);
		Data.AddInt(123); // LogicServerCommand id (must be != -1)
		base.Encode();
	}
}
