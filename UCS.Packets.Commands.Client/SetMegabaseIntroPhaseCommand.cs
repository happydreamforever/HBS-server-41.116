using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client;

internal class SetMegabaseIntroPhaseCommand : Command
{
	internal int UnknownValue1;

	internal int UnknownValue2;

	internal new int ExecuteSubTick;

	public SetMegabaseIntroPhaseCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		UnknownValue1 = Reader.ReadInt32();
		UnknownValue2 = Reader.ReadInt32();
		ExecuteSubTick = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"UnknownValue1 -> {UnknownValue1}");
		Logger.WriteDebug($"UnknownValue2 -> {UnknownValue2}");
		Logger.WriteDebug($"ExecuteSubTick -> {ExecuteSubTick}");
	}
}
