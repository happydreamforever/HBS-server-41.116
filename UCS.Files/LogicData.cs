using System;
using System.Reflection;

namespace UCS.Files;

public abstract class LogicData
{
	internal int _id;

	public int Id => _id;

	protected internal abstract int KindId { get; }

	public void Load(CsvRow row)
	{
		if (row == null)
		{
			throw new ArgumentNullException("row");
		}
		Type type = GetType();
		PropertyInfo[] properties = type.GetProperties();
		CsvTable table = row.Table;
		foreach (PropertyInfo propertyInfo in properties)
		{
			if (propertyInfo.DeclaringType == typeof(LogicData))
			{
				continue;
			}
			CsvColumn csvColumn = table.Columns[propertyInfo.Name];
			Type propertyType = propertyInfo.PropertyType;
			if (propertyType.IsArray)
			{
				int num = row._end - row._start;
				Type elementType = propertyType.GetElementType();
				Array array = Array.CreateInstance(elementType, num);
				string text = null;
				for (int j = 0; j < num; j++)
				{
					string text2 = csvColumn._data[row._start + j];
					if (text2 == string.Empty)
					{
						if (text != null)
						{
							if (propertyType == typeof(string))
							{
								array.SetValue(text, j);
								continue;
							}
							object value = Convert.ChangeType(text, elementType);
							array.SetValue(value, j);
						}
					}
					else
					{
						text = text2;
						object value2 = Convert.ChangeType(text2, elementType);
						array.SetValue(value2, j);
					}
				}
				propertyInfo.SetValue(this, array);
				continue;
			}
			string text3 = csvColumn._data[row._start];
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
}
