using System;

namespace UCS.Files;

public class CsvException : Exception
{
	public CsvException()
	{
	}

	public CsvException(string message)
		: base(message)
	{
	}
}
