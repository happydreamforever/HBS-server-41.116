using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

namespace UCS.Files;

[DebuggerDisplay("Count = {Count}")]
public class ColumnCollection : ICollection<Column>, IEnumerable<Column>, IEnumerable
{
	private readonly List<Column> _columns;

	private readonly Dictionary<string, int> _name2index;

	bool ICollection<Column>.IsReadOnly => false;

	public int Count => _columns.Count;

	public Column this[int index] => _columns[index];

	public Column this[string name]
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

	internal ColumnCollection()
	{
		_columns = new List<Column>();
		_name2index = new Dictionary<string, int>();
	}

	public void Add(Column column)
	{
		if (column == null)
		{
			throw new ArgumentNullException("column");
		}
		_name2index.Add(column.Name, _columns.Count);
		_columns.Add(column);
	}

	public bool Remove(Column column)
	{
		if (column == null)
		{
			throw new ArgumentNullException("column");
		}
		_name2index.Remove(column.Name);
		return _columns.Remove(column);
	}

	public bool Contains(Column column)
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

	public void CopyTo(Column[] array, int arrayIndex)
	{
		_columns.CopyTo(array, arrayIndex);
	}

	public IEnumerator<Column> GetEnumerator()
	{
		return _columns.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}
}
