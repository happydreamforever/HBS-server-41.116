using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Files;
using UCS.Files.CSV_Logic;

namespace UCS.Logic.Manager;

internal class GameObjectManager
{
	private readonly ComponentManager m_vComponentManager;

	private readonly List<GameObject> m_vGameObjectRemoveList;

	private readonly List<List<GameObject>> m_vGameObjects;

	private readonly List<int> m_vGameObjectsIndex;

	private readonly Level m_vLevel;

	public GameObjectManager(Level l)
	{
		m_vLevel = l;
		m_vGameObjects = new List<List<GameObject>>();
		m_vGameObjectRemoveList = new List<GameObject>();
		m_vGameObjectsIndex = new List<int>();
		for (int i = 0; i < 7; i++)
		{
			m_vGameObjects.Add(new List<GameObject>());
			m_vGameObjectsIndex.Add(0);
		}
		m_vComponentManager = new ComponentManager(m_vLevel);
	}

	public void AddGameObject(GameObject go)
	{
		go.GlobalId = GenerateGameObjectGlobalId(go);
		if (go.ClassId == 0)
		{
			Building building = (Building)go;
			Buildings buildingData = building.GetBuildingData();
		}
		m_vGameObjects[go.ClassId].Add(go);
	}

	public List<List<GameObject>> GetAllGameObjects()
	{
		return m_vGameObjects;
	}

	public ComponentManager GetComponentManager()
	{
		return m_vComponentManager;
	}

	public GameObject GetGameObjectByID(int id)
	{
		int num = GlobalID.GetType(id) - 500;
		if (m_vGameObjects.Capacity < num)
		{
			return null;
		}
		return m_vGameObjects[num].Find((GameObject g) => g.GlobalId == id);
	}

	public List<GameObject> GetGameObjects(int id)
	{
		return m_vGameObjects[id];
	}

	public void Load(JObject jsonObject)
	{
		JArray jArray = (JArray)jsonObject["buildings"];
		foreach (JObject item in jArray)
		{
			Buildings buildings = CSVManager.Tables.Get(1).GetDataWithID(item["data"].ToObject<int>()) as Buildings;
			Console.WriteLine(buildings.GetGlobalID());
			Building building = new Building(buildings, m_vLevel);
			AddGameObject(building);
			building.Load(item);
		}
		JArray jArray2 = (JArray)jsonObject["traps"];
		JArray jArray3 = (JArray)jsonObject["decos"];
		JArray jArray4 = (JArray)jsonObject["obstacles"];
	}

	public void RemoveGameObject(GameObject go)
	{
		m_vGameObjects[go.ClassId].Remove(go);
		if (go.ClassId == 0)
		{
			Building building = (Building)go;
			Buildings buildingData = building.GetBuildingData();
		}
		RemoveGameObjectReferences(go);
	}

	public void RemoveGameObjectReferences(GameObject go)
	{
		m_vComponentManager.RemoveGameObjectReferences(go);
	}

	public JObject Save()
	{
		ClientAvatar avatar = m_vLevel.Avatar;
		JObject jObject = new JObject();
		JArray jArray = new JArray();
		int num = 0;
		foreach (GameObject item in new List<GameObject>(m_vGameObjects[0]))
		{
			Building building = (Building)item;
			JObject jObject2 = new JObject();
			jObject2.Add("data", building.GetBuildingData().GetGlobalID());
			building.Save(jObject2);
			jArray.Add(jObject2);
			num++;
		}
		jObject.Add("buildings", jArray);
		JArray value = new JArray();
		jObject.Add("traps", value);
		JArray value2 = new JArray();
		jObject.Add("decos", value2);
		JArray value3 = new JArray();
		jObject.Add("obstacles", value3);
		JArray value4 = new JArray();
		jObject.Add("resource_ships", value4);
		jObject.Add("secondsFromLastTreeRespawn", 12711);
		jObject.Add("map_spawn_timer", 98077);
		jObject.Add("deepsea_spawn_timer", 126013);
		jObject.Add("map_unliberation_timer", 5667);
		jObject.Add("upgrade_outpost_defenses", false);
		jObject.Add("seed", 1298056622);
		return jObject;
	}

	public void Tick()
	{
		m_vComponentManager.Tick();
		foreach (List<GameObject> vGameObject in m_vGameObjects)
		{
			foreach (GameObject item in vGameObject)
			{
				item.Tick();
			}
		}
		foreach (GameObject item2 in new List<GameObject>(m_vGameObjectRemoveList))
		{
			RemoveGameObjectTotally(item2);
			m_vGameObjectRemoveList.Remove(item2);
		}
	}

	private int GenerateGameObjectGlobalId(GameObject go)
	{
		int count = m_vGameObjectsIndex[go.ClassId];
		m_vGameObjectsIndex[go.ClassId]++;
		return GlobalID.CreateGlobalID(go.ClassId + 500, count);
	}

	private void RemoveGameObjectTotally(GameObject go)
	{
		m_vGameObjects[go.ClassId].Remove(go);
		if (go.ClassId == 0)
		{
			Building building = (Building)go;
			Buildings buildingData = building.GetBuildingData();
		}
		RemoveGameObjectReferences(go);
	}
}
