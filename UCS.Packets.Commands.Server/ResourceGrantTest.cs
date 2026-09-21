using System;
using System.Threading;
using UCS.Core;
using UCS.Helpers.Binary;
using UCS.Logic;
// UCS.Logic also defines a Timer; the scaffold means System.Threading's.
using Timer = System.Threading.Timer;

namespace UCS.Packets.Commands.Server;

// TEMPORARY test scaffold for DonateResourceAdminCommand (try_12): after a
// login by the test player (kkk) or an admin, push a different resource three
// times per minute for five minutes — 15 grants, then the timer disposes
// itself. Exercises the instant client UI path (24111 + type 19,
// ForceExecute) without any cheat input.
internal static class ResourceGrantTest
{
	private static readonly int[] Rotation = { 3000002, 3000003, 3000004, 3000001 }; // wood, stone, iron, gold

	private const int AmountPerGrant = 100;

	private const int TotalGrants = 15; // 3 per minute × 5 minutes

	private const int IntervalMs = 20000;

	private static int _sessionCounter;

	internal static void Start(Device device)
	{
		ClientAvatar avatar = device?.Player?.Avatar;
		if (avatar == null)
		{
			return;
		}
		if (avatar.UserID != 100026L && !avatar.IsAdmin)
		{
			return;
		}

		int sessionId = Interlocked.Increment(ref _sessionCounter);
		int tick = 0;
		Timer timer = null;
		timer = new Timer(delegate
		{
			try
			{
				int index = Interlocked.Increment(ref tick) - 1;
				if (index >= TotalGrants)
				{
					timer.Dispose();
					Logger.Write($"[ResourceGrantTest] session {sessionId} finished ({TotalGrants} grants).");
					return;
				}
				int resourceGlobalId = Rotation[index % Rotation.Length];
				if (DonateResourceAdminCommand.GrantAndSend(device, resourceGlobalId, AmountPerGrant, out int balance, out int applied, out string error))
				{
					Logger.Write($"[ResourceGrantTest] session {sessionId} grant {index + 1}/{TotalGrants}: gid={resourceGlobalId} +{applied} -> balance {balance}");
				}
				else
				{
					Logger.Write($"[ResourceGrantTest] session {sessionId} grant {index + 1}/{TotalGrants}: gid={resourceGlobalId} skipped ({error})");
				}
			}
			catch (Exception ex)
			{
				timer.Dispose();
				Logger.WriteError($"[ResourceGrantTest] session {sessionId} stopped: {ex.Message}");
			}
		});
		timer.Change(IntervalMs, IntervalMs);
		Logger.Write($"[ResourceGrantTest] session {sessionId} armed for player {avatar.UserID}: 3 grants/minute ({AmountPerGrant} each, wood→stone→iron→gold) for 5 minutes.");
	}
}
