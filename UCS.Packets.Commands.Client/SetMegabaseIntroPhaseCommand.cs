using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Logic;

namespace UCS.Packets.Commands.Client;

internal class SetMegabaseIntroPhaseCommand : Command
{
	// UV1 = the megabase_event tile (2563 = region 10, node 3); UV2 = the
	// intro phase key the client just reached (languageIndex*100 + phase —
	// live 10/17 walked 0 -> 100 -> 101 -> 102).
	internal int UnknownValue1;

	internal int UnknownValue2;

	internal new int ExecuteSubTick;

	public SetMegabaseIntroPhaseCommand(Reader Reader, Device Device, int ID)
		: base(Reader, Device, ID)
	{
	}

	internal override void Decode()
	{
		UnknownValue1 = Reader.ReadInt32();
		UnknownValue2 = Reader.ReadInt32();
		ExecuteSubTick = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.Write($"[Megabase] intro phase tile {UnknownValue1} -> key {UnknownValue2} (subtick {ExecuteSubTick})");
		// The client's LogicSetMegabaseIntroPhaseCommand::execute (0x2b4e91)
		// stores the key into megabase node+0x48 locally and mirrors it here;
		// PlayerMapItem::getMegabaseTutorialPhase (0x258655) reads that slot
		// on every map rebuild. Persist the key so the login blob (EncodeNode
		// node+0x48) re-arms the tutorial where the player left it — before
		// this the server dropped the command, the blob reset the node to
		// regionIndex (reads as phase 0), and the intro cinematic replayed on
		// every map open, freezing input around scout/explore map rebuilds.
		PlayerMapState playerMapState = Device.Player?.Avatar?.EnsurePlayerMapState();
		if (playerMapState == null)
		{
			return;
		}
		playerMapState.SetEventNodePhase(UnknownValue1, UnknownValue2);
		PlayerSaveMysqlMirror.Save(Device.Player);
	}
}
