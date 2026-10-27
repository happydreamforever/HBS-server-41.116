using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
using UCS.Files;
using UCS.Database;
using UCS.Logic;
using UCS.Logic.Enums;
using UCS.Logic.Manager;

namespace UCS.Core;

internal class ObjectManager : IDisposable
{
	private static long m_vAllianceSeed;

	public static long m_vAvatarSeed;

	public static int m_vDonationSeed;

	private static DatabaseManager m_vDatabase;

	internal static string HomeDefault;

	public static bool m_vTimerCanceled;

	internal static System.Threading.Timer TimerReferenceRedis;

	internal static System.Threading.Timer TimerReferenceMysql;

	internal static Dictionary<int, string> NpcLevels;

	internal static FingerPrint FingerPrint;

	internal static int MaxPlayerID;

	internal static int MaxAllianceID;

	public static Level CreateAvatar
	{
		get
		{
			long playerId = GameStateStore.NextId("player");
			JObject avatar = JObject.Parse(GameStateStore.ReadAssetOrState("Gamefiles/starting_pp.json"));
			avatar["PlayerID"] = playerId;
			GameStateStore.EnsurePlayer(playerId, avatar.ToString(),
				GameStateStore.ReadAssetOrState("Gamefiles/level/starting_home.json"));
			Level result = new Level(playerId, null);
			lock (m_vDatabase)
			{
				m_vAvatarSeed = Math.Max(m_vAvatarSeed, playerId);
				MaxPlayerID = (int)Math.Min(int.MaxValue, Math.Max(MaxPlayerID, playerId));
			}
			return result;
		}
	}

	public ObjectManager()
	{
		m_vTimerCanceled = false;
		m_vDatabase = new DatabaseManager();
		NpcLevels = new Dictionary<int, string>();
		FingerPrint = new FingerPrint();
		long maximumPlayerId = GameStateStore.GetMaximumPlayerId();
		MaxPlayerID = (int)Math.Min(int.MaxValue, maximumPlayerId);
		MaxAllianceID = 0;
		m_vAvatarSeed = maximumPlayerId;
		m_vAllianceSeed = MaxAllianceID;
		HomeDefault = GameStateStore.ReadAssetOrState("Gamefiles/level/starting_home.json");
		TimerReferenceMysql = new System.Threading.Timer(SaveHBSimple, null, 300000, 60000);
		Logger.Say($"MongoDB player persistence initialized (maximum player ID {maximumPlayerId}).");
	}

	private static void SaveRedis(object state)
	{
		SaveHBSimple(state);
	}

	private static int _saveInProgress;

	private static void SaveHBSimple(object state)
	{
		if (Interlocked.Exchange(ref _saveInProgress, 1) != 0) return;
		try
		{
			ResourcesManager.RetryPendingPlayerSaves();
			m_vDatabase.Save(ResourcesManager.m_vInMemoryLevels.Values.ToList()).GetAwaiter().GetResult();
			Logger.Write($"[MongoDB] autosaved {ResourcesManager.m_vInMemoryLevels.Count} online player(s).");
		}
		catch (Exception ex)
		{
			// No fallback: online/dirty levels stay in memory for the next retry.
			Logger.WriteError("[MongoDB] autosave failed; unsaved player state retained: " + ex.Message);
		}
		finally { Volatile.Write(ref _saveInProgress, 0); }
	}

	public static Level GetRandomOnlinePlayer()
	{
		int index = new Random().Next(0, ResourcesManager.m_vInMemoryLevels.Count);
		return ResourcesManager.m_vInMemoryLevels.Values.ToList().ElementAt(index);
	}

	public static void LoadNpcLevels()
	{
		int num = 0;
		NpcLevels.Add(17000000, new StreamReader("Gamefiles/level/NPC/tutorial_npc.json").ReadToEnd());
		NpcLevels.Add(17000001, new StreamReader("Gamefiles/level/NPC/tutorial_npc2.json").ReadToEnd());
		for (int i = 2; i < 50; i++)
		{
			using (StreamReader streamReader = new StreamReader("Gamefiles/level/NPC/level" + (i + 1) + ".json"))
			{
				NpcLevels.Add(i + 17000000, streamReader.ReadToEnd());
			}
			num++;
		}
		Logger.Say($"NPC Levels  have been succesfully loaded. ({num})");
	}

	public static void RemoveInMemoryAlliance(long id)
	{
	}

	public void Dispose()
	{
		TimerReferenceRedis?.Dispose();
		TimerReferenceMysql?.Dispose();
		TimerReferenceRedis = null;
		TimerReferenceMysql = null;
	}

	public static JObject getRankingList()
	{
		JArray jArray = new JArray();
		int order = 0;
		foreach (long num in GameStateStore.GetPlayerIds())
		{
			ClientAvatar clientAvatar = new ClientAvatar();
			clientAvatar.homeBaseManager = new HomeBaseManager(num, "testtesttoken");
			clientAvatar.LoadFromJSONHBSimple(num, "testtesttoken");
			JObject item = new JObject
			{
				{ "PlayerID", clientAvatar.UserID },
				{ "PlayerName", clientAvatar.AvatarName },
				{ "Order", order++ },
				{ "Score", clientAvatar.m_vScore },
				{ "PreviousOrder", clientAvatar.m_vScore },
				{ "Level", clientAvatar.AvatarLevel },
				{ "NumberOnePosCounter", clientAvatar.NumberOnePosCounter },
				{ "VisitPlayerID", clientAvatar.UserID },
				{ "Region", "CN" },
				{ "AllianceID", clientAvatar.AllianceId },
				{ "AllianceName", clientAvatar.AllianceName },
				{ "AllianceBadgeData", clientAvatar.AllianceBadge }
			};
			jArray.Add(item);
		}
		return new JObject
		{
			{ "RankingType", 1 },
			{ "players", jArray }
		};
	}
}
