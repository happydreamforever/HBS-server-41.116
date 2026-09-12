using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

namespace UCS.Files;

[DebuggerDisplay("Count = {Count}")]
public class CsvColumnCollection : ICollection<CsvColumn>, IEnumerable<CsvColumn>, IEnumerable
{
	private readonly List<CsvColumn> _columns;

	private readonly Dictionary<string, int> _name2index;

	bool ICollection<CsvColumn>.IsReadOnly => false;

	public int Count => _columns.Count;

	public CsvColumn this[int index] => _columns[index];

	public CsvColumn this[string name]
	{
		get
		{
			int value = 0;
			if (!_name2index.TryGetValue(name, out value))
			{
				return null;
			}
			return _columns[value];
		}
	}

	internal CsvColumnCollection()
	{
		_columns = new List<CsvColumn>();
		_name2index = new Dictionary<string, int>();
	}

	public void Add(CsvColumn column)
	{
		if (column == null)
		{
			throw new ArgumentNullException("column");
		}
		_name2index.Add(column.Name, _columns.Count);
		_columns.Add(column);
	}

	public bool Remove(CsvColumn column)
	{
		if (column == null)
		{
			throw new ArgumentNullException("column");
		}
		_name2index.Remove(column.Name);
		return _columns.Remove(column);
	}

	public bool Contains(CsvColumn column)
	{
		if (column == null)
		{
			throw new ArgumentNullException("column");
		}
		return _columns.Contains(column);
	}

	public void Clear()
	{
		_columns.Clear();
	}

	public void CopyTo(CsvColumn[] array, int arrayIndex)
	{
		_columns.CopyTo(array, arrayIndex);
	}

	public IEnumerator<CsvColumn> GetEnumerator()
	{
		return _columns.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}
}
