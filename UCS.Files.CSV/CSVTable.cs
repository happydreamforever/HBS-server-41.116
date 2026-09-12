using System.Collections.Generic;
using System.IO;

namespace UCS.Files.CSV;

internal class CSVTable
{
	private readonly List<string> m_vColumnHeaders;

	private readonly List<string> m_vColumnTypes;

	private readonly List<CSVColumn> m_vCSVColumns;

	private readonly List<CSVRow> m_vCSVRows;

	public CSVTable(string filePath)
	{
		m_vCSVRows = new List<CSVRow>();
		m_vColumnHeaders = new List<string>();
		m_vColumnTypes = new List<string>();
		m_vCSVColumns = new List<CSVColumn>();
		using StreamReader streamReader = new StreamReader(filePath);
		string[] array = streamReader.ReadLine().Replace("\"", "").Replace(" ", "")
			.Split(',');
		string[] array2 = array;
		foreach (string item in array2)
		{
			m_vColumnHeaders.Add(item);
			m_vCSVColumns.Add(new CSVColumn());
		}
		string[] array3 = streamReader.ReadLine().Replace("\"", "").Split(',');
		string[] array4 = array3;
		foreach (string item2 in array4)
		{
			m_vColumnTypes.Add(item2);
		}
		while (!streamReader.EndOfStream)
		{
			string[] array5 = streamReader.ReadLine().Replace("\"", "").Split(',');
			if (array5[0] != string.Empty)
			{
				CreateRow();
			}
			for (int k = 0; k < m_vColumnHeaders.Count; k++)
			{
				m_vCSVColumns[k].Add(array5[k]);
			}
		}
	}

	public void AddRow(CSVRow row)
	{
		m_vCSVRows.Add(row);
	}

	public void CreateRow()
	{
		new CSVRow(this);
	}

	public int GetArraySizeAt(CSVRow row, int columnIndex)
	{
		int num = m_vCSVRows.IndexOf(row);
		if (num == -1)
		{
			return 0;
		}
		CSVColumn cSVColumn = m_vCSVColumns[columnIndex];
		int num2 = 0;
		if (num + 1 >= m_vCSVRows.Count)
		{
			num2 = cSVColumn.GetSize();
		}
		else
		{
			CSVRow cSVRow = m_vCSVRows[num + 1];
			num2 = cSVRow.GetRowOffset();
		}
		int rowOffset = row.GetRowOffset();
		return CSVColumn.GetArraySize(rowOffset, num2);
	}

	public int GetColumnIndexByName(string name)
	{
		return m_vColumnHeaders.IndexOf(name);
	}

	public string GetColumnName(int index)
	{
		return m_vColumnHeaders[index];
	}

	public int GetColumnRowCount()
	{
		int result = 0;
		if (m_vCSVColumns.Count > 0)
		{
			result = m_vCSVColumns[0].GetSize();
		}
		return result;
	}

	public CSVRow GetRowAt(int index)
	{
		return m_vCSVRows[index];
	}

	public int GetRowCount()
	{
		return m_vCSVRows.Count;
	}

	public string GetValue(string name, int level)
	{
		int column = m_vColumnHeaders.IndexOf(name);
		return GetValueAt(column, level);
	}

	public string GetValueAt(int column, int row)
	{
		return m_vCSVColumns[column].Get(row);
	}
}
