using System;
using MongoDB.Bson;
using MongoDB.Driver;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database;

internal sealed class PlayerSaveMongoRepository
{
    private readonly IMongoCollection<BsonDocument> _playerSaves;

    public PlayerSaveMongoRepository(string databaseName)
    {
        var connectionString = Utils.ParseConfigString("MongoConnectionString", "mongodb://localhost:27017");
        var client = new MongoClient(connectionString);
        var database = client.GetDatabase(databaseName ?? "ubsdb");
        _playerSaves = database.GetCollection<BsonDocument>("PlayerSaves");
    }

    public bool Upsert(long playerId, string avatarJson, string homeJson)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("PlayerId", playerId);
            var update = Builders<BsonDocument>.Update
                .Set("AvatarJson", avatarJson)
                .Set("HomeJson", homeJson)
                .Set("UpdatedAt", DateTime.UtcNow);
            var result = _playerSaves.UpdateOne(filter, update, new UpdateOptions { IsUpsert = true });
            return result.ModifiedCount > 0 || result.UpsertedId != null;
        }
        catch (Exception ex)
        {
            Logger.WriteError($"PlayerSaveMongoRepository.Upsert failed for PlayerID {playerId}: {ex.Message}");
            return false;
        }
    }

    public bool Ensure(long playerId, string avatarJson, string homeJson)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("PlayerId", playerId);
            var existing = _playerSaves.Find(filter).FirstOrDefault();
            if (existing != null) return true;

            var doc = new BsonDocument
            {
                { "PlayerId", playerId },
                { "AvatarJson", avatarJson },
                { "HomeJson", homeJson },
                { "CreatedAt", DateTime.UtcNow },
                { "UpdatedAt", DateTime.UtcNow }
            };
            _playerSaves.InsertOne(doc);
            return true;
        }
        catch (Exception ex)
        {
            Logger.WriteError($"PlayerSaveMongoRepository.Ensure failed for PlayerID {playerId}: {ex.Message}");
            return false;
        }
    }

    public bool UserExists(long playerId)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("PlayerId", playerId);
            return _playerSaves.Find(filter).FirstOrDefault() != null;
        }
        catch (Exception ex)
        {
            Logger.WriteError($"PlayerSaveMongoRepository.UserExists failed for PlayerID {playerId}: {ex.Message}");
            return false;
        }
    }

    public bool SaveHome(long playerId, string homeJson)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("PlayerId", playerId);
            var update = Builders<BsonDocument>.Update.Set("HomeJson", homeJson);
            var result = _playerSaves.UpdateOne(filter, update);
            return result.ModifiedCount > 0;
        }
        catch (Exception ex)
        {
            Logger.WriteError($"PlayerSaveMongoRepository.SaveHome failed for PlayerID {playerId}: {ex.Message}");
            return false;
        }
    }

    public bool SaveJsonFile(string filePath, string jsonContent)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("PlayerId", long.Parse(filePath.Replace("Saves/pp/", "").Replace(".json", "")));
            var update = Builders<BsonDocument>.Update.Set("AvatarJson", jsonContent);
            var result = _playerSaves.UpdateOne(filter, update, new UpdateOptions { IsUpsert = true });
            return result.ModifiedCount > 0 || result.UpsertedId != null;
        }
        catch (Exception ex)
        {
            Logger.WriteError($"PlayerSaveMongoRepository.SaveJsonFile failed for {filePath}: {ex.Message}");
            return false;
        }
    }
}