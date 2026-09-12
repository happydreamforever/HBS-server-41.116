namespace UCS.Helpers;

public static class LogicLong
{
	public static int GetHigherInt(this long logicLong)
	{
		return (int)(logicLong >> 32);
	}

	public static int GetLowerIntOld(this long logicLong)
	{
		int higherInt = logicLong.GetHigherInt();
		return (int)(logicLong - higherInt) + higherInt;
	}

	public static long GetLowerInt(this long logicLong)
	{
		return logicLong % 4294967296L;
	}

	public static long TwoIntsToLong(int highValue, int lowValue)
	{
		return ((long)highValue << 32) | (uint)lowValue;
	}
}
