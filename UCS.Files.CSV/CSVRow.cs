namespace UCS.Files.CSV;

internal class CSVRow
{
	private readonly CSVTable m_vCSVTable;

	private readonly int m_vRowStart;

	public CSVRow(CSVTable table)
	{
		m_vCSVTable = table;
		m_vRowStart = m_vCSVTable.GetColumnRowCount();
		m_vCSVTable.AddRow(this);
	}

	public int GetArraySize(string name)
	{
		int columnIndexByName = m_vCSVTable.GetColumnIndexByName(name);
		int result = 0;
		if (columnIndexByName != -1)
		{
			result = m_vCSVTable.GetArraySizeAt(this, columnIndexByName);
		}
		return result;
	}

	public string GetName()
	{
		return m_vCSVTable.GetValueAt(0, m_vRowStart);
	}

	public int GetRowOffset()
	{
		return m_vRowStart;
	}

	public string GetValue(string name, int level)
	{
		return m_vCSVTable.GetValue(name, level + m_vRowStart);
	}
}
