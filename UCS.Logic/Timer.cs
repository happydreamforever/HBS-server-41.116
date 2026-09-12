using System;

namespace UCS.Logic;

internal class Timer
{
	private int m_vSeconds;

	internal DateTime StartTime;

	public Timer()
	{
		StartTime = new DateTime(1970, 1, 1);
		m_vSeconds = 0;
	}

	public void FastForward(int seconds)
	{
		m_vSeconds -= seconds;
	}

	public int GetRemainingSeconds(DateTime time, bool boost = false, DateTime boostEndTime = default(DateTime), float multiplier = 0f)
	{
		int num = int.MaxValue;
		if (!boost)
		{
			num = m_vSeconds - (int)time.Subtract(StartTime).TotalSeconds;
		}
		else if (boostEndTime >= time)
		{
			num = m_vSeconds - (int)(time.Subtract(StartTime).TotalSeconds * (double)multiplier);
		}
		else
		{
			float num2 = (float)time.Subtract(StartTime).TotalSeconds - (float)(time - boostEndTime).TotalSeconds;
			float num3 = (float)time.Subtract(StartTime).TotalSeconds - num2;
			num = m_vSeconds - (int)(num2 * multiplier + num3);
		}
		if (num <= 0)
		{
			num = 0;
		}
		return num;
	}

	public int GetRemainingSeconds(DateTime time)
	{
		int num = m_vSeconds - (int)time.Subtract(StartTime).TotalSeconds;
		if (num <= 0)
		{
			num = 0;
		}
		return num;
	}

	public void StartTimer(int seconds, DateTime time)
	{
		StartTime = time;
		m_vSeconds = seconds;
	}
}
