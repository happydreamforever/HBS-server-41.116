using UCS.Helpers;

namespace UCS.Logic.Util;

public class HashTagCodeGenerator
{
	public static readonly HashTagCodeGenerator m_instance = new HashTagCodeGenerator();

	public const string CONVERSION_TAG = "#";

	public const string CONVERSION_CHARS = "0289PYLQGRJCUV";

	private readonly LogicLongToCodeConverterUtil m_codeConverterUtil;

	private HashTagCodeGenerator()
	{
		m_codeConverterUtil = new LogicLongToCodeConverterUtil("#", "0289PYLQGRJCUV");
	}

	public string ToCode(long logicLong)
	{
		return m_codeConverterUtil.ToCode(logicLong);
	}

	public long ToId(string value)
	{
		long num = m_codeConverterUtil.ToId(value);
		if (IsIdValid(num))
		{
			return num;
		}
		return -1L;
	}

	public bool IsIdValid(long id)
	{
		return id.GetHigherInt() != -1 && id.GetHigherInt() != -1;
	}
}
