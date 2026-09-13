using System;
using System.Collections.Generic;
using UCS.Helpers.List;
using UCS.Logic.Trader;

namespace UCS.Packets.Commands.Server;

/// <summary>Server command 17: the complete authoritative crate reward list.</summary>
internal sealed class TraderRewardsCommand : TraderServerCommand
{
	private readonly IReadOnlyList<TraderRewardPair> _rewards;

	internal int RewardVisualizationType;
	internal int RewardCategory = -1;

	internal TraderRewardsCommand(Device device, IReadOnlyList<TraderRewardPair> rewards)
		: base(device, 17)
	{
		_rewards = rewards ?? throw new ArgumentNullException(nameof(rewards));
		if (_rewards.Count < 1 || _rewards.Count > 5)
		{
			throw new ArgumentOutOfRangeException(nameof(rewards), "Trader UI supports one through five rewards.");
		}
	}

	internal override void Encode()
	{
		EncodeServerHeader();
		Data.AddInt(_rewards.Count);
		foreach (TraderRewardPair reward in _rewards)
		{
			if (reward.ResourceGlobalId < 3000000 || reward.ResourceGlobalId > 3000023 || reward.Amount < 0)
			{
				throw new InvalidOperationException("Invalid Trader reward pair.");
			}
			Data.AddInt(reward.ResourceGlobalId);
			Data.AddInt(reward.Amount);
		}
		Data.AddInt(RewardVisualizationType);
		Data.AddInt(RewardCategory);
	}
}
