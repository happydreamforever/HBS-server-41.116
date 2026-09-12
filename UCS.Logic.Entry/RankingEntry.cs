using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UCS.Helpers.List;

namespace UCS.Logic.Entry;

public class RankingEntry
{
	private long PlayerID;

	private string PlayerName;

	private int Order;

	private int Score;

	private int PreviousOrder;

	public virtual byte[] Encode
	{
		get
		{
			List<byte> list = new List<byte>();
			list.AddLong(PlayerID);
			list.AddString(PlayerName);
			list.AddInt(Order);
			list.AddInt(Score);
			list.AddInt(PreviousOrder);
			return list.ToArray();
		}
	}

	public virtual void LoadFromJObject(JObject jobj)
	{
		PlayerID = jobj.Value<long>("PlayerID");
		PlayerName = jobj.Value<string>("PlayerName");
		Order = jobj.Value<int>("Order");
		Score = jobj.Value<int>("Score");
		PreviousOrder = jobj.Value<int>("PreviousOrder");
	}

	public virtual JObject SaveToJObject()
	{
		return new JObject
		{
			{ "PlayerID", PlayerID },
			{ "PlayerName", PlayerName },
			{ "Order", Order },
			{ "Score", Score },
			{ "PreviousOrder", PreviousOrder }
		};
	}
}
