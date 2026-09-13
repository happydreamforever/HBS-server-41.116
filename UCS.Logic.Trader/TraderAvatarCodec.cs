using System.Collections.Generic;
using UCS.Logic.DataSlots;

namespace UCS.Logic.Trader;

/// <summary>
/// Encodes LogicAvatar's final counted custom-commodity list. The inspected HBS wrote
/// two raw pairs without the required count; this method fixes that existing framing
/// error and appends the Trader commodity slots used by the 30.125 client.
/// </summary>
internal static class TraderAvatarCodec
{
	internal static List<byte> EncodeCustomCommodities(ClientAvatar avatar)
	{
		TraderPlayerState state = avatar.Trader ??= new TraderPlayerState();
		state.Normalize();

		List<DataSlot> slots = new List<DataSlot>(31)
		{
			new DataSlot(17000014, avatar.m_vScore),
			new DataSlot(17000022, avatar.Commodity_SelectedHero),
			new DataSlot(17000023, state.GeneralRewardIndex),
			new DataSlot(17000024, state.PendingRewardSeed),
			new DataSlot(17000025, state.PendingRewardTicketCost),
			new DataSlot(17000026, state.FreeRewardCount),
			new DataSlot(17000027, state.OfferTimeUpdated),
			new DataSlot(17000028, state.OfferPurchasesMade[0]),
			new DataSlot(17000029, state.OfferPurchasesMade[1]),
			new DataSlot(17000030, state.OfferPurchasesMade[2]),
			new DataSlot(17000031, state.OfferHqLevel)
		};

		for (int category = 0; category < state.CategoryRewardIndices.Length; category++)
		{
			slots.Add(new DataSlot(17000032 + category, state.CategoryRewardIndices[category]));
		}

		return slots.EncodeDataSlotList();
	}
}
