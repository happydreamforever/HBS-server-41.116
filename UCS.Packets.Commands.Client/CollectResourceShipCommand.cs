using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Logic.Manager;

namespace UCS.Packets.Commands.Client;

/// <summary>
/// Replacement for the logging-only command in the inspected HBS snapshot.
/// If a newer branch already handles daily/cargo ships, keep those branches and
/// call CoopRewardShipService.TryCollect for rewardtype=2 before them.
/// </summary>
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
