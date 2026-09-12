using System;

namespace UCS.Logic.Manager;

public class TimeManager
{
	public static long getLocalTimeStamp()
	{
		DateTime utcNow = DateTime.UtcNow;
		DateTime dateTime = new DateTime(1970, 1, 1);
		return (long)(utcNow - dateTime).TotalSeconds;
	}

	public static long getTimeStampByDateTime(DateTime dateTime)
	{
		DateTime dateTime2 = new DateTime(1970, 1, 1);
		return (long)(dateTime - dateTime2).TotalSeconds;
	}

	public static DateTime getDateTimeByTimeStamp(long time_stamp)
	{
		return new DateTime(1970, 1, 1).AddSeconds(time_stamp);
	}

	public static int[] getTimeInterval(long time_stamp)
	{
		int[] array = new int[4]
		{
			(int)(time_stamp / 86400),
			0,
			0,
			0
		};
		time_stamp -= array[0] * 86400;
		array[1] = (int)(time_stamp / 3600);
		time_stamp -= array[1] * 3600;
		array[2] = (int)(time_stamp / 60);
		time_stamp -= array[2] * 60;
		array[3] = (int)(time_stamp / 1);
		time_stamp -= array[3];
		return array;
	}
}
