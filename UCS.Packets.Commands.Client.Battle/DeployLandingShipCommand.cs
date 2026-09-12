using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client.Battle;

internal class DeployLandingShipCommand : Command
{
	internal int value1;

	internal int value2;

	internal int Always28000000;

	internal int BoatIndex;

	internal new int ExecuteSubTick;

	public DeployLandingShipCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		value1 = Reader.ReadInt32();
		value2 = Reader.ReadInt32();
		Always28000000 = Reader.ReadInt32();
		BoatIndex = Reader.ReadInt32();
		ExecuteSubTick = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"value1 -> {value1}");
		Logger.WriteDebug($"value2 -> {value2}");
		Logger.WriteDebug($"Always28000000 -> {Always28000000}");
		Logger.WriteDebug($"BoatIndex -> {BoatIndex}");
		Logger.WriteDebug($"ExecuteSubTick -> {ExecuteSubTick}");
	}
}
