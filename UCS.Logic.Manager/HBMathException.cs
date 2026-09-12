using System;

namespace UCS.Logic.Manager;

internal class HBMathException : Exception
{
	public HBMathException(string message)
		: base(message)
	{
	}
}
