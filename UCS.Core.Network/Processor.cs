using System;
using UCS.Packets;

namespace UCS.Core.Network;

internal static class Processor
{
	internal static void Recept(this Message Message)
	{
		Message.Decrypt();
		Message.Decode();
		Message.Process();
	}

	internal static void Send(this Message Message)
	{
		try
		{
			lock (Message.Device.SendSyncRoot)
			{
				Message.Encode();
				Message.Encrypt();
				Resources.Gateway.Send(Message);
				Logger.Write($"{Message.GetType().ToString()} ({Message.Identifier})  has been sent.");
			}
			Message.Process();
			Message.AfterSend();
		}
		catch (Exception ex)
		{
			Logger.Write($"[Processor] failed to send {Message.GetType()} ({Message.Identifier}): {ex.GetType().Name}: {ex.Message}");
			Logger.Write($"[Processor] stack: {ex.StackTrace}");
		}
	}

	internal static Command Handle(this Command Command)
	{
		Command.Encode();
		return Command;
	}
}
