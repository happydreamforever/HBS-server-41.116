using UCS.Logic.Manager;
using Xunit;

namespace HBS.IntegrationTests;

public sealed class ClientLogicRandomTests
{
	[Fact]
	public void Matches_client_golden_vector_for_daily_reward_seed()
	{
		ClientLogicRandom random = new(13151);

		Assert.Equal(2, random.Rand(4));
		Assert.Equal(-888021718, random.State);
		Assert.Equal(2, random.Rand(5));
		Assert.Equal(-433599632, random.State);
		Assert.Equal(0, random.Rand(4));
		Assert.Equal(-160342444, random.State);
	}

	[Fact]
	public void Zero_seed_is_remapped_only_on_first_advance()
	{
		ClientLogicRandom random = new(0);

		Assert.Equal(0, random.State);
		Assert.Equal(3, random.Rand(4));
		Assert.Equal(253983, random.State);
		Assert.Equal(4, random.Rand(5));
		Assert.Equal(-66585089, random.State);
		Assert.Equal(3, random.Rand(4));
		Assert.Equal(1958451267, random.State);
	}

	[Fact]
	public void Nonpositive_bound_does_not_advance_but_bound_one_does()
	{
		ClientLogicRandom random = new(0);

		Assert.Equal(0, random.Rand(0));
		Assert.Equal(0, random.Rand(-1));
		Assert.Equal(0, random.State);

		Assert.Equal(0, random.Rand(1));
		Assert.Equal(253983, random.State);
	}

	[Fact]
	public void SetSeed_stores_value_verbatim()
	{
		ClientLogicRandom random = new(123);

		random.SetSeed(0);

		Assert.Equal(0, random.State);
		Assert.Equal(253983, ClientLogicRandom.Iterate(random.State));
	}

	[Theory]
	[InlineData(-1, 253983, 253983)]
	[InlineData(int.MinValue, 2146975744, -2146975744)]
	[InlineData(int.MaxValue, 2147213281, -2147213281)]
	public void Matches_signed_boundary_vectors(int seed, int expectedValue, int expectedState)
	{
		ClientLogicRandom random = new(seed);

		Assert.Equal(expectedValue, random.Rand(int.MaxValue));
		Assert.Equal(expectedState, random.State);
	}
}
