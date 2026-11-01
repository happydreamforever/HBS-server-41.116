using System.Collections.Generic;
using MongoDB.Bson;
using MongoDB.Driver;

namespace UCS.Database;

// MongoDB-backed coop mission configuration table. One document per operation:
// { MissionId, Difficulty, RequiredBuildingCount, BaseCount, IntelCost }. Seeded
// from the built-in table the first time it is read; afterwards the database is
// authoritative (edit between restarts, no rebuild needed).
internal class MongoCoopMission
{
    public static List<BsonDocument> LoadAll()
    {
        return Mongo.CoopMissionConfigs.Find(Builders<BsonDocument>.Filter.Empty)
            .Sort(Builders<BsonDocument>.Sort.Ascending("MissionId")).ToList();
    }

    public static void InsertSeed(List<BsonDocument> seed)
    {
        Mongo.CoopMissionConfigs.InsertMany(seed);
    }
}
