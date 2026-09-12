using System;

namespace UCS.Utilities.LZMA;

internal class InvalidParamException : ApplicationException
{
	public InvalidParamException()
		: base("Invalid Parameter")
	{
	}
}
