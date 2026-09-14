using System;

namespace UCS.Logic.Manager;

internal static class ClientTimeManager
{
	private const long HammermanTestPlayerId = 100026L;

	// Monday 2026-09-14 12:00:00 UTC. The Hammerman test branch uses this
	// client-visible time to keep the Monday event active and reproducible.
	private const int HammermanTestUnixTime = 1789387200;

	internal static int GetServerUnixTime()
	{
		return checked((int)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
	}

	internal static int GetClientUnixTime(long playerId)
	{
		return playerId == HammermanTestPlayerId ? HammermanTestUnixTime : GetServerUnixTime();
	}

	internal static int GetClientSecondsOfDay(long playerId)
	{
		int unixTime = GetClientUnixTime(playerId);
		int secondsOfDay = unixTime % 86400;
		return secondsOfDay < 0 ? secondsOfDay + 86400 : secondsOfDay;
	}
}
