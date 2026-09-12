using System.IO;
using UCS.Core;
using UCS.Logic;

namespace UCS.Logic.Manager;

internal static class VictoryPointManager
{
	internal static int CalculateScoreChange(int stars, int destructionPct, bool isNpc)
	{
		if (isNpc)
		{
			return stars > 0 ? 1 : 0;
		}

		if (stars == 0)
		{
			return -10;
		}

		if (stars == 1)
		{
			return 5 + destructionPct / 20;
		}

		if (stars == 2)
		{
			return 15 + destructionPct / 15;
		}

		return 30 + destructionPct / 10;
	}

	internal static void ApplyScoreChange(ClientAvatar avatar, int scoreChange)
	{
		if (scoreChange == 0)
		{
			return;
		}

		avatar.m_vScore += scoreChange;
		if (avatar.m_vScore < 0)
		{
			avatar.m_vScore = 0;
		}
	}

	internal static void PersistAvatar(ClientAvatar avatar)
	{
		if (avatar == null || avatar.UserID <= 0)
		{
			return;
		}

		File.WriteAllText($"Saves/pp/{avatar.UserID}.json", avatar.SaveTOJSONHBVer);
	}

	internal static void ApplyDefenderScoreChange(long defenderId, int attackerScoreChange)
	{
		if (defenderId <= 0 || attackerScoreChange == 0)
		{
			return;
		}

		int defenderChange = -attackerScoreChange;
		if (ResourcesManager.m_vInMemoryLevels.TryGetValue(defenderId, out Level defenderLevel))
		{
			ApplyScoreChange(defenderLevel.Avatar, defenderChange);
			PersistAvatar(defenderLevel.Avatar);
			return;
		}

		ClientAvatar defenderAvatar = new ClientAvatar();
		defenderAvatar.LoadFromJSONHBSimple(defenderId, "testtesttoken");
		ApplyScoreChange(defenderAvatar, defenderChange);
		PersistAvatar(defenderAvatar);
	}
}
