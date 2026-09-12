using System.Collections.Generic;
using UCS.Files.CSV_Logic;

namespace UCS.Files;

internal class DataTable
{
	internal List<Data> Datas;

	internal int Index;

	internal DataTable()
	{
		Datas = new List<Data>();
	}

	internal DataTable(Table Table, int Index)
	{
		this.Index = Index;
		Datas = new List<Data>();
		for (int i = 0; i < Table.GetRowCount(); i++)
		{
			Row rowAt = Table.GetRowAt(i);
			Data data = new Data(rowAt, this);
			data = this.Index switch
			{
				1 => new Buildings(rowAt, this), 
				3 => new Resources(rowAt, this), 
				4 => new Characters(rowAt, this), 
				26 => new Spells(rowAt, this), 
				17 => new Npcs(rowAt, this), 
				38 => new Regions(rowAt, this), 
				11 => new ExperienceLevels(rowAt, this), 
				12 => new Traps(rowAt, this), 
				18 => new Decos(rowAt, this), 
				8 => new Obstacles(rowAt, this), 
				14 => new Globals(rowAt, this), 
				_ => new Data(rowAt, this), 
			};
			Datas.Add(data);
		}
	}

	internal Data GetDataWithID(int ID)
	{
		int iD = GlobalID.GetID(ID);
		return Datas[iD];
	}

	internal Data GetDataWithInstanceID(int ID)
	{
		return Datas[ID];
	}

	internal Data GetDataWithName(string DataName)
	{
		for (int i = 0; i < Datas.Count; i++)
		{
			if (Datas[i].GetName().Equals(DataName))
			{
				return Datas[i];
			}
		}
		return null;
	}

	internal Data GetData(string _Name)
	{
		return Datas.Find((Data _Data) => _Data.Row.Name == _Name);
	}
}
