using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Commands.Client;

internal class AttackPlayerCommand : Command
{
	internal long TargetPlayerID;

	public AttackPlayerCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		ExecuteSubTick = Reader.ReadInt32();
		TargetPlayerID = Reader.ReadInt64();
	}

	internal override void Process()
	{
		Logger.Write($"[AttackPlayer] target={TargetPlayerID} attacker={Device.Player.Avatar.UserID}");
		new EnemyHomeDataMessage(Device)
		{
			EnemyPlayerID = TargetPlayerID
		}.Send();
	}
}
