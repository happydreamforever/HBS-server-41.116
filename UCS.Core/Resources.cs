using System;
using UCS.Core.Network;
using UCS.Helpers;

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
		// Validate the certificate before initializing databases or listeners.
		GameTlsOptions tls = GameTlsOptions.Load(ConfigurationManager.AppSettings);
		try
		{
			Loader = new Loader();
			Random = new Random();
			Gateway = new Gateway(tls);
		}
		catch
		{
			tls.Dispose();
			throw;
		}
		DatabaseManager = new DatabaseManager();
		ReadyNotifier = new ReadyNotifier();
		ReadyNotifier.Start(int.Parse(Utils.ParseConfigString("ReadyNotifierPort", "9877")));
		AdminChatNotifier = new AdminChatNotifier(int.Parse(Utils.ParseConfigString("AdminChatNotifierPort", "9878")));
		AdminChatNotifier.Start();
	}
}
