using System.Collections.Generic;
using UCS.Logic.Manager;
using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

// Live coop-spectate server pushes. Wire shapes are the client's decodes
// (libg 30.125): LiveReplayHeaderMessage::decode 0x31f8c9,
// LiveReplayDataMessage::decode 0x31f619, LiveReplayFailedMessage::decode
// 0x31f7d5. Commands are raw [int type][fields] — no length prefix — in the
// exact bytes ExecuteCommandsMessage captured from the attacker.
internal class LiveReplayHeaderMessage : Message
{
	internal string HeaderJson;
	internal int InitialStreamEndSubtick;

	// No getter exists for this field in libg (msg+0x3c); the 24118 receive
	// case loads it to a register beside the initial subtick and carries it
	// into the live-replay mode entry. Sending the stream end for both keeps
	// the client's lead computation zero-extra.
	internal int ModeStartSubtick;

	internal List<CoopSpectateManager.RawCommand> Commands = new List<CoopSpectateManager.RawCommand>();

	public LiveReplayHeaderMessage(Device client)
		: base(client)
	{
		Identifier = 24118;
	}

	internal override void Encode()
	{
		// Native 30.125 decode: optional present flag, then the compressible
		// string's compressed flag. ByteStream::readBoolean (0x39ec34) packs
		// these into bits 0/1 of ONE byte. 0x03 selects the compressed blob
		// path in LogicCompressibleString::decode (0x2fa84c). Separate bool
		// bytes (01 00 01) select the plain-string path and shift the length.
		Data.AddOptionalCompressed(HeaderJson);
		Data.AddInt(InitialStreamEndSubtick);
		Data.AddInt(ModeStartSubtick);
		Data.AddInt(Commands?.Count ?? 0);
		AppendCommands(Data, Commands);
	}

	// Shared by 24118 and 24119: commands have NO length prefix on the wire —
	// the client's shared LogicCommand decoder (0x189684) reads [int type]
	// then dispatches the remaining fields by type, exactly like the server's
	// own ExecuteCommandsMessage decode loop.
	internal static void AppendCommands(List<byte> data, List<CoopSpectateManager.RawCommand> commands)
	{
		if (commands == null)
		{
			return;
		}
		foreach (CoopSpectateManager.RawCommand command in commands)
		{
			data.AddInt(command.Type);
			if (command.Payload != null && command.Payload.Length > 0)
			{
				data.AddRange(command.Payload);
			}
		}
	}
}

internal class LiveReplayDataMessage : Message
{
	internal int StreamEndSubtick;

	internal List<CoopSpectateManager.RawCommand> Commands = new List<CoopSpectateManager.RawCommand>();

	public LiveReplayDataMessage(Device client)
		: base(client)
	{
		Identifier = 24119;
	}

	internal override void Encode()
	{
		Data.AddInt(StreamEndSubtick);
		Data.AddInt(Commands?.Count ?? 0);
		LiveReplayHeaderMessage.AppendCommands(Data, Commands);
	}
}

internal class LiveReplayFailedMessage : Message
{
	// Client switch at 0x282ece: 1 = TID_LIVE_REPLAY_FAIL_NO_DATA_FOUND,
	// 2 = TID_LIVE_REPLAY_FAIL_NO_FREE_SLOTS, 0/other = GENERIC.
	public const int ReasonNoData = 1;
	public const int ReasonNoSlots = 2;
	public const int ReasonGeneric = 0;

	internal int Reason = ReasonGeneric;

	public LiveReplayFailedMessage(Device client)
		: base(client)
	{
		Identifier = 24127;
	}

	internal override void Encode()
	{
		Data.AddInt(Reason);
	}
}
