using System;

namespace UCS.Logic.Manager;

internal class BaseEditorException : Exception
{
	public BaseEditorException(string message)
		: base(message)
	{
	}
}
