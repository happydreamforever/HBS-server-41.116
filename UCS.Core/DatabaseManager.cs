using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MySql.Data.MySqlClient;
using UCS.Core.Settings;
using UCS.Database;
using UCS.Logic;
using UCS.Logic.Enums;

namespace UCS.Core;

internal class DatabaseManager
{
	internal string Mysql;

	public void CreateAccount(Level l)
	{
		try
		{
		}
		catch (Exception)
		{
		}
	}

	public Level GetAccount(long playerId)
	{
		try
		{
			Level level = null;
			if (Constants.UseCacheServer)
			{
				string text = Redis.Players.StringGet(playerId.ToString()).ToString();
				if (!string.IsNullOrEmpty(text) && text.Contains("#:#:#:#"))
				{
					string[] array = text.Split(new string[1] { "#:#:#:#" }, StringSplitOptions.None);
					if (!string.IsNullOrEmpty(array[0]) && !string.IsNullOrEmpty(array[1]))
					{
						level = new Level();
						level.Avatar.LoadFromJSON(array[0]);
						level.LoadFromJSON(array[1]);
					}
				}
				else
				{
					using Mysql mysql = new Mysql();
					Player player = mysql.Player.Find(playerId);
					if (player != null)
					{
						level = new Level();
						level.Avatar.LoadFromJSON(player.Avatar);
						level.LoadFromJSON(player.GameObjects);
						Redis.Players.StringSet(playerId.ToString(), player.Avatar + "#:#:#:#" + player.GameObjects, TimeSpan.FromHours(4.0));
					}
				}
			}
			else
			{
				using Mysql mysql2 = new Mysql();
				Player player2 = mysql2.Player.Find(playerId);
				if (player2 != null)
				{
					level = new Level();
					level.Avatar.LoadFromJSON(player2.Avatar);
					level.LoadFromJSON(player2.GameObjects);
				}
			}
			return level;
		}
		catch (Exception)
		{
			return null;
		}
	}

	public List<long> GetAllPlayerIds()
	{
		List<long> list = new List<long>();
		using (Mysql mysql = new Mysql())
		{
			list.AddRange(mysql.Player.Select((Player p) => p.PlayerId));
		}
		return list;
	}

	public List<long> GetAllClanIds()
	{
		List<long> list = new List<long>();
		using (Mysql mysql = new Mysql())
		{
			list.AddRange(mysql.Clan.Select((Clan p) => p.ClanId));
		}
		return list;
	}

	public long GetMaxAllianceId()
	{
		int num = -1;
		using (MySqlConnection mySqlConnection = new MySqlConnection(Mysql))
		{
			mySqlConnection.Open();
			using MySqlCommand mySqlCommand = new MySqlCommand("SELECT coalesce(MAX(ClanId), 0) FROM Clan", mySqlConnection);
			mySqlCommand.Prepare();
			num = Convert.ToInt32(mySqlCommand.ExecuteScalar());
		}
		return num;
	}

	public long GetMaxPlayerId()
	{
		try
		{
			int num = -1;
			return num;
		}
		catch (Exception ex)
		{
			Logger.Say();
			Logger.Error("An exception occured when reconnecting to the MySQL Server.");
			Logger.Error("Please check your database configuration!");
			Logger.Error(ex.Message);
			Console.ReadKey();
			UCSControl.UCSRestart();
		}
		return 0L;
	}

	public async Task Save(Level avatar)
	{
		try
		{
			if (Constants.UseCacheServer)
			{
				Redis.Players.StringSet(avatar.Avatar.UserID.ToString(), avatar.Avatar.SaveToJSON + "#:#:#:#" + avatar.SaveToJSON, TimeSpan.FromHours(4.0));
			}
			using Mysql context = new Mysql();
			Player p = await context.Player.FindAsync(avatar.Avatar.UserID);
			if (p != null)
			{
				p.Avatar = avatar.Avatar.SaveToJSON;
				p.GameObjects = avatar.SaveToJSON;
			}
			await context.SaveChangesAsync();
		}
		catch (Exception ex)
		{
			Exception e = ex;
			Logger.WriteDebug("错误在DataBaseManager.Save");
			Logger.WriteDebug("【异常类型】 " + e.ToString());
			Logger.WriteDebug("【异常来源】 " + e.Message);
			Logger.WriteDebug("【错误源】 " + e.Source);
			Logger.WriteDebug("【堆栈信息】 " + e.StackTrace);
		}
	}

	public async Task Save(List<Level> avatars, UCS.Logic.Enums.Save mode = UCS.Logic.Enums.Save.HBSimple)
	{
		try
		{
			switch (mode)
			{
			case UCS.Logic.Enums.Save.Redis:
				if (!Constants.UseCacheServer || Redis.Players == null)
				{
					break;
				}
				foreach (Level pl3 in avatars)
				{
					Redis.Players.StringSet(pl3.Avatar.UserID.ToString(), pl3.Avatar.SaveToJSON + "#:#:#:#" + pl3.SaveToJSON, TimeSpan.FromHours(4.0));
				}
				break;
			case UCS.Logic.Enums.Save.Mysql:
			{
				using (Mysql context = new Mysql())
				{
					foreach (Level pl2 in avatars)
					{
						Player p = context.Player.Find(pl2.Avatar.UserID);
						if (p != null)
						{
							p.Avatar = pl2.Avatar.SaveToJSON;
							p.GameObjects = pl2.SaveToJSON;
						}
					}
					await context.SaveChangesAsync();
				}
				break;
			}
			case UCS.Logic.Enums.Save.HBSimple:
				foreach (Level pl in avatars)
				{
					if (!pl.Avatar.AccountBanned)
					{
						File.WriteAllText($"Saves/pp/{pl.Avatar.UserID}.json", pl.Avatar.SaveTOJSONHBVer);
						pl.homeBaseManager.ProcessAndSave();
						PlayerSaveMysqlMirror.Save(pl);
					}
					else
					{
						Logger.Write($"玩家 {pl.Avatar.UserID} 已被封禁，不会保存存档。");
					}
				}
				break;
			case UCS.Logic.Enums.Save.Both:
				this.Save(avatars, UCS.Logic.Enums.Save.Mysql);
				this.Save(avatars, UCS.Logic.Enums.Save.Redis);
				break;
			}
		}
		catch (Exception)
		{
		}
	}
}
