using System.Collections.Generic;
using System.Linq;
using UCS.Core;
using UCS.Files.CSV_Logic;

namespace UCS.Files;

internal class Gamefiles
{
	internal readonly Dictionary<int, DataTable> DataTables = new Dictionary<int, DataTable>();

	internal Gamefiles()
	{
		DataTables = new Dictionary<int, DataTable>(CSVManager.Gamefiles.Count);
	}

	internal DataTable Get(int _Index)
	{
		return DataTables[_Index];
	}

	internal Buildings GetBuildingsWithName(string name)
	{
		IEnumerable<Data> source = DataTables[1].Datas.Where((Data d) => d.GetName().Equals(name));
		if (source.Count() == 1)
		{
			return (Buildings)source.First();
		}
		if (source.Count() > 1)
		{
			Logger.WriteDebug($"在 GetBuildingsWithName: 找到了{source.Count()}个，只返回第一个。");
			return (Buildings)source.First();
		}
		Logger.WriteWarning("在 GetBuildingsWithName: 没有找到" + name + ", 返回 null!");
		return null;
	}

	internal Globals GetGlobalsWithName(string name)
	{
		IEnumerable<Data> source = DataTables[14].Datas.Where((Data d) => d.GetName().Equals(name));
		if (source.Count() == 1)
		{
			return (Globals)source.First();
		}
		if (source.Count() > 1)
		{
			Logger.WriteDebug($"在 GetGlobalsWithName: 找到了{source.Count()}个，只返回第一个。");
			return (Globals)source.First();
		}
		Logger.WriteWarning("在 GetGlobalsWithName: 没有找到" + name + ", 返回 null!");
		return null;
	}

	internal Data GetData(string name)
	{
		List<Data> list = new List<Data>();
		for (int i = 0; i < DataTables.Count; i++)
		{
			list.Concat(DataTables[i].Datas);
		}
		return list.Where((Data d) => d.GetName().Equals(name)).First();
	}

	internal Data GetWithGlobalID(int GlobalID)
	{
		int key = GlobalID / 1000000;
		int iD = GlobalID % 1000000;
		return DataTables[key].GetDataWithInstanceID(iD);
	}

	internal void Initialize(Table _Table, int _Index)
	{
		DataTables.Add(_Index, new DataTable(_Table, _Index));
	}
}
