using System;
using System.Collections.Generic;
using System.IO;

namespace UCS.Files;

public class Table
{
	internal readonly RowCollection _rows;

	internal readonly ColumnCollection _columns;

	public RowCollection Rows => _rows;

	public ColumnCollection Columns => _columns;

	public Table(string path)
	{
		if (path == null)
		{
			throw new ArgumentNullException("path");
		}
		if (!File.Exists(path))
		{
			throw new FileNotFoundException("File at '" + Path.GetFullPath(path) + "' does not exists.");
		}
		_rows = new RowCollection();
		_columns = new ColumnCollection();
		using FileStream stream = new FileStream(
			path,
			FileMode.Open,
			FileAccess.Read,
			FileShare.Read);
		ParseTable(stream);
	}

	public Row GetRowAt(int _Index)
	{
		return Rows[_Index];
	}

	public int GetRowCount()
	{
		return Rows.Count;
	}

	private void ParseTable(Stream stream)
	{
		using StreamReader streamReader = new StreamReader(stream);
		string text = streamReader.ReadLine();
		if (text == null)
		{
			throw new CsvException("CSV table does not contain a row representing the column names.");
		}
		string text2 = streamReader.ReadLine();
		if (text2 == null)
		{
			throw new CsvException("CSV table does not contain a row representing the column types.");
		}
		string[] array = ParseLine(text);
		string[] array2 = ParseLine(text2);
		int num = array.Length;
		if (array2.Length != num)
		{
			throw new CsvException("CSV table has inconsistent table width.");
		}
		for (int i = 0; i < array2.Length; i++)
		{
			new Column(this, array[i]);
		}
		int num2 = 0;
		Row row = null;
		string text3 = null;
		while ((text3 = streamReader.ReadLine()) != null)
		{
			string[] array3 = ParseLine(text3);
			if (array3.Length != num)
			{
				throw new CsvException($"CSV table has inconsistent table width at row {num2}.");
			}
			string text4 = array3[0];
			if (text4 != string.Empty)
			{
				if (row != null)
				{
					row._end = num2;
				}
				row = new Row(this, text4)
				{
					_start = num2
				};
			}
			for (int j = 0; j < array3.Length; j++)
			{
				_columns[j]._data.Add(array3[j]);
			}
			num2++;
		}
		if (row != null)
		{
			row._end = num2;
		}
	}

	private string[] ParseLine(string line)
	{
		string text = string.Empty;
		List<string> list = new List<string>(16);
		bool flag = false;
		for (int i = 0; i < line.Length; i++)
		{
			char c = line[i];
			switch (c)
			{
			case '"':
				flag = !flag;
				continue;
			case ',':
				if (!flag)
				{
					list.Add(text);
					text = string.Empty;
					continue;
				}
				break;
			}
			text += c;
		}
		list.Add(text);
		return list.ToArray();
	}
}
