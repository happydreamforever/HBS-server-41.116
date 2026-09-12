namespace UCS.Logic;

internal class ComponentFilter : GameObjectFilter
{
	public int Type;

	public ComponentFilter(int type)
	{
		Type = type;
	}

	public override bool IsComponentFilter()
	{
		return true;
	}

	public bool TestComponent(Component c)
	{
		GameObject parent = c.GetParent();
		return TestGameObject(parent);
	}

	public new bool TestGameObject(GameObject go)
	{
		bool result = false;
		Component component = go.GetComponent(Type, test: true);
		if (component != null)
		{
			result = base.TestGameObject(go);
		}
		return result;
	}
}
