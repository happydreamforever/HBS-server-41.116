using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;

namespace UCS.Logic.DataSlots;

public static class DataSlotList
{
	internal static List<byte> EncodeDataSlotList(this List<DataSlot> dataSlots)
	{
		List<byte> list = new List<byte>();
		list.AddInt(dataSlots.Count);
		foreach (DataSlot dataSlot in dataSlots)
		{
			list.AddRange(dataSlot.Encode());
		}
		return list;
	}

	internal static List<byte> EncodeDataSlotList(this List<DataSlot> dataSlots, int encodeSlotCount)
	{
		List<byte> list = new List<byte>();
		if (encodeSlotCount >= dataSlots.Count)
		{
			encodeSlotCount = dataSlots.Count;
		}
		list.AddInt(encodeSlotCount);
		for (int i = 0; i < encodeSlotCount; i++)
		{
			list.AddRange(dataSlots[i].Encode());
		}
		Logger.Write("EncodeDataSlotList: " + list.BytesToHexa());
		return list;
	}

	internal static List<byte> EncodeDataSlotListKeyOnly(this List<DataSlot> dataSlots)
	{
		List<byte> list = new List<byte>();
		list.AddInt(dataSlots.Count);
		foreach (DataSlot dataSlot in dataSlots)
		{
			list.AddInt(dataSlot.Data);
		}
		return list;
	}

	internal static List<DataSlot> LoadDataSlotList(JArray slots_array)
	{
		if (slots_array == null)
		{
			return new List<DataSlot>();
		}
		List<DataSlot> list = new List<DataSlot>();
		for (int i = 0; i < slots_array.Count; i++)
		{
			DataSlot dataSlot = new DataSlot(0, 0);
			dataSlot.Load(slots_array.Value<JObject>(i));
			list.Add(dataSlot);
		}
		return list;
	}

	internal static JArray SaveDataSlotList(this List<DataSlot> dataSlots)
	{
		JArray jArray = new JArray();
		for (int i = 0; i < dataSlots.Count; i++)
		{
			JObject jsonObject = new JObject();
			jArray.Add(dataSlots[i].Save(jsonObject));
		}
		return jArray;
	}

	internal static int GetValueByGlobalID(this List<DataSlot> dataSlots, int global_id)
	{
		for (int i = 0; i < dataSlots.Count; i++)
		{
			if (dataSlots[i].Data == global_id)
			{
				return dataSlots[i].Value;
			}
		}
		return 0;
	}

	internal static void SetValueByGlobalID(this List<DataSlot> dataSlots, int global_id, int value)
	{
		for (int i = 0; i < dataSlots.Count; i++)
		{
			if (dataSlots[i].Data == global_id)
			{
				dataSlots[i].Value = value;
				return;
			}
		}
		dataSlots.Add(new DataSlot(global_id, value));
	}

	internal static void SetDataSlotListByJArray(this List<DataSlot> dataSlots, JArray jArray)
	{
		for (int i = 0; i < jArray.Count; i++)
		{
			DataSlot dataSlot = new DataSlot(0, 0);
			dataSlot.Load(jArray.Value<JObject>(i));
			dataSlots.SetValueByGlobalID(dataSlot.Data, dataSlot.Value);
		}
	}

	internal static List<DataSlot> CreateDataSlotListByJArray(JArray jArray)
	{
		List<DataSlot> list = new List<DataSlot>();
		for (int i = 0; i < jArray.Count; i++)
		{
			DataSlot dataSlot = new DataSlot(0, 0);
			dataSlot.Load((JObject)jArray[i]);
			list.Add(dataSlot);
		}
		return list;
	}

	internal static void RemoveAtGlobalID(this List<DataSlot> dataSlots, int global_id)
	{
		for (int i = 0; i < dataSlots.Count; i++)
		{
			if (dataSlots[i].Data == global_id)
			{
				dataSlots.RemoveAt(i);
				break;
			}
		}
	}

	internal static string StringInfo(this List<DataSlot> dataSlots)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("===↓DataSlot List↓===\n");
		foreach (DataSlot dataSlot in dataSlots)
		{
			stringBuilder.Append($"global_id={dataSlot.Data}, value={dataSlot.Value}\n");
		}
		stringBuilder.Append("===↑DataSlot List↑===\n");
		return stringBuilder.ToString();
	}
}
