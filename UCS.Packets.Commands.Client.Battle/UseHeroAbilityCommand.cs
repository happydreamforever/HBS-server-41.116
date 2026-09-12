using UCS.Core;
using UCS.Helpers.Binary;

namespace UCS.Packets.Commands.Client.Battle;

internal class UseHeroAbilityCommand : Command
{
	internal new int ExecuteSubTick;

	public UseHeroAbilityCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
		ExecuteSubTick = base.Reader.ReadInt32();
	}

	internal override void Decode()
	{
	}

	internal override void Process()
	{
		Logger.WriteDebug($"ExecuteSubTick -> {ExecuteSubTick}");
	}
}
