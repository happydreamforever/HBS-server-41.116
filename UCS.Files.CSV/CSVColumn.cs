using System.Collections.Generic;

namespace UCS.Files.CSV;

internal class CSVColumn
{
	private readonly List<string> m_vValues;

	public CSVColumn()
	{
		m_vValues = new List<string>();
	}

	public static int GetArraySize(int currentOffset, int nextOffset)
	{
		return nextOffset - currentOffset;
	}

	public void Add(string value)
	{
		m_vValues.Add(value);
	}

	public string Get(int row)
	{
		return m_vValues[row];
	}

	public int GetSize()
	{
		return m_vValues.Count;
	}
}
