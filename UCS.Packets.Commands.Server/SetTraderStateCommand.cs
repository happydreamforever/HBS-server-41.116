using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

// LogicSetTraderStateCommand, server command type 18. The 30.125 client derives
// the Trader state from these two timestamps and a clock it computes itself;
// there is no state integer on the wire:
//
//   state = startUnixSeconds != -1 && endUnixSeconds != -1
//           && now >= startUnixSeconds && now < endUnixSeconds ? 2 : 1
//
// (-1 in either timestamp is the client's "no visit" sentinel and forces state 1.)
//
// State 2 spawns the Trader submarine (reward type 3) at (67,12) and opens the
// real Trader screen, so the window has to contain the client's clock for the
// Trader to be usable - and that clock is not the server's: TraderService widens
// the two timestamps to the whole positive int range for exactly that reason.
// offerDataId is the offers table global id of the active set, 54000000 + set
// (the client resolves it with LogicDataTables::getTable(54)->getItemById and
// keeps the item as the manager's current offer). Everything after commandType is
// command Data; the trailing forceExecute byte belongs to
// AvailableServerCommandMessage (24111).
internal class SetTraderStateCommand : Command
{
	internal int ServerCommandId = 123;

	internal int StartUnixSeconds;

	internal int EndUnixSeconds;

	internal int OfferDataId = -1;

	public SetTraderStateCommand(Device Device)
		: base(Device)
	{
		Identifier = 18;
	}

	internal override void Encode()
	{
		Data.AddInt(ServerCommandId);
		base.Encode();
		Data.AddInt(StartUnixSeconds);
		Data.AddInt(EndUnixSeconds);
		Data.AddInt(OfferDataId);
	}
}
