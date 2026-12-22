using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LoveChronicle.Identity;
using UnityEngine;

namespace LoveChronicle.UI
{
    [Serializable]
    public sealed class AchievementDefinition
    {
        public string id;
        public string text;
        public string Id => id;
        public string Text => text?.TrimEnd('.') ?? string.Empty;

        public AchievementDefinition(string id, string text)
        {
            this.id = id;
            this.text = text;
        }
    }

    [Serializable]
    public sealed class AchievementRevocation
    {
        public string id;
        public long generation;
    }

    [Serializable]
    public sealed class AchievementSnapshot
    {
        public long generation;
        public AchievementDefinition[] definitions;
        public string[] unlockedIds;
        public long resetGeneration;
        public AchievementRevocation[] revocations;

        // Older cached snapshots used the profile generation only for full resets.
        public long ResetGeneration => revocations == null ? generation : resetGeneration;
        public long RevocationGeneration(string id) => Array.Find(revocations ?? Array.Empty<AchievementRevocation>(), item => item.id == id)?.generation ?? 0;
    }

    [Serializable]
    public sealed class AchievementSyncResponse
    {
        public bool success;
        public AchievementSnapshot achievements;
    }

    public static class AchievementProgress
    {
        public static readonly AchievementDefinition WelcomeDialogue = new AchievementDefinition(
            "welcome_dialogue", "Пройти вступительный диалог со свинкой");
        public static readonly AchievementDefinition FirstCheckIn = new AchievementDefinition(
            "first_check_in", "Отметить свой 1-ый день");

        private static readonly AchievementDefinition[] BuiltIn = { WelcomeDialogue, FirstCheckIn };
        private static readonly Dictionary<string, AchievementSnapshot> Catalogs = new Dictionary<string, AchievementSnapshot>();
        public static IReadOnlyList<AchievementDefinition> All => Catalog(CurrentProfile).definitions;
        private const int Pending = 1;
        private const int Presented = 2;
        private static bool _syncing;
        private static int _syncGeneration;
        [Serializable] private sealed class SyncPayload
        {
            public string profileId;
            public string deviceId;
            public long generation;
            public string[] unlockedIds;
        }

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents()
        {
            Changed = null;
            Catalogs.Clear();
            _syncing = false;
            _syncGeneration = 0;
        }

        private static string CurrentProfile
        {
            get { DeviceIdentity.Initialize(); return DeviceIdentity.ProfileId; }
        }

        private static string CatalogKey(string profile) => "LoveChronicle.Achievements.Catalog.v1." + profile;

        private static AchievementSnapshot Catalog(string profile)
        {
            if (Catalogs.TryGetValue(profile, out var catalog)) return catalog;
            try { catalog = JsonUtility.FromJson<AchievementSnapshot>(PlayerPrefs.GetString(CatalogKey(profile), "")); }
            catch (ArgumentException) { catalog = null; }
            if (catalog == null || catalog.definitions == null || catalog.definitions.Length == 0)
                catalog = new AchievementSnapshot { definitions = BuiltIn, unlockedIds = Array.Empty<string>() };
            Catalogs[profile] = catalog;
            return catalog;
        }

        public static bool CanReplayWelcome => WasReset(WelcomeDialogue, CurrentProfile) && !IsUnlocked(WelcomeDialogue);

        private static bool WasReset(AchievementDefinition achievement, string profile)
        {
            var catalog = Catalog(profile);
            return catalog.ResetGeneration > 0 || catalog.RevocationGeneration(achievement.Id) > 0;
        }

        public static bool IsUnlocked(AchievementDefinition achievement, string profileId = null) =>
            PlayerPrefs.GetInt(Key(achievement, profileId), 0) > 0;

        public static bool IsPending(AchievementDefinition achievement, string profileId = null) =>
            PlayerPrefs.GetInt(Key(achievement, profileId), 0) == Pending;

        private static string FirstCheckInDeferredKey(string profileId) => Key(FirstCheckIn, profileId) + ".calendarCelebration";

        public static bool IsFirstCheckInDeferred(string profileId) =>
            PlayerPrefs.GetInt(FirstCheckInDeferredKey(profileId), 0) == 1;

        public static void DeferFirstCheckIn(string profileId)
        {
            if (IsUnlocked(FirstCheckIn, profileId) || IsFirstCheckInDeferred(profileId)) return;
            PlayerPrefs.SetInt(FirstCheckInDeferredKey(profileId), 1);
            PlayerPrefs.Save();
        }

        public static void CompleteFirstCheckIn(string profileId)
        {
            if (!IsFirstCheckInDeferred(profileId)) return;
            PlayerPrefs.DeleteKey(FirstCheckInDeferredKey(profileId));
            Unlock(FirstCheckIn, profileId);
            PlayerPrefs.Save();
        }

