using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;
using UCS.Core;
using UCS.Helpers;
using UCS.Database;

namespace UCS.Database
{
    internal sealed class ActivityLogRepository
    {
        private readonly IMongoCollection<BsonDocument> _activityLogs;

        public ActivityLogRepository()
        {
            _activityLogs = Mongo.ActivityLogs;
        }

        public async Task StoreActivityAsync(AuthMongoRepository.ActivityLogEntry entry)
        {
            try
            {
                var document = new BsonDocument
                {
                    { "_id", entry.Id },
                    { "AvatarId", entry.AvatarId },
                    { "StreamType", entry.StreamType },
                    { "EntryData", entry.EntryData },
                    { "Timestamp", entry.Timestamp },
                    { "SequenceId", entry.SequenceId ?? 0 },
                    { "IsImportant", entry.IsImportant },
                    { "CreatedAt", DateTime.UtcNow }
                };

                await _activityLogs.ReplaceOneAsync(
                    Builders<BsonDocument>.Filter.Eq("_id", entry.Id),
                    document,
                    new ReplaceOptions { IsUpsert = true }
                );

                await Task.Run(() => Logger.Say($"Activity log stored for AvatarID {entry.AvatarId}, Type {entry.StreamType}"));
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogRepository.StoreActivity failed for AvatarID {entry.AvatarId}: {ex.Message}");
            }
        }

        public async Task StoreMultipleAsync(IEnumerable<AuthMongoRepository.ActivityLogEntry> entries)
        {
            try
            {
                var documents = new List<BsonDocument>();
                foreach (var entry in entries)
                {
                    var document = new BsonDocument
                    {
                        { "_id", entry.Id },
                        { "AvatarId", entry.AvatarId },
                        { "StreamType", entry.StreamType },
                        { "EntryData", entry.EntryData },
                        { "Timestamp", entry.Timestamp },
                        { "SequenceId", entry.SequenceId ?? 0 },
                        { "IsImportant", entry.IsImportant },
                        { "CreatedAt", DateTime.UtcNow }
                    };
                    documents.Add(document);
                }

                if (documents.Count > 0)
                {
                    await _activityLogs.InsertManyAsync(documents, new InsertManyOptions { IsOrdered = false });
                    await Task.Run(() => Logger.Say($"Batch stored {documents.Count} activity logs"));
                }
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogRepository.StoreMultiple failed: {ex.Message}");
            }
        }

        public List<AuthMongoRepository.ActivityLogEntry> GetRecentActivity(long avatarId, int count = 50)
        {
            try
            {
                var filter = Builders<BsonDocument>.Filter.Eq("AvatarId", avatarId);
                var sort = Builders<BsonDocument>.Sort.Descending("Timestamp");
                var limit = Builders<BsonDocument>.Filter.Lt("_id", long.MaxValue) as FilterDefinition<BsonDocument>;

                var cursor = _activityLogs.Find(filter)
                    .Sort(sort)
                    .Limit(count)
                    .ToCursor();

                var entries = new List<AuthMongoRepository.ActivityLogEntry>();
                while (cursor.MoveNext())
                {
                    var batch = cursor.Current;
                    foreach (var doc in batch)
                    {
                        var entry = new AuthMongoRepository.ActivityLogEntry(
                            doc["_id"].AsInt64,
                            doc["AvatarId"].AsInt64,
                            doc["StreamType"].AsInt64,
                            doc["EntryData"].AsString,
                            doc["Timestamp"].ToUniversalTime(),
                            doc.Contains("SequenceId") ? doc["SequenceId"].AsInt64 : (long?)null,
                            doc["IsImportant"].AsBoolean
                        );
                        entries.Add(entry);
                    }
                }

                return entries;
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogRepository.GetRecentActivity failed for AvatarID {avatarId}: {ex.Message}");
                return new List<AuthMongoRepository.ActivityLogEntry>();
            }
        }

        public List<AuthMongoRepository.ActivityLogEntry> GetAllActivity()
        {
            try
            {
                var cursor = _activityLogs.Find(_ => true).ToCursor();
                var entries = new List<AuthMongoRepository.ActivityLogEntry>();

                while (cursor.MoveNext())
                {
                    var batch = cursor.Current;
                    foreach (var doc in batch)
                    {
                        var entry = new AuthMongoRepository.ActivityLogEntry(
                            doc["_id"].AsInt64,
                            doc["AvatarId"].AsInt64,
                            doc["StreamType"].AsInt64,
                            doc["EntryData"].AsString,
                            doc["Timestamp"].ToUniversalTime(),
                            doc.Contains("SequenceId") ? doc["SequenceId"].AsInt64 : (long?)null,
                            doc["IsImportant"].AsBoolean
                        );
                        entries.Add(entry);
                    }
                }

                return entries;
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogRepository.GetAllActivity failed: {ex.Message}");
                return new List<AuthMongoRepository.ActivityLogEntry>();
            }
        }

        public async Task ClearOldActivityAsync(int daysToKeep)
        {
            try
            {
                var cutoffDate = DateTime.UtcNow.AddDays(-daysToKeep);
                var filter = Builders<BsonDocument>.Filter.Lt("Timestamp", cutoffDate);

                var result = await _activityLogs.DeleteManyAsync(filter);
                await Task.Run(() => Logger.Say($"Cleaned up {result.DeletedCount} old activity logs"));
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogRepository.ClearOldActivity failed: {ex.Message}");
            }
        }
    }
}