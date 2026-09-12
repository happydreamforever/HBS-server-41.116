using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace UCS.Files;

[DebuggerDisplay("Name = {Name}")]
public class CsvColumn
{
	internal readonly List<string> _data;

	private readonly string _name;

	private readonly CsvTable _table;

	public CsvTable Table => _table;

	public string Name => _name;

	public CsvColumn(CsvTable table, string name)
	{
		if (table == null)
		{
			throw new ArgumentNullException("table");
		}
		_name = name;
		_table = table;
		_table._columns.Add(this);
		_data = new List<string>();
	}
}
