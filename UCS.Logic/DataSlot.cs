using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.Binary;
using UCS.Helpers.List;

namespace UCS.Logic;

internal class DataSlot
{
	public int Data;

	public int Value;

	public DataSlot(int d, int value)
	{
		Data = d;
		Value = value;
	}

	public void Decode(Reader br)
	{
		Data = br.ReadInt32();
		Value = br.ReadInt32();
	}

	public byte[] Encode()
	{
		List<byte> list = new List<byte>();
		list.AddInt(Data);
		list.AddInt(Value);
		return list.ToArray();
	}

	public void Load(JObject jsonObject)
	{
		Data = jsonObject["global_id"].ToObject<int>();
		Value = jsonObject["value"].ToObject<int>();
	}

	public JObject Save(JObject jsonObject)
	{
		jsonObject.Add("global_id", Data);
		jsonObject.Add("value", Value);
		return jsonObject;
	}
}
