using System;
using Newtonsoft.Json.Linq;
using UCS.Files;

namespace UCS.Logic;

internal class ConstructionItem : GameObject
{
	protected bool Locked;

	protected internal DateTime BoostEndTime;

	protected bool m_vIsConstructing;

	protected Level m_vLevel;

	protected Timer m_vTimer;

	public bool IsBoosted { get; set; }

	public int UpgradeLevel { get; set; }

	public ConstructionItem(Data data, Level level)
		: base(data, level)
	{
		m_vLevel = level;
		IsBoosted = false;
		BoostEndTime = level.Avatar.LastTickSaved;
		m_vIsConstructing = false;
		UpgradeLevel = -1;
	}

	public void BoostBuilding()
	{
		IsBoosted = true;
		BoostEndTime = base.Avatar.Avatar.LastTickSaved.AddMinutes(GetBoostDuration());
	}

	public void CancelConstruction()
	{
	}

	public bool CanUpgrade()
	{
		return false;
	}

	public void FinishConstruction()
	{
		m_vIsConstructing = false;
		m_vLevel.WorkerManager.DeallocateWorker(this);
		SetUpgradeLevel(GetUpgradeLevel() + 1);
		if (GetResourceProductionComponent() != null)
		{
			GetResourceProductionComponent().Reset();
		}
		int num = 0;
		int num2 = (int)Math.Sqrt(num);
	}

	public int GetBoostDuration()
	{
		return 0;
	}

	public DateTime GetBoostEndTime()
	{
		return BoostEndTime;
	}

	public float GetBoostMultipier()
	{
		return 0f;
	}

	public int GetRemainingConstructionTime()
	{
		return m_vTimer.GetRemainingSeconds(m_vLevel.Avatar.LastTickSaved);
	}

	public ResourceProductionComponent GetResourceProductionComponent(bool enabled = false)
	{
		Component component = GetComponent(5, enabled);
		if (component != null && component.Type != -1)
		{
			return (ResourceProductionComponent)component;
		}
		return null;
	}

	public ResourceStorageComponent GetResourceStorageComponent(bool enabled = false)
	{
		Component component = GetComponent(6, enabled);
		if (component != null && component.Type != -1)
		{
			return (ResourceStorageComponent)component;
		}
		return null;
	}

	public UnitProductionComponent GetUnitProductionComponent(bool enabled = false)
	{
		Component component = GetComponent(3, enabled);
		if (component != null && component.Type != -1)
		{
			return (UnitProductionComponent)component;
		}
		return null;
	}

	public UnitUpgradeComponent GetUnitUpgradeComponent(bool enabled = false)
	{
		Component component = GetComponent(9, enabled);
		if (component != null && component.Type != -1)
		{
			return (UnitUpgradeComponent)component;
		}
		return null;
	}

	public int GetUpgradeLevel()
	{
		return UpgradeLevel;
	}

	public bool IsConstructing()
	{
		return m_vIsConstructing;
	}

	public bool IsUpgrading()
	{
		return m_vIsConstructing && UpgradeLevel >= 0;
	}

	public new void Load(JObject jsonObject)
	{
		UpgradeLevel = jsonObject["lvl"].ToObject<int>();
		m_vLevel.WorkerManager.DeallocateWorker(this);
		JToken jToken = jsonObject["const_t"];
		if (jToken != null)
		{
			m_vTimer = new Timer();
			m_vIsConstructing = true;
			int seconds = jToken.ToObject<int>();
			m_vTimer.StartTimer(seconds, m_vLevel.Avatar.LastTickSaved);
			m_vLevel.WorkerManager.AllocateWorker(this);
		}
		Locked = false;
		JToken jToken2 = jsonObject["locked"];
		if (jToken2 != null)
		{
			Locked = jToken2.ToObject<bool>();
		}
		JToken jToken3 = jsonObject["boost_endTime"];
		if (jToken3 != null)
		{
			BoostEndTime = jsonObject["boost_endTime"].ToObject<DateTime>();
			IsBoosted = true;
		}
		SetUpgradeLevel(UpgradeLevel);
		base.Load(jsonObject);
	}

	public new JObject Save(JObject jsonObject)
	{
		jsonObject.Add("lvl", UpgradeLevel);
		if (IsConstructing())
		{
			jsonObject.Add("const_t", m_vTimer.GetRemainingSeconds(m_vLevel.Avatar.LastTickSaved));
		}
		if (Locked)
		{
			jsonObject.Add("locked", true);
		}
		if (IsBoosted)
		{
			if ((int)(BoostEndTime - base.Avatar.Avatar.LastTickSaved).TotalSeconds >= 0)
			{
				jsonObject.Add("boost_t", (int)(BoostEndTime - base.Avatar.Avatar.LastTickSaved).TotalSeconds);
			}
			jsonObject.Add("boost_endTime", BoostEndTime);
		}
		base.Save(jsonObject);
		return jsonObject;
	}

	public void SetUpgradeLevel(int level)
	{
	}

	public void SpeedUpConstruction()
	{
	}

	public void StartConstructing(int newX, int newY)
	{
		base.X = newX;
		base.Y = newY;
		int num = 0;
		if (num < 1)
		{
			FinishConstruction();
			return;
		}
		m_vTimer = new Timer();
		m_vTimer.StartTimer(num, m_vLevel.Avatar.LastTickSaved);
		m_vLevel.WorkerManager.AllocateWorker(this);
		m_vIsConstructing = true;
	}

	public void StartUpgrading()
	{
		int num = 0;
		if (num < 1)
		{
			FinishConstruction();
			return;
		}
		m_vIsConstructing = true;
		m_vTimer = new Timer();
		m_vTimer.StartTimer(num, m_vLevel.Avatar.LastTickSaved);
		m_vLevel.WorkerManager.AllocateWorker(this);
	}

	public override void Tick()
	{
		base.Tick();
		if (IsConstructing() && m_vTimer.GetRemainingSeconds(m_vLevel.Avatar.LastTickSaved) <= 0)
		{
			FinishConstruction();
		}
	}

	public void Unlock()
	{
		Locked = false;
	}
}
