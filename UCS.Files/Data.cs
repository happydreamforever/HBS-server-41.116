using System;
using System.Reflection;

namespace UCS.Files;

public class Data
{
	internal DataTable DataTable;

	internal Row Row;

	internal int LevelCount = 0;

	internal readonly int Id;

	internal int Type => DataTable.Index;

	internal Data(Row Row, DataTable DataTable)
	{
		this.Row = Row;
		this.DataTable = DataTable;
		Id = DataTable.Datas.Count + 1000000 * DataTable.Index;
	}

	public void Load(Row row)
	{
		if (row == null)
		{
			throw new ArgumentNullException("row");
		}
		Type type = GetType();
		PropertyInfo[] properties = type.GetProperties();
		Table table = row.Table;
		PropertyInfo[] array = properties;
		foreach (PropertyInfo propertyInfo in array)
		{
			if (propertyInfo.DeclaringType == typeof(Data))
			{
				continue;
			}
			Column column = table.Columns[propertyInfo.Name];
			Type propertyType = propertyInfo.PropertyType;
			if (propertyType.IsArray)
			{
				int num = (LevelCount = row._end - row._start);
				Type elementType = propertyType.GetElementType();
				Array array2 = Array.CreateInstance(elementType, num);
				string text = null;
				for (int j = 0; j < num; j++)
				{
					string text2 = column._data[row._start + j];
					if (text2 == string.Empty)
					{
						if (text != null)
						{
							if (propertyType == typeof(string))
							{
								array2.SetValue(text, j);
								continue;
							}
							object value = Convert.ChangeType(text, elementType);
							array2.SetValue(value, j);
						}
					}
					else
					{
						text = text2;
						object value2 = Convert.ChangeType(text2, elementType);
						array2.SetValue(value2, j);
					}
				}
				propertyInfo.SetValue(this, array2);
				continue;
			}
			string text3 = column._data[row._start];
			if (text3 != string.Empty)
			{
				if (propertyType == typeof(string))
				{
					propertyInfo.SetValue(this, text3);
					continue;
				}
				object value3 = Convert.ChangeType(text3, propertyType);
				propertyInfo.SetValue(this, value3);
			}
		}
	}

	internal int GetID()
	{
		return GlobalID.GetID(Id);
	}

	internal int GetGlobalID()
	{
		return Id;
	}

	internal string GetName()
	{
		return Row.Name;
	}
}
