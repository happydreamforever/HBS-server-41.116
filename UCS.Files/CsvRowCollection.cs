using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

namespace UCS.Files;

[DebuggerDisplay("Count = {Count}")]
public class CsvRowCollection : ICollection<CsvRow>, IEnumerable<CsvRow>, IEnumerable
{
	private readonly List<CsvRow> _rows;

	private readonly Dictionary<string, int> _name2index;

	bool ICollection<CsvRow>.IsReadOnly => false;

	public int Count => _rows.Count;

	public CsvRow this[int index] => _rows[index];

	public CsvRow this[string name]
	{
		get
		{
			int value = 0;
			if (!_name2index.TryGetValue(name, out value))
			{
				return null;
			}
			return _rows[value];
		}
	}

	internal CsvRowCollection()
	{
		_rows = new List<CsvRow>();
		_name2index = new Dictionary<string, int>();
	}

	public void Add(CsvRow row)
	{
		if (row == null)
		{
			throw new ArgumentNullException("row");
		}
		_name2index.Add(row.Name, _rows.Count);
		_rows.Add(row);
	}

	public bool Remove(CsvRow row)
	{
		if (row == null)
		{
			throw new ArgumentNullException("row");
		}
		_name2index.Remove(row.Name);
		return _rows.Remove(row);
	}

	public bool Contains(CsvRow row)
	{
		if (row == null)
		{
			throw new ArgumentNullException("row");
		}
		return _rows.Contains(row);
	}

	public void Clear()
	{
		_rows.Clear();
	}

	public void CopyTo(CsvRow[] array, int arrayIndex)
	{
		_rows.CopyTo(array, arrayIndex);
	}

	public IEnumerator<CsvRow> GetEnumerator()
	{
		return _rows.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}
}
