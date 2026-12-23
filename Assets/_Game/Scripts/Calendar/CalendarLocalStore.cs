using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace LoveChronicle.Calendar
{
    public sealed class CalendarLocalStore
    {
        private const int CurrentSchemaVersion = 4;

        private readonly string _profileId;
        private readonly int _initialRemainingDays;
        private readonly string _filePath;
        private readonly string _backupPath;

        public CalendarLocalStore(string profileId, int initialRemainingDays)
            : this(profileId, initialRemainingDays, Application.persistentDataPath)
        {
        }

        internal CalendarLocalStore(string profileId, int initialRemainingDays, string storageDirectory)
        {
            _profileId = string.IsNullOrWhiteSpace(profileId) ? "wife" : profileId.Trim();
            _initialRemainingDays = Math.Max(0, initialRemainingDays);

            var safeProfileName = SanitizeFileName(_profileId);
            _filePath = Path.Combine(storageDirectory, "calendar_state_" + safeProfileName + "_v1.json");
            _backupPath = _filePath + ".bak";
        }

        public string FilePath
        {
            get { return _filePath; }
        }

        public CalendarLocalState LoadOrCreate()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath));

            CalendarLocalState state = TryLoad(_filePath);
            if (state == null)
            {
                state = TryLoad(_backupPath);
            }

            if (state == null)
            {
                state = CreateNewState();
            }

            Normalize(state);
            Save(state);
            return state;
        }

        public void Save(CalendarLocalState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            Normalize(state);
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath));

            var temporaryPath = _filePath + ".tmp";
            var json = JsonUtility.ToJson(state, true);
            File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));

            if (File.Exists(_filePath))
            {
                File.Copy(_filePath, _backupPath, true);
                File.Delete(_filePath);
            }

            File.Move(temporaryPath, _filePath);
        }

        private CalendarLocalState TryLoad(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                var json = File.ReadAllText(path, Encoding.UTF8);
                return JsonUtility.FromJson<CalendarLocalState>(json);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("LoveChronicle could not read the local calendar state from " + path + ": " + exception.Message);
                return null;
            }
        }

        private CalendarLocalState CreateNewState()
        {
            return new CalendarLocalState
            {
                schemaVersion = CurrentSchemaVersion,
                profileId = _profileId,
                deviceId = Guid.NewGuid().ToString("N"),
                remainingDays = _initialRemainingDays,
                serverRevision = 0,
                lastMarkedLocalDate = string.Empty,
                lastSuccessfulSyncUtc = string.Empty,
                pendingCheckIns = new List<PendingCalendarCheckIn>(),
                unlockedSecrets = new List<UnlockedSecret>(),
                pendingSecretUnlocks = new List<PendingSecretUnlock>()
            };
        }

        private void Normalize(CalendarLocalState state)
        {
            var loadedSchemaVersion = state.schemaVersion;
            state.profileId = _profileId;
            state.remainingDays = Math.Max(0, state.remainingDays);
            state.serverRevision = Math.Max(0, state.serverRevision);
            state.deviceId = string.IsNullOrWhiteSpace(state.deviceId)
                ? Guid.NewGuid().ToString("N")
                : state.deviceId;
            state.lastMarkedLocalDate = state.lastMarkedLocalDate ?? string.Empty;
            state.lastSuccessfulSyncUtc = state.lastSuccessfulSyncUtc ?? string.Empty;
            state.pendingCheckIns = state.pendingCheckIns ?? new List<PendingCalendarCheckIn>();
            state.unlockedSecrets = state.unlockedSecrets ?? new List<UnlockedSecret>();
            state.pendingSecretUnlocks = state.pendingSecretUnlocks ?? new List<PendingSecretUnlock>();

            if (loadedSchemaVersion < 3)
            {
                MigratePendingCheckInsToYekaterinburgDay(state);
            }

            // Unsynchronized installations can migrate their old default without losing pending check-ins.
            // Existing server profiles receive the authoritative migrated value on their next sync.
            if (loadedSchemaVersion < 4 && _initialRemainingDays == 240 &&
                state.serverRevision == 0 && string.IsNullOrEmpty(state.lastSuccessfulSyncUtc) &&
                state.remainingDays == 365 - state.pendingCheckIns.Count)
            {
                state.remainingDays = Math.Max(0, 240 - state.pendingCheckIns.Count);
            }

            state.schemaVersion = CurrentSchemaVersion;
        }

        private static void MigratePendingCheckInsToYekaterinburgDay(CalendarLocalState state)
        {
            var latestMigratedDay = string.Empty;
            foreach (var checkIn in state.pendingCheckIns)
            {
                if (checkIn == null ||
                    !DateTimeOffset.TryParse(
                        checkIn.createdAtUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out var createdAtUtc))
                {
                    continue;
                }

                checkIn.localDate = GameDayClock.GetDayId(createdAtUtc);
                if (string.CompareOrdinal(checkIn.localDate, latestMigratedDay) > 0)
                {
                    latestMigratedDay = checkIn.localDate;
                }
            }

            if (!string.IsNullOrWhiteSpace(latestMigratedDay))
            {
                state.lastMarkedLocalDate = latestMigratedDay;
            }
        }

        private static string SanitizeFileName(string value)
        {
            var invalidCharacters = Path.GetInvalidFileNameChars();
            var builder = new StringBuilder(value.Length);

            foreach (var character in value)
            {
                builder.Append(Array.IndexOf(invalidCharacters, character) >= 0 ? '_' : character);
            }

            return builder.ToString();
        }
    }
}
