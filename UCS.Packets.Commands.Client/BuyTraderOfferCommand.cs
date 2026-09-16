using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Logic.Manager;

namespace UCS.Packets.Commands.Client;

// LogicBuyTraderOfferCommand, client command type 587. LogicResourceCostingCommand
// adds no extra wire fields in this build, so the body is executeSubTick followed
// by the zero-based shop slot (0..2).
//
// The client applies the purchase predictively and the server sends no reward
// command back; BuyOffer resolves the same offers.csv row from the persisted visit
// and mirrors the cost, the reward and the per-slot counter.
internal class BuyTraderOfferCommand : Command
{
	internal int Slot = -1;

	public BuyTraderOfferCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		base.Decode();
		Slot = Reader.ReadInt32();
	}

	internal override void Process()
	{
		if (Slot < 0 || Slot >= TraderOfferCatalog.SlotCount)
		{
			Logger.WriteWarning($"[Trader] client sent buy command for an invalid slot {Slot}.");
			return;
		}

		TraderService.BuyOffer(Device, Slot);
	}
}
