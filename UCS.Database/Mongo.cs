using System;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database;

internal class Mongo
{
    internal static IMongoDatabase Database;
    internal static MongoClient Client;

    static Mongo()
    {
        var connectionString = Utils.ParseConfigString("MongoConnectionString", "mongodb://localhost:27017");
        var databaseName = Utils.ParseConfigString("MongoDatabaseName", "ubsdb");
        var settings = MongoClientSettings.FromConnectionString(connectionString);
        // Bound failures when the URI does not provide a selection deadline.
        if (connectionString.IndexOf("serverSelectionTimeoutMS=", StringComparison.OrdinalIgnoreCase) < 0)
            settings.ServerSelectionTimeout = TimeSpan.FromSeconds(10);
        Client = new MongoClient(settings);
        Database = Client.GetDatabase(databaseName).WithWriteConcern(WriteConcern.WMajority)
            .WithReadPreference(ReadPreference.Primary);
        Logger.Say("MongoDB Database has been succesfully loaded.");
    }

    internal static IMongoCollection<BsonDocument> Players => Database.GetCollection<BsonDocument>("Players");

    internal static IMongoCollection<BsonDocument> Clans => Database.GetCollection<BsonDocument>("Clans");

    internal static IMongoCollection<BsonDocument> CoopMissionConfigs => Database.GetCollection<BsonDocument>("CoopMissionConfigs");

    internal static IMongoCollection<BsonDocument> Users => Database.GetCollection<BsonDocument>("Users");

    internal static IMongoCollection<BsonDocument> PlayerSaves => Database.GetCollection<BsonDocument>("PlayerSaves");

    internal static BsonDocument FindPlayer(long playerId)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("PlayerId", playerId);
            return Players.Find(filter).FirstOrDefault();
        }
        catch (Exception ex)
        {
            Logger.WriteError($"Mongo.FindPlayer failed for PlayerID {playerId}: {ex.Message}");
            return null;
        }
    }

    internal static IMongoCollection<BsonDocument> ActivityLogs => Database.GetCollection<BsonDocument>("ActivityLogs");
    internal static IMongoCollection<BsonDocument> ActivityStreams => Database.GetCollection<BsonDocument>("ActivityStreams");
    internal static IMongoCollection<BsonDocument> ActivityMeta => Database.GetCollection<BsonDocument>("ActivityMeta");

    internal static async Task EnsureActivityLogIndexesAsync()
    {
        try
        {
            var collection = ActivityLogs;

            var avatarIndex = new CreateIndexModel<BsonDocument>(
                Builders<BsonDocument>.IndexKeys.Ascending("AvatarId"),
                new CreateIndexOptions { Name = "idx_avatar_timestamp", Background = true }
            );

            var timestampIndex = new CreateIndexModel<BsonDocument>(
                Builders<BsonDocument>.IndexKeys.Descending("Timestamp"),
                new CreateIndexOptions { Name = "idx_timestamp", Background = true }
            );

            var streamIndex = new CreateIndexModel<BsonDocument>(
                Builders<BsonDocument>.IndexKeys.Ascending("StreamType"),
                new CreateIndexOptions { Name = "idx_streamtype", Background = true }
            );

            await collection.Indexes.CreateManyAsync(new[] { avatarIndex, timestampIndex, streamIndex });
            Logger.Say("Activity log indexes created successfully");
        }
        catch (Exception ex)
        {
            Logger.WriteError($"Mongo failed to create ActivityLog indexes: {ex.Message}");
        }
    }
}
