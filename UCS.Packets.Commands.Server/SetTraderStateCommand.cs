using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

/// <summary>Server command 18: start, end, and canonical offer data ID.</summary>
internal sealed class SetTraderStateCommand : TraderServerCommand
{
	internal int StartUnixSeconds;
	internal int EndUnixSeconds;
	internal int OfferDataId;

	internal SetTraderStateCommand(Device device)
		: base(device, 18)
	{
	}

	internal override void Encode()
	{
		EncodeServerHeader();
		Data.AddInt(StartUnixSeconds);
		Data.AddInt(EndUnixSeconds);
		Data.AddInt(OfferDataId);
	}
}
