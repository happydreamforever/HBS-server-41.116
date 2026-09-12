using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class MarkHeroSeenCommand : Command
{
	internal int UnknownValue;

	internal int CharacterID;

	public MarkHeroSeenCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		UnknownValue = Reader.ReadInt32();
		CharacterID = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"UnknownValue -> {UnknownValue}");
		Logger.WriteDebug($"CharacterID -> {CharacterID}");
	}
}
