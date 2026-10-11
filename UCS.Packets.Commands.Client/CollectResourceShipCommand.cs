using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Logic.Manager;

namespace UCS.Packets.Commands.Client;

// Command 534. The client encodes the resource-ship object id and the picked
// card first, then the base command's execute sub tick (encode 0x2af702).
// rewardtype=2 ships are claimed by CoopRewardShipService, which regenerates
// the same three cards the client built from the ship JSON, grants the picked
// one, removes the ship token, and persists.
internal class CollectResourceShipCommand : Command
{
	internal int ResourceShipObjectId;
	internal int ChoiceIndex;

	public CollectResourceShipCommand(Reader reader, Device device, int id)
		: base(reader, device, id)
	{
	}

	internal override void Decode()
	{
		ResourceShipObjectId = Reader.ReadInt32();
		ChoiceIndex = Reader.ReadInt32();
		base.Decode(); // executeSubTick
	}

	internal override void Process()
	{
		CoopRewardCollectionStatus status = CoopRewardShipService.TryCollect(
			Device,
			ResourceShipObjectId,
			ChoiceIndex,
			out string failureReason);

		switch (status)
		{
			case CoopRewardCollectionStatus.Collected:
				return;
			case CoopRewardCollectionStatus.NotCoopShip:
				// The inspected run/HBS_src handler has no implementation for other
				// ship types. Retain the working daily/cargo branch here when merging
				// this file into a newer branch.
				Logger.WriteDebug(
					$"CollectResourceShipCommand: ship {ResourceShipObjectId} is not rewardtype 2");
				return;
			default:
				Logger.WriteDebug(
					$"CollectResourceShipCommand rejected: ship={ResourceShipObjectId} " +
					$"choice={ChoiceIndex} reason={failureReason}");
				return;
		}
	}
}
