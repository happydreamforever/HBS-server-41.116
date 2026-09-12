using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using UCS.Logic;
using UCS.Logic.Enums;

namespace UCS.Core.Events;

internal class EventsHandler
{
	internal delegate void EventHandler(Exits Type = Exits.CTRL_CLOSE_EVENT);

	internal static EventHandler EHandler;

	internal EventsHandler()
	{
		EHandler = (EventHandler)Delegate.Combine(EHandler, new EventHandler(Handler));
		if (Environment.OSVersion.Platform == PlatformID.Win32NT)
		{
			SetConsoleCtrlHandler(EHandler, Enabled: true);
		}
	}

	[DllImport("kernel32.dll")]
	private static extern bool SetConsoleCtrlHandler(EventHandler Handler, bool Enabled);

	internal void ExitHandler()
	{
		try
		{
			if (ResourcesManager.m_vInMemoryLevels.Count <= 0)
			{
				return;
			}
			Parallel.ForEach(ResourcesManager.m_vInMemoryLevels.Values.ToList(), delegate(Level _Player)
			{
				if (_Player != null)
				{
					ResourcesManager.LogPlayerOut(_Player);
				}
			});
		}
		catch (Exception)
		{
			Logger.Write("Failed to save all Players/Clans.");
		}
	}

	internal void Handler(Exits Type = Exits.CTRL_CLOSE_EVENT)
	{
		Logger.Say("UBS is shutting down", write: true);
		new Thread((ThreadStart)delegate
		{
			for (int i = 0; i < 5; i++)
			{
				Console.Write(".");
				Thread.Sleep(1000);
			}
		}).Start();
		ExitHandler();
	}
}
