using System;
using System.Diagnostics;

namespace UCS.Files;

[DebuggerDisplay("Name = {Name}")]
public class CsvRow
{
	internal int _start;

	internal int _end;

	private readonly string _name;

	private readonly CsvTable _table;

	public CsvTable Table => _table;

	public string Name => _name;

	public CsvRow(CsvTable table, string name)
	{
		if (table == null)
		{
			throw new ArgumentNullException("table");
		}
		_name = name;
		_table = table;
		_table._rows.Add(this);
	}
}
