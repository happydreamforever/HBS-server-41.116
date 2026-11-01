using System;
using System.Collections.Generic;
using MongoDB.Bson;
using MongoDB.Driver;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database;

internal class MongoClan
{
    // Throwing (instead of logging) matters: the alliance manager rolls its
    // in-memory state back when a persist fails, which it can only do if the
    // failure is visible here.
    public static void SaveClan(long clanId, string data)
    {
        var filter = Builders<BsonDocument>.Filter.Eq("ClanId", clanId);
        var update = Builders<BsonDocument>.Update
            .Set("Data", data)
            .Set("LastUpdateTime", DateTime.UtcNow);
        Mongo.Clans.UpdateOne(filter, update, new UpdateOptions { IsUpsert = true });
    }

    // One document per task force: { _id, ClanId, Data = Alliance JSON, LastUpdateTime }.
    // Returns the Data payloads; corrupt entries are reported and skipped so a
    // single bad document cannot take down every login (EnsureLoaded runs there).
    public static List<string> LoadAllData()
    {
        var result = new List<string>();
        foreach (var doc in Mongo.Clans.Find(Builders<BsonDocument>.Filter.Empty).ToList())
        {
            if (!doc.Contains("Data")) continue;
            string data = doc["Data"].ToString();
            if (string.IsNullOrWhiteSpace(data))
            {
                long id = doc.Contains("ClanId") && doc["ClanId"].IsNumeric ? doc["ClanId"].AsInt64 : -1;
                Logger.WriteError($"MongoClan.LoadAllData skipped empty Data for ClanID {id}");
                continue;
            }
            result.Add(data);
        }
        return result;
    }

    public static void DeleteClan(long clanId)
    {
        Mongo.Clans.DeleteOne(Builders<BsonDocument>.Filter.Eq("ClanId", clanId));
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
            var all = Mongo.Clans.Find(_ => true)
                .Project(Builders<BsonDocument>.Projection.Include("ClanId").Exclude("_id")).ToList();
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
