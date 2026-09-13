using System.Buffers.Binary;
using UCS.Logic;
using UCS.Logic.Trader;
using UCS.Packets.Commands.Server;
using UCS.Packets.Messages.Server;
using Xunit;

namespace HBS.IntegrationTests;

public sealed class TraderServerTests
{
	[Fact]
	public void Offer_catalog_selects_highest_eligible_row_for_zero_based_slot_and_hq()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "csv", "offers.csv");
		TraderOfferCatalog catalog = TraderOfferCatalog.Load(path);

		TraderOfferRow hq12 = catalog.Resolve(3, 1, 11, _ => true)!;
		Assert.Equal(
			(1, 9, 2, 3000001, 100000, 3000002, 100000),
			(hq12.SlotIndex, hq12.MinimumHqLevel, hq12.PurchaseLimit,
			 hq12.CostResourceGlobalId, hq12.CostAmount,
			 hq12.RewardResourceGlobalId, hq12.RewardAmount));

		TraderOfferRow hq22 = catalog.Resolve(3, 1, 21, _ => true)!;
		Assert.Equal(
			(1, 22, 1, 3000001, 6000000, 3000022, 1),
			(hq22.SlotIndex, hq22.MinimumHqLevel, hq22.PurchaseLimit,
			 hq22.CostResourceGlobalId, hq22.CostAmount,
			 hq22.RewardResourceGlobalId, hq22.RewardAmount));
	}

	[Fact]
	public void Offer_catalog_skips_locked_rows_and_falls_back_within_the_same_set()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "csv", "offers.csv");
		TraderOfferCatalog catalog = TraderOfferCatalog.Load(path);

		TraderOfferRow row = catalog.Resolve(
			4,
			1,
			21,
			resourceId => resourceId != 3000003)!;

		Assert.Equal(
			(4, 3000000, 50, 3000002, 100000),
			(row.MinimumHqLevel, row.CostResourceGlobalId, row.CostAmount,
			 row.RewardResourceGlobalId, row.RewardAmount));
	}

	[Fact]
	public void State_command_and_24111_wrapper_have_the_exact_client_wire_shape()
	{
		SetTraderStateCommand command = new(null!)
		{
			ServerCommandId = 0x01020304,
			ExecuteSubTick = 0x05060708,
			StartUnixSeconds = 0x11121314,
			EndUnixSeconds = 0x21222324,
			OfferDataId = 55000009
		};
		AvailableServerCommandMessage message = new(null!)
		{
			server_command = command,
			ForceExecute = true
		};

		message.EncodePayload();

		Assert.Equal(25, message.Data.Count);
		Assert.Equal(
			new[] { 18, 0x01020304, 0x05060708, 0x11121314, 0x21222324, 55000009 },
			ReadBigEndianInts(message.Data.Take(24).ToArray()));
		Assert.Equal(1, message.Data[24]);
	}

	[Fact]
	public void Reward_command_encodes_every_pair_then_visualization_and_category()
	{
		TraderRewardsCommand command = new(
			null!,
			new[]
			{
				new TraderRewardPair(3000000, 7),
				new TraderRewardPair(3000023, 2)
			})
		{
			ServerCommandId = 9,
			ExecuteSubTick = 13,
			RewardVisualizationType = 0,
			RewardCategory = -1
		};

		command.Encode();

		Assert.Equal(
			new[] { 9, 13, 2, 3000000, 7, 3000023, 2, 0, -1 },
			ReadBigEndianInts(command.Data.ToArray()));
	}

	[Fact]
	public void Avatar_custom_commodity_block_is_counted_and_contains_all_trader_slots()
	{
		ClientAvatar avatar = new()
		{
			m_vScore = 42,
			Commodity_SelectedHero = 100,
			Trader = new TraderPlayerState
			{
				GeneralRewardIndex = 5,
				FreeRewardCount = 1,
				OfferPurchasesMade = new[] { 1, 2, 3 }
			}
		};

		int[] encoded = ReadBigEndianInts(TraderAvatarCodec.EncodeCustomCommodities(avatar).ToArray());

		Assert.Equal(63, encoded.Length);
		Assert.Equal(31, encoded[0]);
		Assert.Equal((17000014, 42), (encoded[1], encoded[2]));
		Assert.Equal((17000022, 100), (encoded[3], encoded[4]));
		Assert.Equal((17000023, 5), (encoded[5], encoded[6]));
		Assert.Equal((17000026, 1), (encoded[11], encoded[12]));
		Assert.Equal((17000028, 1), (encoded[15], encoded[16]));
		Assert.Equal((17000029, 2), (encoded[17], encoded[18]));
		Assert.Equal((17000030, 3), (encoded[19], encoded[20]));
		Assert.Equal(17000051, encoded[^2]);
	}

	private static int[] ReadBigEndianInts(byte[] bytes)
	{
		Assert.Equal(0, bytes.Length % sizeof(int));
		int[] values = new int[bytes.Length / sizeof(int)];
		for (int i = 0; i < values.Length; i++)
		{
			values[i] = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(i * sizeof(int), sizeof(int)));
		}
		return values;
	}
}
