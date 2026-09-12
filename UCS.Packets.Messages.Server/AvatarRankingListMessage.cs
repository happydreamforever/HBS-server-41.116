using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UCS.Core;
using UCS.Helpers.List;

namespace UCS.Packets.Messages.Server;

internal class AvatarRankingListMessage : Message
{
	public int RankingType;

	public AvatarRankingListMessage(Device client)
		: base(client)
	{
		Identifier = 24403;
	}

	internal override void Encode()
	{
		JObject jObject;
		if (RankingType == 1)
		{
			jObject = new JObject();
			try
			{
				jObject = ObjectManager.getRankingList();
			}
			catch (Exception ex)
			{
				Logger.WriteDebug("ExceptionTracer发现了异常！");
				Logger.WriteDebug("【异常类型】 " + ex.ToString());
				Logger.WriteDebug("【异常来源】 " + ex.Message);
				Logger.WriteDebug("【错误源】 " + ex.Source);
				Logger.WriteDebug("【堆栈信息】 " + ex.StackTrace);
				Logger.WriteDebug("异常报告完毕！");
			}
		}
		else
		{
			jObject = JObject.Parse(File.ReadAllText("Config/top_global_players.json"));
		}
		Data.AddInt(((JArray)jObject["players"]).Count);
		foreach (JToken item in (IEnumerable<JToken>)jObject["players"])
		{
			Data.AddLong(item.Value<long>("PlayerID"));
			if (item.Value<string>("PlayerName").Equals("AVATAR_DISPLAY"))
			{
				Data.AddString($"你的玩家ID: {Device.Player.Avatar.UserID}");
			}
			else
			{
				Data.AddString(item.Value<string>("PlayerName"));
			}
			Data.AddInt(item.Value<int>("Order"));
			Data.AddInt(item.Value<int>("Score"));
			Data.AddInt(item.Value<int>("PreviousOrder"));
			Data.AddInt(item.Value<int>("Level"));
			Data.AddInt(item.Value<int>("NumberOnePosCounter"));
			Data.AddLong(item.Value<long>("VisitPlayerID"));
			Data.AddString(item.Value<string>("Region"));
			Data.AddHexa("01");
			Data.AddLong(item.Value<long>("AllianceID"));
			Data.AddString(item.Value<string>("AllianceName"));
			Data.AddInt(item.Value<int>("AllianceBadgeData"));
		}
		Data.AddInt(jObject.Value<int>("RankingType"));
	}
}
