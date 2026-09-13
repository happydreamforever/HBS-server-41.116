using System.Threading;
using UCS.Helpers.List;

namespace UCS.Packets.Commands.Server;

/// <summary>
/// Trader commands 17 and 18 put the LogicServerCommand header before their payload.
/// HBS's generic Command base only knows executeSubTick, so encode it explicitly here.
/// </summary>
internal abstract class TraderServerCommand : Command
{
	internal int ServerCommandId;

	protected TraderServerCommand(Device device, int identifier)
		: base(device)
	{
		Identifier = identifier;
	}

	protected void EncodeServerHeader()
	{
		Data.AddInt(ServerCommandId);
		Data.AddInt(ExecuteSubTick);
	}
}

internal static class TraderServerCommandId
{
	private static int _next;

	internal static int Next()
	{
		int value = Interlocked.Increment(ref _next);
		if (value > 0)
		{
			return value;
		}
		Interlocked.Exchange(ref _next, 1);
		return 1;
	}
}
