using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
using UCS.Files;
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
			Logger.WriteDebug("test before creating player_level");
			Level result = new Level(m_vAvatarSeed + 1, null);
			Logger.WriteDebug($"m_vAvatarSeed(before ++): {m_vAvatarSeed}");
			m_vAvatarSeed++;
			return result;
		}
	}

	private static long GetMaxPlayerId(string directory_path)
	{
		try
		{
			string[] files = Directory.GetFiles(directory_path, "*.json");
			if (files.Length == 0)
			{
				Console.WriteLine("没有找到任何文件。");
				return 0L;
			}
			long num = 0L;
			string text = "";
			string[] array = files;
			foreach (string text2 in array)
			{
				if (long.TryParse(Path.GetFileNameWithoutExtension(text2), out var result) && result > num)
				{
					num = result;
					text = text2;
				}
			}
			Logger.WriteDebug($"MaxPlayerID: {num}");
			return num;
		}
		catch (Exception ex)
		{
			Console.WriteLine("发生错误: " + ex.Message);
			return 0L;
		}
	}

	public ObjectManager()
	{
		m_vTimerCanceled = false;
		m_vDatabase = new DatabaseManager();
		NpcLevels = new Dictionary<int, string>();
		FingerPrint = new FingerPrint();
		string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
		Directory.CreateDirectory("Saves/pp");
		MaxPlayerID = (int)GetMaxPlayerId("Saves/pp");
		MaxAllianceID = 0;
		m_vAvatarSeed = MaxPlayerID;
		m_vAllianceSeed = MaxAllianceID;
		HomeDefault = File.ReadAllText("Gamefiles/level/starting_home.json");
		if (UCS.Core.Settings.Constants.UseCacheServer)
		{
			TimerReferenceRedis = new System.Threading.Timer(SaveRedis, null, 10000, 40000);
		}
		TimerReferenceMysql = new System.Threading.Timer(SaveHBSimple, null, 300000, 60000);
		Logger.Say($"HBSimple Database has been successfully loaded.({Convert.ToInt32(MaxPlayerID)} players)");
	}

	private static void SaveRedis(object state)
	{
		if (!UCS.Core.Settings.Constants.UseCacheServer || UCS.Database.Redis.Players == null)
		{
			return;
		}
		m_vDatabase.Save(ResourcesManager.m_vInMemoryLevels.Values.ToList(), Save.Redis);
	}

	private static async void SaveHBSimple(object state)
	{
		m_vDatabase.Save(ResourcesManager.m_vInMemoryLevels.Values.ToList()).Wait();
		DateTime now_local = DateTime.Now;
		Logger.Write($"[{now_local.Hour}:{now_local.Minute}:{now_local.Second}] 已自动保存 {ResourcesManager.m_vInMemoryLevels.Count} 个在线玩家的存档。");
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
		if (TimerReferenceRedis != null && TimerReferenceMysql != null)
		{
			TimerReferenceRedis.Dispose();
			TimerReferenceMysql.Dispose();
			TimerReferenceRedis = null;
			TimerReferenceMysql = null;
		}
	}

	public static JObject getRankingList()
	{
		JArray jArray = new JArray();
		for (int i = 0; i <= MaxPlayerID; i++)
		{
			int num = i;
			if (!File.Exists($"Saves/pp/{num}.json"))
			{
				Logger.WriteDebug($"ObjectManager.getRankingList: PlayerID {num} 不存在！");
				num = 0;
			}
			ClientAvatar clientAvatar = new ClientAvatar();
			clientAvatar.homeBaseManager = new HomeBaseManager(num, "testtesttoken");
			clientAvatar.LoadFromJSONHBSimple(num, "testtesttoken");
			JObject item = new JObject
			{
				{ "PlayerID", clientAvatar.UserID },
				{ "PlayerName", clientAvatar.AvatarName },
				{ "Order", i },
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
