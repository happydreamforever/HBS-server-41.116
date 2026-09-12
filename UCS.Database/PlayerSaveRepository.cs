using System;
using MySql.Data.MySqlClient;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database;

internal sealed class PlayerSaveRepository
{
	private static readonly object SchemaLock = new object();

	private static bool SchemaEnsured;

	private readonly string _connectionString;

	public PlayerSaveRepository()
		: this(GetDefaultConnectionString())
	{
	}

	public PlayerSaveRepository(string connectionString)
	{
		_connectionString = string.IsNullOrEmpty(connectionString) ? GetDefaultConnectionString() : connectionString;
		EnsureSchema();
	}

	public bool Upsert(long playerId, string avatarJson, string homeJson)
	{
		try
		{
			using MySqlConnection conn = new MySqlConnection(_connectionString);
			conn.Open();
			using MySqlCommand cmd = new MySqlCommand(
				@"INSERT INTO player_saves (player_id, avatar_json, home_json)
				  SELECT @player_id, @avatar_json, @home_json
				  FROM users
				  WHERE id = @player_id
				  ON DUPLICATE KEY UPDATE
				      avatar_json = VALUES(avatar_json),
				      home_json = VALUES(home_json),
				      updated_at = CURRENT_TIMESTAMP", conn);
			cmd.Parameters.AddWithValue("@player_id", playerId);
			cmd.Parameters.AddWithValue("@avatar_json", avatarJson);
			cmd.Parameters.AddWithValue("@home_json", homeJson);
			int affected = cmd.ExecuteNonQuery();
			return affected > 0 || UserExists(playerId);
		}
		catch (Exception ex)
		{
			Logger.WriteError($"PlayerSaveRepository.Upsert failed for PlayerID {playerId}: {ex.Message}");
			return false;
		}
	}

	public bool Ensure(long playerId, string avatarJson, string homeJson)
	{
		try
		{
			using MySqlConnection conn = new MySqlConnection(_connectionString);
			conn.Open();
			using MySqlCommand cmd = new MySqlCommand(
				@"INSERT IGNORE INTO player_saves (player_id, avatar_json, home_json)
				  SELECT @player_id, @avatar_json, @home_json
				  FROM users
				  WHERE id = @player_id", conn);
			cmd.Parameters.AddWithValue("@player_id", playerId);
			cmd.Parameters.AddWithValue("@avatar_json", avatarJson);
			cmd.Parameters.AddWithValue("@home_json", homeJson);
			int affected = cmd.ExecuteNonQuery();
			return affected > 0 || UserExists(playerId);
		}
		catch (Exception ex)
		{
			Logger.WriteError($"PlayerSaveRepository.Ensure failed for PlayerID {playerId}: {ex.Message}");
			return false;
		}
	}

	public bool UserExists(long playerId)
	{
		try
		{
			using MySqlConnection conn = new MySqlConnection(_connectionString);
			conn.Open();
			using MySqlCommand cmd = new MySqlCommand("SELECT 1 FROM users WHERE id = @player_id LIMIT 1", conn);
			cmd.Parameters.AddWithValue("@player_id", playerId);
			return cmd.ExecuteScalar() != null;
		}
		catch (Exception ex)
		{
			Logger.WriteError($"PlayerSaveRepository.UserExists failed for PlayerID {playerId}: {ex.Message}");
			return false;
		}
	}

	public bool UpsertAvatarRows(long playerId, string avatarJson)
	{
		try
		{
			JObject avatar = JObject.Parse(avatarJson);
			using MySqlConnection conn = new MySqlConnection(_connectionString);
			conn.Open();
			if (!UserExists(conn, playerId))
			{
				return false;
			}
			using MySqlTransaction tx = conn.BeginTransaction();
			using (MySqlCommand delete = new MySqlCommand("DELETE FROM avatars WHERE player_id = @player_id", conn, tx))
			{
				delete.Parameters.AddWithValue("@player_id", playerId);
				delete.ExecuteNonQuery();
			}
			using MySqlCommand insert = new MySqlCommand(
				@"INSERT INTO avatars (player_id, field_name, field_json)
				  VALUES (@player_id, @field_name, @field_json)", conn, tx);
			insert.Parameters.Add("@player_id", MySqlDbType.Int64);
			insert.Parameters.Add("@field_name", MySqlDbType.VarChar);
			insert.Parameters.Add("@field_json", MySqlDbType.LongText);
			foreach (JProperty property in avatar.Properties())
			{
				insert.Parameters["@player_id"].Value = playerId;
				insert.Parameters["@field_name"].Value = property.Name;
				insert.Parameters["@field_json"].Value = property.Value.ToString(Formatting.None);
				insert.ExecuteNonQuery();
			}
			tx.Commit();
			return true;
		}
		catch (Exception ex)
		{
			Logger.WriteError($"PlayerSaveRepository.UpsertAvatarRows failed for PlayerID {playerId}: {ex.Message}");
			return false;
		}
	}

	public bool UpsertJsonFile(string filePath, string jsonContent)
	{
		try
		{
			using MySqlConnection conn = new MySqlConnection(_connectionString);
			conn.Open();
			using MySqlCommand cmd = new MySqlCommand(
				@"INSERT INTO json_file_saves (file_path, json_content)
				  VALUES (@file_path, @json_content)
				  ON DUPLICATE KEY UPDATE
				      json_content = VALUES(json_content),
				      updated_at = CURRENT_TIMESTAMP", conn);
			cmd.Parameters.AddWithValue("@file_path", filePath);
			cmd.Parameters.AddWithValue("@json_content", jsonContent);
			cmd.ExecuteNonQuery();
			return true;
		}
		catch (Exception ex)
		{
			Logger.WriteError($"PlayerSaveRepository.UpsertJsonFile failed for {filePath}: {ex.Message}");
			return false;
		}
	}

	public bool UpsertHomeRows(long playerId, string homeJson)
	{
		try
		{
			JObject home = JObject.Parse(homeJson);
			using MySqlConnection conn = new MySqlConnection(_connectionString);
			conn.Open();
			if (!UserExists(conn, playerId))
			{
				return false;
			}
			using MySqlTransaction tx = conn.BeginTransaction();
			ReplaceHomeArray(conn, tx, playerId, "home_buildings", home["buildings"] as JArray);
			ReplaceHomeArray(conn, tx, playerId, "home_obstacles", home["obstacles"] as JArray);
			ReplaceHomeArray(conn, tx, playerId, "home_traps", home["traps"] as JArray);
			ReplaceHomeArray(conn, tx, playerId, "home_decos", home["decos"] as JArray);
			ReplaceHomeArray(conn, tx, playerId, "home_resource_ships", home["resource_ships"] as JArray);
			ReplaceHomeState(conn, tx, playerId, home);
			tx.Commit();
			return true;
		}
		catch (Exception ex)
		{
			Logger.WriteError($"PlayerSaveRepository.UpsertHomeRows failed for PlayerID {playerId}: {ex.Message}");
			return false;
		}
	}

	private void EnsureSchema()
	{
		if (SchemaEnsured)
		{
			return;
		}
		lock (SchemaLock)
		{
			if (SchemaEnsured)
			{
				return;
			}
			try
			{
				using MySqlConnection conn = new MySqlConnection(_connectionString);
				conn.Open();
				using MySqlCommand cmd = new MySqlCommand(
					@"CREATE TABLE IF NOT EXISTS player_saves (
					    player_id   BIGINT   NOT NULL,
					    avatar_json LONGTEXT NOT NULL,
					    home_json   LONGTEXT NOT NULL,
					    created_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
					    updated_at  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
					    PRIMARY KEY (player_id),
					    CONSTRAINT fk_player_saves_user
					        FOREIGN KEY (player_id) REFERENCES users(id)
					        ON DELETE CASCADE
					  ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4", conn);
				cmd.ExecuteNonQuery();
				using MySqlCommand avatars = new MySqlCommand(
					@"CREATE TABLE IF NOT EXISTS avatars (
					    player_id  BIGINT       NOT NULL,
					    field_name VARCHAR(128) NOT NULL,
					    field_json LONGTEXT     NOT NULL,
					    created_at DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
					    updated_at DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
					    PRIMARY KEY (player_id, field_name),
					    CONSTRAINT fk_avatars_user
					        FOREIGN KEY (player_id) REFERENCES users(id)
					        ON DELETE CASCADE
					  ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4", conn);
				avatars.ExecuteNonQuery();
				ExecuteSchema(conn, @"CREATE TABLE IF NOT EXISTS json_file_saves (
					    file_path    VARCHAR(512) NOT NULL,
					    json_content LONGTEXT     NOT NULL,
					    created_at   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
					    updated_at   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
					    PRIMARY KEY (file_path)
					  ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
				EnsureHomeTable(conn, "home_buildings", "fk_home_buildings_user");
				EnsureHomeTable(conn, "home_obstacles", "fk_home_obstacles_user");
				EnsureHomeTable(conn, "home_traps", "fk_home_traps_user");
				EnsureHomeTable(conn, "home_decos", "fk_home_decos_user");
				EnsureHomeTable(conn, "home_resource_ships", "fk_home_resource_ships_user");
				ExecuteSchema(conn, @"CREATE TABLE IF NOT EXISTS home_state (
					    player_id  BIGINT       NOT NULL,
					    field_name VARCHAR(128) NOT NULL,
					    field_json LONGTEXT     NOT NULL,
					    updated_at DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
					    PRIMARY KEY (player_id, field_name),
					    CONSTRAINT fk_home_state_user FOREIGN KEY (player_id) REFERENCES users(id) ON DELETE CASCADE
					  ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
				SchemaEnsured = true;
			}
			catch (Exception ex)
			{
				Exception rootCause = ex.GetBaseException();
				Logger.WriteError($"PlayerSaveRepository.EnsureSchema failed: {rootCause.GetType().Name}: {rootCause.Message}");
			}
		}
	}

	private static string GetDefaultConnectionString()
	{
		return Utils.ParseConfigString("MysqlConnectionString", "server=localhost;port=3306;user id=root;password=;CharSet=utf8mb4;database=ubsdb");
	}

	private static bool UserExists(MySqlConnection conn, long playerId)
	{
		using MySqlCommand cmd = new MySqlCommand("SELECT 1 FROM users WHERE id = @player_id LIMIT 1", conn);
		cmd.Parameters.AddWithValue("@player_id", playerId);
		return cmd.ExecuteScalar() != null;
	}

	private static void ExecuteSchema(MySqlConnection conn, string sql)
	{
		using MySqlCommand cmd = new MySqlCommand(sql, conn);
		cmd.ExecuteNonQuery();
	}

	private static void EnsureHomeTable(MySqlConnection conn, string tableName, string foreignKeyName)
	{
		ExecuteSchema(conn, $@"CREATE TABLE IF NOT EXISTS {tableName} (
			    player_id  BIGINT NOT NULL,
			    slot_index INT    NOT NULL,
			    data_id    INT    NULL,
			    item_level INT    NULL,
			    x          INT    NULL,
			    y          INT    NULL,
			    item_json  LONGTEXT NOT NULL,
			    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
			    PRIMARY KEY (player_id, slot_index),
			    CONSTRAINT {foreignKeyName} FOREIGN KEY (player_id) REFERENCES users(id) ON DELETE CASCADE
			  ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
	}

	private static void ReplaceHomeArray(MySqlConnection conn, MySqlTransaction tx, long playerId, string tableName, JArray items)
	{
		using (MySqlCommand delete = new MySqlCommand($"DELETE FROM {tableName} WHERE player_id = @player_id", conn, tx))
		{
			delete.Parameters.AddWithValue("@player_id", playerId);
			delete.ExecuteNonQuery();
		}
		if (items == null)
		{
			return;
		}
		using MySqlCommand insert = new MySqlCommand(
			$@"INSERT INTO {tableName} (player_id, slot_index, data_id, item_level, x, y, item_json)
			   VALUES (@player_id, @slot_index, @data_id, @item_level, @x, @y, @item_json)", conn, tx);
		insert.Parameters.Add("@player_id", MySqlDbType.Int64);
		insert.Parameters.Add("@slot_index", MySqlDbType.Int32);
		insert.Parameters.Add("@data_id", MySqlDbType.Int32);
		insert.Parameters.Add("@item_level", MySqlDbType.Int32);
		insert.Parameters.Add("@x", MySqlDbType.Int32);
		insert.Parameters.Add("@y", MySqlDbType.Int32);
		insert.Parameters.Add("@item_json", MySqlDbType.LongText);
		for (int i = 0; i < items.Count; i++)
		{
			JObject item = items[i] as JObject;
			insert.Parameters["@player_id"].Value = playerId;
			insert.Parameters["@slot_index"].Value = i;
			insert.Parameters["@data_id"].Value = ToDbValue(item?["data"]);
			insert.Parameters["@item_level"].Value = ToDbValue(item?["lvl"]);
			insert.Parameters["@x"].Value = ToDbValue(item?["x"]);
			insert.Parameters["@y"].Value = ToDbValue(item?["y"]);
			insert.Parameters["@item_json"].Value = items[i].ToString(Formatting.None);
			insert.ExecuteNonQuery();
		}
	}

	private static void ReplaceHomeState(MySqlConnection conn, MySqlTransaction tx, long playerId, JObject home)
	{
		using (MySqlCommand delete = new MySqlCommand("DELETE FROM home_state WHERE player_id = @player_id", conn, tx))
		{
			delete.Parameters.AddWithValue("@player_id", playerId);
			delete.ExecuteNonQuery();
		}
		using MySqlCommand insert = new MySqlCommand(
			@"INSERT INTO home_state (player_id, field_name, field_json)
			  VALUES (@player_id, @field_name, @field_json)", conn, tx);
		insert.Parameters.Add("@player_id", MySqlDbType.Int64);
		insert.Parameters.Add("@field_name", MySqlDbType.VarChar);
		insert.Parameters.Add("@field_json", MySqlDbType.LongText);
		foreach (JProperty property in home.Properties())
		{
			if (property.Value is JArray)
			{
				continue;
			}
			insert.Parameters["@player_id"].Value = playerId;
			insert.Parameters["@field_name"].Value = property.Name;
			insert.Parameters["@field_json"].Value = property.Value.ToString(Formatting.None);
			insert.ExecuteNonQuery();
		}
	}

	private static object ToDbValue(JToken token)
	{
		if (token == null || token.Type == JTokenType.Null)
		{
			return DBNull.Value;
		}
		return token.Value<int>();
	}
}
