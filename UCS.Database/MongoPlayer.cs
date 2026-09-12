using System;
using System.Collections.Generic;
using MongoDB.Bson;
using MongoDB.Driver;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database;

internal class MongoPlayer
{
    public static void SavePlayer(long playerId, string avatarJson, string gameObjectsJson)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("PlayerId", playerId);
            var update = Builders<BsonDocument>.Update
                .Set("Avatar", avatarJson)
                .Set("GameObjects", gameObjectsJson)
                .Set("UpdatedAt", DateTime.UtcNow);
            Mongo.Players.UpdateOne(filter, update, new UpdateOptions { IsUpsert = true });
        }
        catch (Exception ex)
        {
            Logger.WriteError($"MongoPlayer.SavePlayer failed for PlayerID {playerId}: {ex.Message}");
        }
    }

    public static BsonDocument FindPlayer(long playerId)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("PlayerId", playerId);
            return Mongo.Players.Find(filter).FirstOrDefault();
        }
        catch (Exception ex)
        {
            Logger.WriteError($"MongoPlayer.FindPlayer failed for PlayerID {playerId}: {ex.Message}");
            return null;
        }
    }

    public static List<long> GetAllPlayerIds()
    {
        try
        {
            var all = Mongo.Players.Find(_ => true).ToList();
            var result = new List<long>();
            foreach (var doc in all)
            {
                if (doc.Contains("PlayerId"))
                    result.Add(doc["PlayerId"].AsInt64);
            }
            return result;
        }
        catch (Exception ex)
        {
            Logger.WriteError($"MongoPlayer.GetAllPlayerIds failed: {ex.Message}");
            return new List<long>();
        }
    }
}