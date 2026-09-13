using UCS.Helpers.Binary;
using UCS.Core;
using UCS.Logic.Trader;
using UCS.Packets.Commands.Server;

namespace UCS.Packets.Commands.Client;

/// <summary>Client command 529: executeSubTick only, for both free and paid crates.</summary>
internal sealed class UseTraderTicketCommand : Command
{
	public UseTraderTicketCommand(Reader reader, Device device, int identifier)
		: base(reader, device, identifier)
	{
		Identifier = 529;
	}

	internal override void Decode()
	{
		base.Decode();
	}

	internal override void Process()
	{
		if (!TraderService.TryOpenCrate(Device, out var rewards, out string reason))
		{
			Logger.WriteWarning($"UseTraderTicketCommand rejected: {reason}");
			return;
		}

		Device.SendServerCommand(new TraderRewardsCommand(Device, rewards)
		{
			ServerCommandId = TraderServerCommandId.Next(),
			ExecuteSubTick = ExecuteSubTick,
			RewardVisualizationType = 0,
			RewardCategory = -1
		});
	}
}
