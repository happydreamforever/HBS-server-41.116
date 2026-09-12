using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MongoDB.Bson;
using MongoDB.Driver;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database
{
    internal static class ActivityLogInitializer
    {
        internal static async Task InitializeAsync()
        {
            try
            {Console.WriteLine("Checking ActivityLog collections...");

                await EnsureIndexesAsync();
                await EnsureActivityLogCollectionAsync();
                await EnsureActivityStreamCollectionAsync();
                await EnsureActivityMetaCollectionAsync();
                Console.WriteLine("ActivityLog system initialized successfully");
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogInitializer failed during initialization: {ex.Message}");
            }
        }

        private static async Task EnsureIndexesAsync()
        {
            try
            {
                var activityLogsCollection = Mongo.ActivityLogs;

                var avatarIdIndex = new CreateIndexModel<BsonDocument>(
                    Builders<BsonDocument>.IndexKeys.Ascending("AvatarId"),
                    new CreateIndexOptions { Name = "idx_avatar_timestamp", Background = true }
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
                Console.WriteLine("ActivityLog indexes created successfully");
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogInitializer failed to create indexes: {ex.Message}");
            }
        }

        private static async Task EnsureActivityLogCollectionAsync()
        {
            try
            {
                var collection = Mongo.ActivityLogs;
                var count = await collection.CountDocumentsAsync(Builders<BsonDocument>.Filter.Empty);
                Console.WriteLine($"ActivityLogs collection has {count} documents");
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogInitializer failed to access ActivityLogs: {ex.Message}");
            }
        }

        private static async Task EnsureActivityStreamCollectionAsync()
        {
            try
            {
                var collection = Mongo.ActivityStreams;
                var count = await collection.CountDocumentsAsync(Builders<BsonDocument>.Filter.Empty);
                Console.WriteLine($"ActivityStreams collection has {count} documents");
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogInitializer failed to access ActivityStreams: {ex.Message}");
            }
        }

        private static async Task EnsureActivityMetaCollectionAsync()
        {
            try
            {
                var collection = Mongo.ActivityMeta;
                var count = await collection.CountDocumentsAsync(Builders<BsonDocument>.Filter.Empty);
                Console.WriteLine($"ActivityMeta collection has {count} documents");
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogInitializer failed to access ActivityMeta: {ex.Message}");
            }
        }
    }
}