using System.Collections.Generic;
using MongoDB.Bson;

namespace UCS.Database;

internal class MongoPlayer
{
    public static void SavePlayer(long id, string avatarJson, string homeJson) =>
        GameStateStore.WritePlayer(id, avatarJson, homeJson);
    public static BsonDocument FindPlayer(long id)
    {
        if (!GameStateStore.TryReadPlayer(id, out string avatar, out string home)) return null;
        return new BsonDocument { { "PlayerId", id }, { "Avatar", avatar }, { "GameObjects", home } };
    }
    public static List<long> GetAllPlayerIds() => GameStateStore.GetPlayerIds();
}
