using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Logic.DataSlots;

internal class DonationSlot
{
	public long DonatorID;

	public int ID;

	public int Count;

	public int UnitLevel;

	public DonationSlot(long did, int id, int ucount, int ulevel)
	{
		DonatorID = did;
		ID = id;
		Count = ucount;
		UnitLevel = ulevel;
	}

	public void Decode(Reader br)
	{
		DonatorID = br.ReadInt64();
		ID = br.ReadInt32();
		Count = br.ReadInt32();
		UnitLevel = br.ReadInt32();
	}

	public byte[] Encode()
	{
		List<byte> list = new List<byte>();
		list.AddLong(DonatorID);
		list.AddInt(ID);
		list.AddInt(Count);
		list.AddInt(UnitLevel);
		return list.ToArray();
	}

	public void Load(JObject jsonObject)
	{
		DonatorID = jsonObject["donatorid"].ToObject<long>();
		ID = jsonObject["unitid"].ToObject<int>();
		Count = jsonObject["unitcount"].ToObject<int>();
		UnitLevel = jsonObject["unitlevel"].ToObject<int>();
	}

	public JObject Save(JObject jsonObject)
	{
		jsonObject.Add("donatorid", DonatorID);
		jsonObject.Add("unitid", ID);
		jsonObject.Add("unitcount", Count);
		jsonObject.Add("unitlevel", UnitLevel);
		return jsonObject;
	}
}
