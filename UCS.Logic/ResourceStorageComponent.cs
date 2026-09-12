using System.Collections.Generic;

namespace UCS.Logic;

internal class ResourceStorageComponent : Component
{
	private readonly List<int> m_vCurrentResources;

	private readonly List<int> m_vStolenResources;

	private List<int> m_vMaxResources;

	public override int Type => 6;

	public ResourceStorageComponent(GameObject go)
		: base(go)
	{
		m_vCurrentResources = new List<int>();
		m_vMaxResources = new List<int>();
		m_vStolenResources = new List<int>();
	}

	public int GetCount(int resourceIndex)
	{
		return m_vCurrentResources[resourceIndex];
	}

	public int GetMax(int resourceIndex)
	{
		return m_vMaxResources[resourceIndex];
	}

	public void SetMaxArray(List<int> resourceCaps)
	{
		m_vMaxResources = resourceCaps;
	}
}
