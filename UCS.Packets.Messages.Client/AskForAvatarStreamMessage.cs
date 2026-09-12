using UCS.Core;
using UCS.Core.Network;
using UCS.Helpers.Binary;
using UCS.Packets.Messages.Server;

namespace UCS.Packets.Messages.Client;

internal class AskForAvatarStreamMessage : Message
{
	internal long StreamType;

	public AskForAvatarStreamMessage(Device device, Reader reader)
		: base(device, reader)
	{
	}

	internal override void Decode()
	{
		StreamType = Reader.ReadInt32();
	}

	internal override void Process()
	{
		Logger.WriteDebug($"AskForAvatarStreamMessage.StreamType -> {StreamType}");
		new AvatarStreamMessage(Device)
		{
			StreamType = StreamType
		}.Send();
	}
}
