using UCS.Helpers.Binary;
using UCS.Logic.Manager;

namespace UCS.Packets.Commands.Client;

// LogicUseTraderTicketCommand, client command type 529. The body is a bare
// LogicCommand: only executeSubTick. The client sends no slot, seed, cost or
// category -- it has already deducted its own free opening or three Tickets
// predictively and marked a pending reward timestamp, so the server decides the
// crate and answers with server command 17.
//
// Registering this type matters as much as handling it: ExecuteCommandsMessage
// walks the batch by reading each command's declared body, and an unregistered
// type would leave its bytes in the stream and misalign every command after it.
internal class UseTraderTicketCommand : Command
{
	public UseTraderTicketCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		base.Decode();
	}

	internal override void Process()
	{
		TraderService.OpenCrate(Device);
	}
}
