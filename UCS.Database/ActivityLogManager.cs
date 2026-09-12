using System;
using System.Threading.Tasks;
using UCS.Core;
using UCS.Helpers;

namespace UCS.Database
{
    internal static class ActivityLogManager
    {
        private static ActivityLogRepository _repository;
        private static bool _initialized = false;

        internal static async Task InitializeAsync()
        {
            try
            {
                _repository = new ActivityLogRepository();
                _repository.GetAllActivity();
                _initialized = true;
                Logger.Say("ActivityLogManager initialized successfully");
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogManager failed to initialize: {ex.Message}");
            }
        }

        internal static bool IsInitialized => _initialized;

        internal static async Task StoreActivityAsync(long avatarId, long streamType, string entryData, long? sequenceId = null, bool isImportant = false)
        {
            if (!_initialized || _repository == null) return;

            try
            {
                long id = sequenceId ?? DateTime.UtcNow.Ticks;
                var entry = new AuthMongoRepository.ActivityLogEntry(id, avatarId, streamType, entryData, DateTime.UtcNow, sequenceId, isImportant);
                await _repository.StoreActivityAsync(entry);
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogManager.StoreActivity failed for AvatarID {avatarId}: {ex.Message}");
            }
        }

        internal static void StoreActivityForActivityLog(long avatarId, long streamType, string entryData, long? sequenceId = null, bool isImportant = false)
        {
            if (!_initialized || _repository == null) return;

            try
            {
                long id = sequenceId ?? DateTime.UtcNow.Ticks;
                var entry = new AuthMongoRepository.ActivityLogEntry(id, avatarId, streamType, entryData, DateTime.UtcNow, sequenceId, isImportant);
                var task = _repository.StoreActivityAsync(entry);
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogManager.StoreActivityForActivityLog failed for AvatarID {avatarId}: {ex.Message}");
            }
        }

        internal static async Task CleanOldActivityAsync(int daysToKeep)
        {
            if (!_initialized || _repository == null) return;

            try
            {
                await _repository.ClearOldActivityAsync(daysToKeep);
            }
            catch (Exception ex)
            {
                Logger.WriteError($"ActivityLogManager.ClearOldActivity failed: {ex.Message}");
            }
        }

        internal static System.Collections.Generic.List<AuthMongoRepository.ActivityLogEntry> GetRecentActivity(long avatarId, int count = 50)
        {
            return _repository?.GetRecentActivity(avatarId, count) ?? new System.Collections.Generic.List<AuthMongoRepository.ActivityLogEntry>();
        }

        internal static System.Collections.Generic.List<AuthMongoRepository.ActivityLogEntry> GetAllActivity()
        {
            return _repository?.GetAllActivity() ?? new System.Collections.Generic.List<AuthMongoRepository.ActivityLogEntry>();
        }
    }
}