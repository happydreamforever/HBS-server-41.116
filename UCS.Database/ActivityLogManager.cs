using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UCS.Core;

namespace UCS.Database
{
    internal static class ActivityLogManager
    {
        private static ActivityLogRepository _repository;
        private static bool _initialized;

        internal static async Task InitializeAsync()
        {
            if (_initialized) return;
            try
            {
                var repository = new ActivityLogRepository();
                long maximumId = await repository.GetMaximumIdAsync().ConfigureAwait(false);
                GameStateStore.ReserveId("activity", maximumId);
                _repository = repository;
                _initialized = true;
                Logger.Say("ActivityLogManager initialized successfully");
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogManager failed to initialize: {ex.Message}");
                throw;
            }
        }

        internal static bool IsInitialized => _initialized;

        private static ActivityLogRepository Repository => _initialized && _repository != null
            ? _repository : throw new InvalidOperationException("ActivityLogManager has not been initialized.");

        internal static async Task StoreActivityAsync(long avatarId, long streamType, string entryData, long? sequenceId = null, bool isImportant = false)
        {
            try
            {
                var repository = Repository;
                // SequenceId and embedded BattleReport.ReplayId remain the caller's
                // metadata; only the storage/stream entry ID uses the global counter.
                long id = GameStateStore.NextId("activity");
                var entry = new AuthMongoRepository.ActivityLogEntry(id, avatarId, streamType,
                    entryData, DateTime.UtcNow, sequenceId, isImportant);
                await repository.StoreActivityAsync(entry).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogManager.StoreActivity failed for AvatarID {avatarId}: {ex.Message}");
                throw;
            }
        }

        internal static void StoreActivityForActivityLog(long avatarId, long streamType, string entryData, long? sequenceId = null, bool isImportant = false)
        {
            // Legacy battle handlers are synchronous: finish the acknowledged
            // write here so an unavailable database cannot silently lose a report.
            StoreActivityAsync(avatarId, streamType, entryData, sequenceId, isImportant)
                .GetAwaiter().GetResult();
        }

        internal static Task CleanOldActivityAsync(int daysToKeep) => Repository.ClearOldActivityAsync(daysToKeep);

        internal static List<AuthMongoRepository.ActivityLogEntry> GetRecentActivity(long avatarId, int count = 50)
            => Repository.GetRecentActivity(avatarId, count);

        internal static List<AuthMongoRepository.ActivityLogEntry> GetAllActivity()
            => Repository.GetAllActivity();
    }
}
