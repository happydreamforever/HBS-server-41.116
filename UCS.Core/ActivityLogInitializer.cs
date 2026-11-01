using System;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace UCS.Database
{
    internal static class ActivityLogInitializer
    {
        internal static async Task InitializeAsync()
        {
            // Do not hide unavailable storage behind a successful startup log.
            // Creating indexes also creates an empty activity collection; full
            // collection counts are unnecessary work on every server restart.
            await EnsureIndexesAsync().ConfigureAwait(false);
            Console.WriteLine("ActivityLog MongoDB indexes initialized successfully");
        }

        private static async Task EnsureIndexesAsync()
        {
            var activityLogsCollection = Mongo.ActivityLogs;

            var avatarIdIndex = new CreateIndexModel<BsonDocument>(
                Builders<BsonDocument>.IndexKeys.Ascending("AvatarId").Descending("Timestamp").Descending("_id"),
                new CreateIndexOptions { Name = "idx_avatar_timestamp_id", Background = true }
            );

            var timestampIndex = new CreateIndexModel<BsonDocument>(
                Builders<BsonDocument>.IndexKeys.Descending("Timestamp"),
                new CreateIndexOptions { Name = "idx_timestamp", Background = true }
            );

            var streamTypeIndex = new CreateIndexModel<BsonDocument>(
                Builders<BsonDocument>.IndexKeys.Ascending("StreamType"),
                new CreateIndexOptions { Name = "idx_streamtype", Background = true }
            );

            await activityLogsCollection.Indexes.CreateManyAsync(new[] { avatarIdIndex, timestampIndex, streamTypeIndex });
        }
    }
}
