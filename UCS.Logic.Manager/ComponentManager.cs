using System.Collections.Generic;

namespace UCS.Logic.Manager;

internal class ComponentManager
{
	private readonly List<List<Component>> m_vComponents;

	private readonly Level m_vLevel;

	public ComponentManager(Level l)
	{
		m_vComponents = new List<List<Component>>();
		for (int i = 0; i <= 10; i++)
		{
			m_vComponents.Add(new List<Component>());
		}
		m_vLevel = l;
	}

	public void AddComponent(Component c)
	{
		m_vComponents[c.Type].Add(c);
	}

	public List<Component> GetComponents(int type)
	{
		return m_vComponents[type];
	}

	public void RemoveGameObjectReferences(GameObject go)
	{
		foreach (List<Component> vComponent in m_vComponents)
		{
			List<Component> list = new List<Component>();
			foreach (Component item in vComponent)
			{
				if (item.GetParent() == go)
				{
					list.Add(item);
				}
			}
			foreach (Component item2 in list)
			{
				vComponent.Remove(item2);
			}
		}
	}

	public void Tick()
	{
	}
}
