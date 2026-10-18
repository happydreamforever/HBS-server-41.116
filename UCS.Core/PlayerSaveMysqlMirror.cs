using System;
using System.IO;
using UCS.Database;
using UCS.Logic;

namespace UCS.Core;

internal static class PlayerSaveMysqlMirror
{
	public static void Save(Level level)
	{
		try
		{
			if (level == null || level.Avatar == null || level.homeBaseManager == null)
			{
				return;
			}
			lock (ResourcesManager.GetPlayerLock(level.Avatar.UserID))
			{
				Save(level.Avatar.UserID, level.Avatar.SaveTOJSONHBVer, level.homeBaseManager.jsonObject.ToString());
			}
		}
		catch (Exception ex)
		{
			Logger.WriteError("PlayerSaveMysqlMirror.Save(Level) failed: " + ex.Message);
		}
	}

	public static void Save(long playerId, string avatarJson, string homeJson)
	{
		if (playerId <= 0 || string.IsNullOrEmpty(avatarJson) || string.IsNullOrEmpty(homeJson))
		{
			return;
		}
		lock (ResourcesManager.GetPlayerLock(playerId))
		{
			// The disk pp/level files are the single source of truth: the game
			// LOGIN loads Saves/pp/<id>.json (ClientAvatar
			// LoadFromJSONHBSimple), while the MySQL rows are only a copy.
			// UpsertJsonFile below writes a DB ROW keyed by the path, not the
			// file — live 10/17 showed explore-time saves therefore never
			// reaching disk, and a relogin reverting exploredRegions to a
			// months-old [0..9] while pvp_targets.json (a plain disk file)
			// survived. Write the files here too so every save path (explore,
			// battle settle, logout, admin) lands on disk.
			try
			{
				Directory.CreateDirectory("Saves/pp");
				Directory.CreateDirectory("Saves/level");
				File.WriteAllText($"Saves/pp/{playerId}.json", avatarJson);
				File.WriteAllText($"Saves/level/{playerId}.json", homeJson);
			}
			catch (Exception ex)
			{
				Logger.WriteError($"PlayerSaveMysqlMirror.Save disk write failed for PlayerID {playerId}: {ex.Message}");
			}
			PlayerSaveRepository repository = new PlayerSaveRepository();
			repository.Upsert(playerId, avatarJson, homeJson);
			repository.UpsertAvatarRows(playerId, avatarJson);
			repository.UpsertHomeRows(playerId, homeJson);
			repository.UpsertJsonFile($"Saves/pp/{playerId}.json", avatarJson);
			repository.UpsertJsonFile($"Saves/level/{playerId}.json", homeJson);
		}
	}

	public static void Ensure(long playerId, string avatarJson, string homeJson)
	{
		if (playerId <= 0 || string.IsNullOrEmpty(avatarJson) || string.IsNullOrEmpty(homeJson))
		{
			return;
		}
		lock (ResourcesManager.GetPlayerLock(playerId))
		{
			PlayerSaveRepository repository = new PlayerSaveRepository();
			repository.Ensure(playerId, avatarJson, homeJson);
			repository.UpsertAvatarRows(playerId, avatarJson);
			repository.UpsertHomeRows(playerId, homeJson);
			repository.UpsertJsonFile($"Saves/pp/{playerId}.json", avatarJson);
			repository.UpsertJsonFile($"Saves/level/{playerId}.json", homeJson);
		}
	}

	public static void SaveHome(long playerId, string homeJson)
	{
		if (playerId <= 0 || string.IsNullOrEmpty(homeJson))
		{
			return;
		}
		lock (ResourcesManager.GetPlayerLock(playerId))
		{
			new PlayerSaveRepository().UpsertHomeRows(playerId, homeJson);
		}
	}

	public static void SaveJsonFile(string filePath, string jsonContent)
	{
		if (string.IsNullOrEmpty(filePath) || string.IsNullOrEmpty(jsonContent))
		{
			return;
		}
		new PlayerSaveRepository().UpsertJsonFile(filePath, jsonContent);
	}

	public static (int Saved, int Skipped, int Failed) MigrateJsonSavesToMysql()
	{
		int saved = 0;
		int skipped = 0;
		int failed = 0;
		PlayerSaveRepository repository = new PlayerSaveRepository();
		Directory.CreateDirectory("Saves/pp");
		Directory.CreateDirectory("Saves/level");
		foreach (string avatarPath in Directory.GetFiles("Saves/pp", "*.json"))
		{
			string fileName = Path.GetFileNameWithoutExtension(avatarPath);
			if (!long.TryParse(fileName, out long playerId) || playerId <= 0)
			{
				skipped++;
				continue;
			}
			if (!repository.UserExists(playerId))
			{
				skipped++;
				continue;
			}
			try
			{
				string avatarJson = File.ReadAllText(avatarPath);
				string homePath = $"Saves/level/{playerId}.json";
				string homeJson = File.Exists(homePath) ? File.ReadAllText(homePath) : File.ReadAllText("Gamefiles/level/starting_home.json");
				bool savedPlayerSave = repository.Upsert(playerId, avatarJson, homeJson);
				bool savedAvatarRows = repository.UpsertAvatarRows(playerId, avatarJson);
				bool savedHomeRows = repository.UpsertHomeRows(playerId, homeJson);
				repository.UpsertJsonFile(avatarPath, avatarJson);
				repository.UpsertJsonFile(homePath, homeJson);
				if (savedPlayerSave && savedAvatarRows && savedHomeRows)
				{
					saved++;
				}
				else
				{
					failed++;
				}
			}
			catch (Exception ex)
			{
				failed++;
				Logger.WriteError($"PlayerSaveMysqlMirror.MigrateJsonSavesToMysql failed for PlayerID {playerId}: {ex.Message}");
			}
		}
		return (saved, skipped, failed);
	}
}
