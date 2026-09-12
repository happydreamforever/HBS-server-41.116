using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Files;

namespace UCS.Logic;

internal class GameObject
{
	private readonly List<Component> m_vComponents;

	internal readonly Data Data;

	private readonly Level m_vLevel;

	public virtual int ClassId => -1;

	public int GlobalId { get; set; }

	public int X { get; set; }

	public int Y { get; set; }

	public Level Avatar => m_vLevel;

	public GameObject(Data data, Level level)
	{
		m_vLevel = level;
		Data = data;
		m_vComponents = new List<Component>();
		for (int i = 0; i < 11; i++)
		{
			m_vComponents.Add(new Component());
		}
	}

	public void AddComponent(Component c)
	{
		if (m_vComponents[c.Type].Type == -1)
		{
			m_vLevel.GetComponentManager().AddComponent(c);
			m_vComponents[c.Type] = c;
		}
	}

	public Component GetComponent(int index, bool test)
	{
		Component result = null;
		if (!test || m_vComponents[index].IsEnabled)
		{
			result = m_vComponents[index];
		}
		return result;
	}

	public string GetPosition()
	{
		return null;
	}

	public virtual bool IsHero()
	{
		return false;
	}

	public int TownHallLevel()
	{
		return Avatar.Avatar.TownHallLevel_deprecated;
	}

	public int LayoutID()
	{
		return Avatar.Avatar.m_vActiveLayout;
	}

	public void Load(JObject jsonObject)
	{
		X = jsonObject["x"].ToObject<int>();
		Y = jsonObject["y"].ToObject<int>();
		foreach (Component vComponent in m_vComponents)
		{
			vComponent.Load(jsonObject);
		}
	}

	public JObject Save(JObject jsonObject)
	{
		jsonObject.Add("x", X);
		jsonObject.Add("y", Y);
		foreach (Component vComponent in m_vComponents)
		{
			vComponent.Save(jsonObject);
		}
		return jsonObject;
	}

	public void SetPositionXY(int newX, int newY, int Layout)
	{
		X = newX;
		Y = newY;
	}

	public virtual void Tick()
	{
		foreach (Component vComponent in m_vComponents)
		{
			if (vComponent.IsEnabled)
			{
				vComponent.Tick();
			}
		}
	}
}
