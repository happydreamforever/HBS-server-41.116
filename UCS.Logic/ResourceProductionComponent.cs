using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace UCS.Logic;

internal class ResourceProductionComponent : Component
{
	private readonly List<int> m_vMaxResources;

	private readonly List<int> m_vResourcesPerHour;

	private DateTime m_vTimeSinceLastClick;

	public override int Type => 5;

	public ResourceProductionComponent(ConstructionItem ci, Level level)
		: base(ci)
	{
		m_vTimeSinceLastClick = level.Avatar.LastTickSaved;
	}

	public void CollectResources()
	{
		ConstructionItem constructionItem = (ConstructionItem)GetParent();
		TimeSpan timeSpan = constructionItem.Avatar.Avatar.LastTickSaved - m_vTimeSinceLastClick;
		float num = 0f;
		if (!constructionItem.IsBoosted)
		{
			num = (float)m_vResourcesPerHour[constructionItem.UpgradeLevel] / 3600f * (float)timeSpan.TotalSeconds;
		}
		else if (constructionItem.GetBoostEndTime() >= constructionItem.Avatar.Avatar.LastTickSaved)
		{
			num = (float)m_vResourcesPerHour[constructionItem.UpgradeLevel] / 3600f * (float)timeSpan.TotalSeconds;
			num *= constructionItem.GetBoostMultipier();
		}
		else
		{
			float num2 = (float)timeSpan.TotalSeconds - (float)(constructionItem.Avatar.Avatar.LastTickSaved - constructionItem.GetBoostEndTime()).TotalSeconds;
			float num3 = (float)timeSpan.TotalSeconds - num2;
			num = (float)m_vResourcesPerHour[constructionItem.UpgradeLevel] / 3600f * num3;
			num += (float)m_vResourcesPerHour[constructionItem.UpgradeLevel] / 3600f * num2 * constructionItem.GetBoostMultipier();
			constructionItem.IsBoosted = false;
		}
		num = Math.Min(Math.Max(num, 0f), m_vMaxResources[constructionItem.UpgradeLevel]);
		if (!(num >= 1f))
		{
		}
	}

	public override void Load(JObject jsonObject)
	{
		JObject jObject = (JObject)jsonObject["production"];
		if (jObject != null)
		{
			m_vTimeSinceLastClick = jObject["t_lastClick"].ToObject<DateTime>();
		}
	}

	public void Reset()
	{
		m_vTimeSinceLastClick = GetParent().Avatar.Avatar.LastTickSaved;
	}

	public override JObject Save(JObject jsonObject)
	{
		if (((ConstructionItem)GetParent()).GetUpgradeLevel() != -1)
		{
			JObject jObject = new JObject();
			jObject.Add("t_lastClick", m_vTimeSinceLastClick);
			jsonObject.Add("production", jObject);
			ConstructionItem constructionItem = (ConstructionItem)GetParent();
			float num = (float)(GetParent().Avatar.Avatar.LastTickSaved - m_vTimeSinceLastClick).TotalSeconds;
			if (constructionItem.IsBoosted)
			{
				if (constructionItem.GetBoostEndTime() >= constructionItem.Avatar.Avatar.LastTickSaved)
				{
					num *= constructionItem.GetBoostMultipier();
				}
				else
				{
					float num2 = num - (float)(constructionItem.Avatar.Avatar.LastTickSaved - constructionItem.GetBoostEndTime()).TotalSeconds;
					float num3 = num - num2;
					num = num2 * constructionItem.GetBoostMultipier() + num3;
				}
			}
			jsonObject.Add("res_time", (int)((float)m_vMaxResources[constructionItem.GetUpgradeLevel()] / (float)m_vResourcesPerHour[constructionItem.GetUpgradeLevel()] * 3600f - num));
		}
		return jsonObject;
	}
}
