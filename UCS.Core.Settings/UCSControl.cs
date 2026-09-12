using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UCS.Logic;

namespace UCS.Core.Settings;

internal class UCSControl
{
	public static void UCSClose()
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
		try
		{
			if (ResourcesManager.m_vInMemoryLevels.Count > 0)
			{
				Parallel.ForEach(ResourcesManager.m_vInMemoryLevels.Values.ToList(), delegate(Level _Player)
				{
					if (_Player != null)
					{
						ResourcesManager.LogPlayerOut(_Player);
					}
				});
			}
		}
		catch (Exception)
		{
		}
		Environment.Exit(0);
	}

	public static void UCSRestart()
	{
		new Thread((ThreadStart)delegate
		{
			Logger.Say("Restarting UBS...");
			Thread.Sleep(200);
			Process.Start("UBS.exe");
			Environment.Exit(0);
		}).Start();
	}
}
