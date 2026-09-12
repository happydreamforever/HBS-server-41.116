using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace UCS.Files;

[DebuggerDisplay("Name = {Name}")]
public class Column
{
	internal readonly List<string> _data;

	private readonly string _name;

	private readonly Table _table;

	public Table Table => _table;

	public string Name => _name;

	public Column(Table table, string name)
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
