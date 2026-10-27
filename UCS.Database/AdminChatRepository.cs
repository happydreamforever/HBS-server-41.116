using System;
using System.Collections.Generic;
using MongoDB.Bson;
using MongoDB.Driver;

namespace UCS.Database
{
    internal sealed class AdminChatRepository
    {
        private readonly IMongoCollection<BsonDocument> _messages = Mongo.Database
            .GetCollection<BsonDocument>("AdminChatMessages").WithWriteConcern(WriteConcern.WMajority);

        internal sealed class ChatMessage
        {
            internal string PlayerName;
            internal string Message;
            internal DateTime CreatedAtUtc;
        }

        internal void Initialize()
        {
            _messages.Indexes.CreateOne(new CreateIndexModel<BsonDocument>(
                Builders<BsonDocument>.IndexKeys.Descending("CreatedAtUtc").Descending("_id"),
                new CreateIndexOptions { Name = "idx_admin_chat_recent" }));
        }

        internal void Store(long playerId, string playerName, string message)
        {
            if (playerName == null) throw new ArgumentNullException(nameof(playerName));
            if (message == null) throw new ArgumentNullException(nameof(message));
            _messages.InsertOne(new BsonDocument
            {
                { "_id", ObjectId.GenerateNewId() }, { "PlayerId", playerId },
                { "PlayerName", playerName }, { "Message", message }, { "CreatedAtUtc", DateTime.UtcNow }
            });
            // Majority acknowledgment completes before the notifier broadcasts.
        }

        internal List<ChatMessage> GetRecent()
        {
            var documents = _messages.Find(FilterDefinition<BsonDocument>.Empty)
                .Sort(Builders<BsonDocument>.Sort.Descending("CreatedAtUtc").Descending("_id"))
                .Limit(50).ToList();
            var result = new List<ChatMessage>(documents.Count);
            foreach (var document in documents)
                result.Add(new ChatMessage
                {
                    PlayerName = document["PlayerName"].AsString,
                    Message = document["Message"].AsString,
                    CreatedAtUtc = document["CreatedAtUtc"].ToUniversalTime()
                });
            result.Reverse();
            return result;
        }
    }
}
