using System;

namespace UCS.Logic.Manager;

internal class BaseGeneratingException : Exception
{
	public BaseGeneratingException(string message)
		: base(message)
	{
	}
}
