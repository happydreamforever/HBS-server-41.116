using UCS.Helpers;

namespace UCS.Logic;

public static class LongCodeGenerator
{
	private const string HASHTAG = "#";

	private const string CONVERSION_CHARS = "0289PYLQGRJCUV";

	public static string Convert(long value)
	{
		char[] array = new char[12];
		if (value > -1)
		{
			int length = "0289PYLQGRJCUV".Length;
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = "0289PYLQGRJCUV"[(int)(value % length)];
				value /= length;
				if (value == 0)
				{
					return new string(array, i, 12 - i);
				}
			}
			return new string(array);
		}
		return null;
	}

	public static string ToCode(long logicLong)
	{
		int higherInt = logicLong.GetHigherInt();
		if (higherInt < 256)
		{
			return "#" + Convert((logicLong.GetLowerInt() << 8) | (uint)higherInt);
		}
		return null;
	}
}
