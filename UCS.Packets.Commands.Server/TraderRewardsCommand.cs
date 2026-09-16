using System;
using System.Collections.Generic;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

// LogicTraderRewardsCommand, server command type 17. This is the answer to a crate
// opening (client command 529) and the only way a crate's contents reach the
// client. The 30.125 client validates the whole list before crediting anything:
// every global id must resolve to resource data (type 2) and every amount must be
// nonnegative, otherwise the complete command is rejected. With rewardCategory -1
// it also clears the pending crate seed and bumps the general reward index.
//
// The reward screen lays out one card per pair and shows at most five, so a crate
// should carry one to five pairs. There is deliberately no category-name string on
// this wire: the decoder never reads that member and a string here would shift the
// trailing forceExecute byte.
internal class TraderRewardsCommand : Command
{
	internal int ServerCommandId = 123;

	internal int RewardVisualizationType;

	internal int RewardCategory = -1;

	internal List<int> ResourceGlobalIds = new List<int>();

	internal List<int> Amounts = new List<int>();

	public TraderRewardsCommand(Device Device)
		: base(Device)
	{
		Identifier = 17;
	}

	internal override void Encode()
	{
		Data.AddInt(ServerCommandId);
		base.Encode();
		int count = Math.Min(ResourceGlobalIds.Count, Amounts.Count);
		Data.AddInt(count);
		for (int i = 0; i < count; i++)
		{
			Data.AddInt(ResourceGlobalIds[i]);
			Data.AddInt(Amounts[i]);
		}
		Data.AddInt(RewardVisualizationType);
		Data.AddInt(RewardCategory);
	}
}
