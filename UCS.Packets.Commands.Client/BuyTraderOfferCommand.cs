using UCS.Helpers.Binary;
using UCS.Core;
using UCS.Logic.Trader;

namespace UCS.Packets.Commands.Client;

/// <summary>Client command 587: executeSubTick followed by zero-based offer slot.</summary>
internal sealed class BuyTraderOfferCommand : Command
{
	internal int SlotIndex;

	public BuyTraderOfferCommand(Reader reader, Device device, int identifier)
		: base(reader, device, identifier)
	{
		Identifier = 587;
	}

	internal override void Decode()
	{
		base.Decode();
		SlotIndex = Reader.ReadInt32();
	}

	internal override void Process()
	{
		if (!TraderService.TryBuyOffer(Device, SlotIndex, out string reason))
		{
			Logger.WriteWarning($"BuyTraderOfferCommand rejected: slot={SlotIndex}, reason={reason}");
		}
	}
}
