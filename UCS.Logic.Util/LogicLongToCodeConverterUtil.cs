using UCS.Core;
using UCS.Helpers;

namespace UCS.Logic.Util;

public class LogicLongToCodeConverterUtil
{
	private readonly string m_hashTag;

	private readonly string m_conversionChars;

	public LogicLongToCodeConverterUtil(string hashTag, string conversionChars)
	{
		m_hashTag = hashTag;
		m_conversionChars = conversionChars;
	}

	public string ToCode(long logicLong)
	{
		int higherInt = logicLong.GetHigherInt();
		if (higherInt < 256)
		{
			return m_hashTag + Convert((logicLong.GetLowerInt() << 8) | (uint)higherInt);
		}
		Logger.WriteWarning("Cannot convert the code to string. Higher int value too large");
		return null;
	}

	public long ToId(string code)
	{
		if (code.Length < 14)
		{
			string code2 = code.Substring(1);
			long num = ConvertCode(code2);
			if (num != -1)
			{
				return LogicLong.TwoIntsToLong((int)(num % 256), (int)((num >> 8) & 0x7FFFFFFF));
			}
		}
		else
		{
			Logger.WriteWarning("Cannot convert the string to code. String is too long.");
		}
		return LogicLong.TwoIntsToLong(-1, -1);
	}

	private long ConvertCode(string code)
	{
		long num = 0L;
		int length = m_conversionChars.Length;
		int length2 = code.Length;
		for (int i = 0; i < length2; i++)
		{
			int num2 = m_conversionChars.IndexOf(code[i]);
			if (num2 == -1)
			{
				Logger.WriteWarning("Cannot convert the string to code. String contains invalid character(s).");
				num = -1L;
				break;
			}
			num = num * length + num2;
		}
		return num;
	}

	private string Convert(long value)
	{
		char[] array = new char[12];
		Logger.WriteDebug($"LogicLongToCodeConverterUtil.Convert   value = {value}");
		if (value > -1)
		{
			int length = m_conversionChars.Length;
			for (int num = 11; num >= 0; num--)
			{
				array[num] = m_conversionChars[(int)(value % length)];
				value /= length;
				if (value == 0)
				{
					return new string(array, num, 12 - num);
				}
			}
			return new string(array);
		}
		Logger.WriteWarning("LogicLongToCodeConverter: value to convert cannot be negative");
		return null;
	}
}
