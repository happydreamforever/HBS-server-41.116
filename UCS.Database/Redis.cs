using StackExchange.Redis;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database;

internal class Redis
{
	internal static IDatabase Players;

	internal static IDatabase Clans;

	internal static IDatabase ClanWars;

	internal static IDatabase Battles;

	internal Redis()
	{
		ConnectionMultiplexer connectionMultiplexer = ConnectionMultiplexer.Connect(new ConfigurationOptions
		{
			EndPoints = { 
			{
				Utils.ParseConfigString("RedisIPAddress"),
				Utils.ParseConfigInt("RedisPort")
			} },
			Password = Utils.ParseConfigString("RedisPassword"),
			ClientName = GetType().Assembly.FullName
		});
		Players = connectionMultiplexer.GetDatabase(0);
		Clans = connectionMultiplexer.GetDatabase(1);
		Logger.Say("Redis Database has been succesfully loaded.");
	}
}
