using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

// LogicSetTraderStateCommand, server command type 18. The 30.125 client derives
// the Trader state from these two timestamps and its synchronized server time;
// there is no state integer on the wire:
//
//   state = startUnixSeconds <= now && now < endUnixSeconds ? 2 : 1
//
// State 2 spawns the Trader submarine (reward type 3) at (67,12) and opens the
// real Trader screen, so the window has to contain the client's clock for the
// Trader to be usable. offerDataId is the offers table global id of the active
// set, 55000000 + set. Everything after commandType is command Data; the trailing
// forceExecute byte belongs to AvailableServerCommandMessage (24111).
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
