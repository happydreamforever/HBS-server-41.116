using System;
using UCS.Logic.Clan.StreamEntry.Entries;

namespace UCS.Packets.Messages.Server;

internal class CommandFeedback : Message
{
	internal string FeedbackMessage;

	internal string SenderName = "⟦BOT⟧ Bebean";

	public CommandFeedback(Device client)
		: base(client)
	{
		Identifier = 24312;
	}

	internal override void Encode()
	{
		ChatStreamEntry chatStreamEntry = new ChatStreamEntry();
		chatStreamEntry.ChatMessage = FeedbackMessage;
		chatStreamEntry.EntryID = DateTime.UtcNow.Ticks;
		chatStreamEntry.SenderLevel = 65;
		chatStreamEntry.SenderName = SenderName;
		chatStreamEntry.SenderRole = 3;
		Data.AddRange(chatStreamEntry.Encode);
	}
}
