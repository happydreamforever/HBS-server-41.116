using System;
using UCS.Core.Network;

namespace UCS.Core;

internal class Resources
{
	internal static Random Random;

	internal static Gateway Gateway;

	internal static DatabaseManager DatabaseManager;

	internal static Loader Loader;

	internal static ReadyNotifier ReadyNotifier;

	internal static AdminChatNotifier AdminChatNotifier;

	internal static void Initialize()
	{
		Loader = new Loader();
		Random = new Random();
		Gateway = new Gateway();
		DatabaseManager = new DatabaseManager();
		ReadyNotifier = new ReadyNotifier();
		ReadyNotifier.Start();
		AdminChatNotifier = new AdminChatNotifier(9878);
		AdminChatNotifier.Start();
	}
}
