using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client.Battle;

internal class CastSpellCommand : Command
{
	internal int value1;

	internal int value2;

	internal int SpellID;

	internal new int ExecuteSubTick;

	public CastSpellCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		value1 = Reader.ReadInt32();
		value2 = Reader.ReadInt32();
		SpellID = Reader.ReadInt32();
		ExecuteSubTick = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"value1 -> {value1}");
		Logger.WriteDebug($"value2 -> {value2}");
		Logger.WriteDebug($"SpellID -> {SpellID}");
		Logger.WriteDebug($"ExecuteSubTick -> {ExecuteSubTick}");
	}
}
