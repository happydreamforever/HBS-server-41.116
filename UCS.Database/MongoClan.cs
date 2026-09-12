using System;
using System.Collections.Generic;
using MongoDB.Bson;
using MongoDB.Driver;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database;

internal class MongoClan
{
    public static void SaveClan(long clanId, string data)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("ClanId", clanId);
            var update = Builders<BsonDocument>.Update
                .Set("Data", data)
                .Set("LastUpdateTime", DateTime.UtcNow);
            Mongo.Clans.UpdateOne(filter, update, new UpdateOptions { IsUpsert = true });
        }
        catch (Exception ex)
        {
            Logger.WriteError($"MongoClan.SaveClan failed for ClanID {clanId}: {ex.Message}");
        }
    }

    public static BsonDocument FindClan(long clanId)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("ClanId", clanId);
            return Mongo.Clans.Find(filter).FirstOrDefault();
        }
        catch (Exception ex)
        {
            Logger.WriteError($"MongoClan.FindClan failed for ClanID {clanId}: {ex.Message}");
            return null;
        }
    }

    public static List<long> GetAllClanIds()
    {
        try
        {
            var all = Mongo.Clans.Find(_ => true).ToList();
            var result = new List<long>();
            foreach (var doc in all)
            {
                if (doc.Contains("ClanId"))
                    result.Add(doc["ClanId"].AsInt64);
            }
            return result;
        }
        catch (Exception ex)
        {
            Logger.WriteError($"MongoClan.GetAllClanIds failed: {ex.Message}");
            return new List<long>();
        }
    }
}