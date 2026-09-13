using UCS.Logic.Manager;
using Xunit;

namespace HBS.IntegrationTests;

public sealed class ClientCoopRewardCalculatorTests
{
	[Fact]
	public void Matches_documented_seed_two_vector()
	{
		CoopRewardResult result = ClientCoopRewardCalculator.Create(
			score: 170,
			shipSeed: 2,
			coopMultiplierPercent: 67,
			new CoopRewardUnlocks(1, 1),
			CoopNpcLoot.Zero,
			CoopRewardParameters.Version30125);

		Assert.Equal(
			new[]
			{
				new CoopRewardCard(3000000, 14),
				new CoopRewardCard(3000003, 6834),
				new CoopRewardCard(3000002, 6834)
			},
			result.Cards);
		Assert.Equal(1640474625, result.FinalRandomState);
	}

	[Fact]
	public void Matches_hq21_3471934_captured_ship()
	{
		CoopRewardResult result = ClientCoopRewardCalculator.Create(
			score: 170,
			shipSeed: 736627,
			coopMultiplierPercent: 67,
			new CoopRewardUnlocks(1, 1),
			CoopNpcLoot.Zero,
			CoopRewardParameters.Version30125);

		Assert.Equal(
			new[]
			{
				new CoopRewardCard(3000000, 14),
				new CoopRewardCard(3000002, 6834),
				new CoopRewardCard(3000004, 6834)
			},
			result.Cards);
		Assert.Equal(-948784299, result.FinalRandomState);
	}

	[Fact]
	public void Never_rolls_locked_stone_or_iron()
	{
		for (int seed = -100; seed <= 100; seed++)
		{
			CoopRewardResult result = ClientCoopRewardCalculator.Create(
				score: 100,
				shipSeed: seed,
				coopMultiplierPercent: 100,
				new CoopRewardUnlocks(0, 0),
				CoopNpcLoot.Zero,
				CoopRewardParameters.Version30125);

			Assert.All(result.Cards, card =>
				Assert.Contains(card.ResourceGlobalId, new[] { 3000000, 3000001, 3000002 }));
		}
	}
}
