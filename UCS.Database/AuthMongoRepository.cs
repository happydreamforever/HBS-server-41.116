using System;
using MongoDB.Bson;
using MongoDB.Driver;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database;

internal sealed class AuthMongoRepository
{
    private readonly IMongoCollection<BsonDocument> _users;

    public AuthMongoRepository(string databaseName)
    {
        var connectionString = Utils.ParseConfigString("MongoConnectionString", "mongodb://localhost:27017");
        var client = new MongoClient(connectionString);
        var database = client.GetDatabase(databaseName ?? "ubsdb");
        _users = database.GetCollection<BsonDocument>("Users");
    }

    public sealed class User
    {
        public User(long id, string username, string passToken)
        {
            Id = id;
            Username = username;
            PassToken = passToken;
        }

        public long Id { get; }

        public string Username { get; }

        public string PassToken { get; }
    }

    public sealed class ActivityLogEntry
    {
        public ActivityLogEntry(
            long id,
            long avatarId,
            long streamType,
            string entryData,
            DateTime? timestamp = null,
            long? sequenceId = null,
            bool isImportant = false)
        {
            Id = id;
            AvatarId = avatarId;
            StreamType = streamType;
            EntryData = entryData;
            Timestamp = timestamp ?? DateTime.UtcNow;
            SequenceId = sequenceId;
            IsImportant = isImportant;
        }

        public long Id { get; }
        public long AvatarId { get; }
        public long StreamType { get; }
        public string EntryData { get; }
        public DateTime Timestamp { get; }
        public long? SequenceId { get; }
        public bool IsImportant { get; }
    }

    public enum RegisterResult { Ok, UsernameTaken, Failure }

    public RegisterResult Register(string username, string password, out User? user)
    {
        user = null;
        string hash = PasswordHasher.Hash(password);
        string token = PasswordHasher.GenerateToken();

        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("Username", username);
            var existing = _users.Find(filter).FirstOrDefault();
            if (existing != null)
            {
                return RegisterResult.UsernameTaken;
            }

            var doc = new BsonDocument
            {
                { "Username", username },
                { "PasswordHash", hash },
                { "PassToken", token },
                { "CreatedAt", DateTime.UtcNow }
            };
            _users.InsertOne(doc);
            user = new User(doc["_id"].AsInt64, username, token);
            return RegisterResult.Ok;
        }
        catch (Exception ex)
        {
            Logger.WriteError("AuthMongoRepository.Register failed: " + ex.Message);
            return RegisterResult.Failure;
        }
    }

    public User? Login(string username, string password)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("Username", username);
            var doc = _users.Find(filter).FirstOrDefault();
            if (doc == null) return null;

            string hash = doc["PasswordHash"].AsString;
            string token = doc["PassToken"].AsString;
            long id = doc["_id"].AsInt64;

            if (!PasswordHasher.Verify(password, hash)) return null;

            var update = Builders<BsonDocument>.Update.Set("LastLoginAt", DateTime.UtcNow);
            _users.UpdateOne(filter, update);

            return new User(id, username, token);
        }
        catch (Exception ex)
        {
            Logger.WriteError("AuthMongoRepository.Login failed: " + ex.Message);
            return null;
        }
    }

    public bool VerifyToken(long playerId, string passToken)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("_id", playerId) & Builders<BsonDocument>.Filter.Eq("PassToken", passToken);
            return _users.Find(filter).FirstOrDefault() != null;
        }
        catch (Exception ex)
        {
            Logger.WriteError("AuthMongoRepository.VerifyToken failed: " + ex.Message);
            return false;
        }
    }

    public DateTime? GetLastLoginById(long playerId)
    {
        try
        {
            var filter = Builders<BsonDocument>.Filter.Eq("_id", playerId);
            var doc = _users.Find(filter).FirstOrDefault();
            if (doc == null) return null;
            var lastLogin = doc["LastLoginAt"];
            return lastLogin == BsonNull.Value ? (DateTime?)null : lastLogin.ToUniversalTime();
        }
        catch (Exception ex)
        {
            Logger.WriteError("AuthMongoRepository.GetLastLoginById failed: " + ex.Message);
            return null;
        }
    }
}