        public static void Unlock(AchievementDefinition achievement, string profileId = null)
        {
            if (IsUnlocked(achievement, profileId)) return;
#if UNITY_EDITOR
            PlayerPrefs.DeleteKey(Key(achievement, profileId) + ".testReset");
#endif
            PlayerPrefs.SetInt(Key(achievement, profileId), Pending);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void RestoreFromHistory(AchievementDefinition achievement, string profileId)
        {
            if (achievement.Id == FirstCheckIn.Id && IsFirstCheckInDeferred(profileId)) return;
            if (WasReset(achievement, profileId ?? CurrentProfile)) return;
#if UNITY_EDITOR
            if (PlayerPrefs.GetInt(Key(achievement, profileId) + ".testReset", 0) == 1) return;
#endif
            Unlock(achievement, profileId);
        }

#if UNITY_EDITOR
        public static void ResetForTesting()
        {
            foreach (var profile in new[] { "admin", "wife" })
            foreach (var achievement in Catalog(profile).definitions)
            {
                var key = Key(achievement, profile);
                PlayerPrefs.DeleteKey(key);
                if (achievement.Id == FirstCheckIn.Id) PlayerPrefs.DeleteKey(FirstCheckInDeferredKey(profile));
                PlayerPrefs.SetInt(key + ".testReset", 1);
            }
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
#endif

        public static AchievementDefinition NextNotification(string profileId = null)
        {
            foreach (var achievement in Catalog(profileId ?? CurrentProfile).definitions)
            {
                if (PlayerPrefs.GetInt(Key(achievement, profileId), 0) == Pending) return achievement;
            }
            return null;
        }

        public static void MarkPresented(AchievementDefinition achievement, string profileId)
        {
            if (PlayerPrefs.GetInt(Key(achievement, profileId), 0) != Pending) return;
            PlayerPrefs.SetInt(Key(achievement, profileId), Presented);
            PlayerPrefs.Save();
        }

        public static IEnumerator Synchronize()
        {
            if (_syncing) yield break;
            _syncing = true;
            var generation = ++_syncGeneration;
            try
            {
                var profile = CurrentProfile;
                var catalog = Catalog(profile);
                var payload = new SyncPayload { profileId = profile, deviceId = DeviceIdentity.DeviceId, generation = catalog.generation,
                    unlockedIds = BuiltIn.Where(achievement => IsUnlocked(achievement, profile)).Select(achievement => achievement.Id).ToArray() };
                AchievementSyncResponse response = null;
                yield return GameServer.Send<AchievementSyncResponse>("/api/v1/achievements/sync", "POST", payload, false, (result, _) => response = result);
                if (generation == _syncGeneration && response?.success == true && profile == CurrentProfile) ApplySnapshot(response.achievements, profile);
            }
            finally { if (generation == _syncGeneration) _syncing = false; }
        }

        public static void CancelSync()
        {
            _syncGeneration++;
            _syncing = false;
        }

        public static void ApplySnapshot(AchievementSnapshot snapshot, string profileId)
        {
            if (snapshot == null || snapshot.definitions == null || snapshot.unlockedIds == null) return;
            var previous = Catalog(profileId);
            if (snapshot.generation < previous.generation) return;
            var reset = snapshot.ResetGeneration > previous.generation;
            var oldJson = JsonUtility.ToJson(previous);
            var changed = oldJson != JsonUtility.ToJson(snapshot);
            foreach (var achievement in previous.definitions.Concat(snapshot.definitions).GroupBy(item => item.Id).Select(group => group.First()))
            {
                if (!reset && snapshot.RevocationGeneration(achievement.Id) <= previous.generation) continue;
                var key = Key(achievement, profileId);
                PlayerPrefs.DeleteKey(key);
                if (achievement.Id == FirstCheckIn.Id) PlayerPrefs.DeleteKey(FirstCheckInDeferredKey(profileId));
#if UNITY_EDITOR
                PlayerPrefs.DeleteKey(key + ".testReset");
#endif
                changed = true;
            }
            Catalogs[profileId] = snapshot;
            var unlocked = new HashSet<string>(snapshot.unlockedIds, StringComparer.Ordinal);
            foreach (var achievement in snapshot.definitions)
            {
                if (achievement.Id == FirstCheckIn.Id && IsFirstCheckInDeferred(profileId)) continue;
                if (!unlocked.Contains(achievement.Id) || IsUnlocked(achievement, profileId)) continue;
#if UNITY_EDITOR
                if (PlayerPrefs.GetInt(Key(achievement, profileId) + ".testReset", 0) == 1)
                {
                    var newlyGranted = snapshot.generation > previous.generation && !(previous.unlockedIds ?? Array.Empty<string>()).Contains(achievement.Id);
                    if (!newlyGranted) continue;
                    PlayerPrefs.DeleteKey(Key(achievement, profileId) + ".testReset");
                }
#endif
                PlayerPrefs.SetInt(Key(achievement, profileId), Pending);
                changed = true;
            }
            if (changed)
            {
                PlayerPrefs.SetString(CatalogKey(profileId), JsonUtility.ToJson(snapshot));
                PlayerPrefs.Save();
                if (CurrentProfile == profileId) Changed?.Invoke();
            }
        }

        private static string Key(AchievementDefinition achievement, string profileId)
        {
            DeviceIdentity.Initialize();
            return "LoveChronicle.Achievement.v1." + (profileId ?? DeviceIdentity.ProfileId) + "." + achievement.Id;
        }
    }
}
