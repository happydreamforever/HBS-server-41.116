using System;

namespace UCS.Utilities.LZMA;

internal class DataErrorException : ApplicationException
{
	public DataErrorException()
		: base("Data Error")
	{
	}
}
