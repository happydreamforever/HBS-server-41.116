using System;

namespace UCS.Logic;

internal class TimeUtil
{
	internal static readonly DateTime Unix = new DateTime(1970, 1, 1);

	internal static int Timestamp => (int)DateTime.UtcNow.Subtract(Unix).TotalSeconds;

	internal static long TimestampMS => (long)DateTime.UtcNow.Subtract(Unix).TotalMilliseconds;
}
