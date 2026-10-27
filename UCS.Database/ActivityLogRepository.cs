using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;
using UCS.Core;

namespace UCS.Database
{
    internal sealed class ActivityLogRepository
    {
        private readonly IMongoCollection<BsonDocument> _activityLogs;

        public ActivityLogRepository()
        {
            _activityLogs = Mongo.ActivityLogs.WithWriteConcern(WriteConcern.WMajority);
        }

        public async Task<long> GetMaximumIdAsync()
        {
            // Uses MongoDB's _id index and returns one projection instead of
            // materializing the full event collection during startup.
            var filter = Builders<BsonDocument>.Filter.Type("_id", BsonType.Int32)
                | Builders<BsonDocument>.Filter.Type("_id", BsonType.Int64);
            var document = await _activityLogs.Find(filter)
                .Sort(Builders<BsonDocument>.Sort.Descending("_id"))
                .Project(Builders<BsonDocument>.Projection.Include("_id"))
                .Limit(1).FirstOrDefaultAsync().ConfigureAwait(false);
            return document == null ? 0 : Math.Max(0, document["_id"].ToInt64());
        }

        private static BsonDocument ToDocument(AuthMongoRepository.ActivityLogEntry entry)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            if (entry.Id <= 0 || entry.AvatarId <= 0)
                throw new ArgumentException("Activity and avatar IDs must be positive.", nameof(entry));
            if (entry.EntryData == null) throw new ArgumentException("Activity data is required.", nameof(entry));
            return new BsonDocument
            {
                { "_id", entry.Id }, { "AvatarId", entry.AvatarId }, { "StreamType", entry.StreamType },
                { "EntryData", entry.EntryData }, { "Timestamp", entry.Timestamp },
                { "SequenceId", entry.SequenceId.HasValue ? (BsonValue)new BsonInt64(entry.SequenceId.Value) : BsonNull.Value },
                { "IsImportant", entry.IsImportant }, { "CreatedAt", DateTime.UtcNow }
            };
        }

        public async Task StoreActivityAsync(AuthMongoRepository.ActivityLogEntry entry)
        {
            // Never upsert: a duplicate ID must fail instead of replacing another
            // avatar's event. The manager allocates IDs from the shared counter.
            await _activityLogs.InsertOneAsync(ToDocument(entry)).ConfigureAwait(false);
        }

        public async Task StoreMultipleAsync(IEnumerable<AuthMongoRepository.ActivityLogEntry> entries)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            var documents = new List<BsonDocument>();
            foreach (var entry in entries) documents.Add(ToDocument(entry));
            if (documents.Count > 0)
                await _activityLogs.InsertManyAsync(documents, new InsertManyOptions { IsOrdered = false })
                    .ConfigureAwait(false);
            // A partial batch failure propagates; no event is replaced and the
            // failed operation is never reported as success.
        }

        private static AuthMongoRepository.ActivityLogEntry FromDocument(BsonDocument document)
        {
            long? sequence = document.TryGetValue("SequenceId", out var value) && !value.IsBsonNull
                ? value.ToInt64() : (long?)null;
            return new AuthMongoRepository.ActivityLogEntry(
                document["_id"].ToInt64(), document["AvatarId"].ToInt64(), document["StreamType"].ToInt64(),
                document["EntryData"].AsString, document["Timestamp"].ToUniversalTime(), sequence,
                document.GetValue("IsImportant", false).AsBoolean);
        }

        public List<AuthMongoRepository.ActivityLogEntry> GetRecentActivity(long avatarId, int count = 50)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            var entries = new List<AuthMongoRepository.ActivityLogEntry>();
            if (count == 0) return entries; // Mongo Limit(0) means unlimited.
            var filter = Builders<BsonDocument>.Filter.Eq("AvatarId", avatarId);
            using (var cursor = _activityLogs.Find(filter)
                .Sort(Builders<BsonDocument>.Sort.Descending("Timestamp").Descending("_id"))
                .Limit(count).ToCursor())
            {
                while (cursor.MoveNext())
                    foreach (var document in cursor.Current) entries.Add(FromDocument(document));
            }
            // A read error propagates; an unavailable database is not an empty log.
            return entries;
        }

        // Explicit administration API only; startup uses GetMaximumIdAsync.
        public List<AuthMongoRepository.ActivityLogEntry> GetAllActivity()
        {
            var entries = new List<AuthMongoRepository.ActivityLogEntry>();
            using (var cursor = _activityLogs.Find(FilterDefinition<BsonDocument>.Empty).ToCursor())
            {
                while (cursor.MoveNext())
                    foreach (var document in cursor.Current) entries.Add(FromDocument(document));
            }
            return entries;
        }

        public async Task ClearOldActivityAsync(int daysToKeep)
        {
            if (daysToKeep < 0) throw new ArgumentOutOfRangeException(nameof(daysToKeep));
            var cutoffDate = DateTime.UtcNow.AddDays(-daysToKeep);
            var result = await _activityLogs.DeleteManyAsync(Builders<BsonDocument>.Filter.Lt("Timestamp", cutoffDate))
                .ConfigureAwait(false);
            Logger.Say($"Cleaned up {result.DeletedCount} old activity logs");
        }
    }
}
