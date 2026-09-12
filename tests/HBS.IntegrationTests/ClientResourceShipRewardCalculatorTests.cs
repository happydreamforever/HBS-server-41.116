using UCS.Logic.Manager;
using Xunit;

namespace HBS.IntegrationTests;

public sealed class ClientResourceShipRewardCalculatorTests
{
	[Fact]
	public void Rank_loader_preserves_client_row_indices_and_values()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "csv", "ranks.csv");

		IReadOnlyList<ClientDailyRankReward> ranks =
			ClientResourceShipRewardCalculator.LoadDailyRanks(path);

		Assert.Equal(36, ranks.Count);
		Assert.Equal((0, 0, 1, 700),
			(ranks[0].RankIndex, ranks[0].VictoryPoints, ranks[0].Diamond, ranks[0].Gold));
		Assert.Equal((35, 2000, 13, 1250000),
			(ranks[35].RankIndex, ranks[35].VictoryPoints, ranks[35].Diamond, ranks[35].Gold));
	}

	[Fact]
	public void Daily_reward_matches_client_rank_27_golden_vector()
	{
		ClientDailyRankReward rank27 = new(
			RankIndex: 26,
			VictoryPoints: 1000,
			Diamond: 10,
			Gold: 850000,
			Wood: 400000,
			Stone: 400000,
			Iron: 400000,
			CommonPiece: 0,
			RarePiece: 8,
			Intel: 3,
			Ticket: 1);

		ClientDailyRewardResult result =
			ClientResourceShipRewardCalculator.CreateDailyReward(
				new[] { rank27 },
				victoryPoints: 1000,
				shipCap: 12345,
				new ClientRewardUnlocks(1, 1, true));

		Assert.Equal(
			new[]
			{
				new ClientRewardCard(3000012, 8),       // Rare Fire
				new ClientRewardCard(3000002, 400000),  // Wood
				new ClientRewardCard(3000000, 10)       // Diamonds
			},
			result.Cards);
		Assert.Equal(3, result.Intel);
		Assert.Equal(1, result.Tickets);
		Assert.Equal(-160342444, result.FinalRandomState);
	}

	[Fact]
	public void Daily_reward_removes_locked_resources_before_random_draws()
	{
		ClientDailyRankReward rank1 = new(
			RankIndex: 0,
			VictoryPoints: 0,
			Diamond: 1,
			Gold: 700,
			Wood: 320,
			Stone: 140,
			Iron: 70,
			CommonPiece: 1,
			RarePiece: 0,
			Intel: 1,
			Ticket: 1);

		ClientDailyRewardResult result =
			ClientResourceShipRewardCalculator.CreateDailyReward(
				new[] { rank1 },
				victoryPoints: 0,
				shipCap: 0,
				new ClientRewardUnlocks(0, 0, false));

		Assert.Equal(
			new[]
			{
				new ClientRewardCard(3000002, 320),
				new ClientRewardCard(3000001, 700),
				new ClientRewardCard(3000000, 1)
			},
			result.Cards);
	}

	[Fact]
	public void Coop_reward_matches_client_retry_and_amount_golden_vector()
	{
		ClientCoopRewardResult result =
			ClientResourceShipRewardCalculator.CreateCoopReward(
				score: 170,
				shipSeed: 2,
				coopMultiplierPercent: 67,
				new ClientRewardUnlocks(1, 1, true),
				new ClientNpcLoot(0, 0, 0, 0),
				ClientCoopRewardParameters.Version30125);

		Assert.Equal(
			new[]
			{
				new ClientRewardCard(3000000, 14),
				new ClientRewardCard(3000003, 6834),
				new ClientRewardCard(3000002, 6834)
			},
			result.Cards);
		Assert.Equal(1640474625, result.FinalRandomState);
	}

	[Fact]
	public void Coop_reward_accepts_candidate_21_after_twenty_duplicate_retries()
	{
		ClientCoopRewardParameters onlyDiamonds = new(
			DiamondProbability: 1,
			DiamondParameter1: 40000,
			DiamondParameter2: 500,
			ResourceProbability: 0,
			ResourceParameter1: 10,
			ResourceParameter2: 600);

		ClientCoopRewardResult result =
			ClientResourceShipRewardCalculator.CreateCoopReward(
				score: 10,
				shipSeed: 0,
				coopMultiplierPercent: 100,
				new ClientRewardUnlocks(1, 1, true),
				new ClientNpcLoot(0, 0, 0, 0),
				onlyDiamonds);

		Assert.Equal(
			new[]
			{
				new ClientRewardCard(3000000, 1),
				new ClientRewardCard(3000000, 1),
				new ClientRewardCard(3000000, 1)
			},
			result.Cards);
		Assert.Equal(2055043990, result.FinalRandomState);
	}
}
