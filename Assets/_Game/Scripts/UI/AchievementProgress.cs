using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LoveChronicle.Identity;
using UnityEngine;

namespace LoveChronicle.UI
{
    public enum AchievementRarity { Common, Rare, Legendary }

    [Serializable]
    public sealed class AchievementDefinition
    {
        public string id;
        public string text;
        public string title;
        public AchievementRarity rarity;
        public string Id => id;
        public string Text => text ?? string.Empty;
        public string Title => string.IsNullOrEmpty(title) ? Text : title;

        public AchievementDefinition(string id, string title, string text, AchievementRarity rarity)
        {
            this.id = id;
            this.text = text;
            this.title = title;
            this.rarity = rarity;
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
            "welcome_dialogue", "Добро пожаловать!", "Впервые встретиться со свинкой", AchievementRarity.Common);
        public static readonly AchievementDefinition Dialogues5 = new AchievementDefinition(
            "dialogues_5", "Дружеские отношения", "Пройти 5 диалогов со свинкой", AchievementRarity.Common);
        public static readonly AchievementDefinition Dialogues20 = new AchievementDefinition(
            "dialogues_20", "Взаимопонимание", "Пройти 20 диалогов со свинкой", AchievementRarity.Common);
        public static readonly AchievementDefinition FirstCheckIn = new AchievementDefinition(
            "first_check_in", "На старт!", "Отметить свой 1-ый день", AchievementRarity.Common);
        public static readonly AchievementDefinition CheckIns10 = new AchievementDefinition(
            "check_ins_10", "Начало конца", "Отметить свой 10-ый день", AchievementRarity.Common);
        public static readonly AchievementDefinition CheckIns25 = new AchievementDefinition(
            "check_ins_25", "Ещё много...", "Отметить свой 25-ый день", AchievementRarity.Common);
        public static readonly AchievementDefinition FirstDiary = new AchievementDefinition(
            "first_diary", "Летопись", "Впервые написать в дневнике", AchievementRarity.Common);
        public static readonly AchievementDefinition ClearNight = new AchievementDefinition(
            "clear_night", "Красивая луна, правда?", "Впервые увидеть ясную ночь", AchievementRarity.Common);
        public static readonly AchievementDefinition FirstSnow = new AchievementDefinition(
            "first_snow", "Ура! Первый снег!", "Впервые увидеть снег", AchievementRarity.Common);
        public static readonly AchievementDefinition Cipher1 = new AchievementDefinition(
            "cipher_1", "Интересно...", "Разгадать 1 шифр", AchievementRarity.Common);
        public static readonly AchievementDefinition FirstMoney = new AchievementDefinition(
            "first_money", "Наконец-то карманные деньги", "Впервые получить деньги", AchievementRarity.Common);
        public static readonly AchievementDefinition FirstTicket = new AchievementDefinition(
            "first_ticket", "Надеюсь он не стоит 50000...", "Впервые получить билетик", AchievementRarity.Common);
        public static readonly AchievementDefinition CheckIns50 = new AchievementDefinition(
            "check_ins_50", "Уже неплохо!", "Отметить свой 50-ый день", AchievementRarity.Rare);
        public static readonly AchievementDefinition CheckIns100 = new AchievementDefinition(
            "check_ins_100", "Время довольно быстро идёт", "Отметить свой 100-ый день", AchievementRarity.Rare);
        public static readonly AchievementDefinition Dialogues35 = new AchievementDefinition(
            "dialogues_35", "Хороший друг", "Пройти 35 диалогов со свинкой", AchievementRarity.Rare);
        public static readonly AchievementDefinition Dialogues50 = new AchievementDefinition(
            "dialogues_50", "А он ничо такой...", "Пройти 50 диалогов со свинкой", AchievementRarity.Rare);
        public static readonly AchievementDefinition Cipher3 = new AchievementDefinition(
            "cipher_3", "Это так волнительно...", "Разгадать 3 шифра", AchievementRarity.Rare);
        public static readonly AchievementDefinition Swing = new AchievementDefinition(
            "swing", "Смотри не улети!", "Раскачать качельку", AchievementRarity.Rare);
        public static readonly AchievementDefinition FirstGems = new AchievementDefinition(
            "first_gems", "Это что такое?", "Получить первые гемы", AchievementRarity.Rare);
        public static readonly AchievementDefinition ShakeSnow = new AchievementDefinition(
            "shake_snow", "Ты тряси тряси смартфон", "Впервые потрясти телефон и осыпать снег с кнопок", AchievementRarity.Rare);
        public static readonly AchievementDefinition CheckIns180 = new AchievementDefinition(
            "check_ins_180", "Ещё немного...", "Отметить свой 180-ый день", AchievementRarity.Legendary);
        public static readonly AchievementDefinition FinalCheckIn = new AchievementDefinition(
            "final_check_in", "Вместе, навсегда.", "Отметить свой последний день", AchievementRarity.Legendary);
        public static readonly AchievementDefinition Dialogues100 = new AchievementDefinition(
            "dialogues_100", "Лучшие друзья", "Пройти 100 диалогов со свинкой", AchievementRarity.Legendary);
        public static readonly AchievementDefinition Dialogues200 = new AchievementDefinition(
            "dialogues_200", "Я буду скучать...", "Пройти 200 диалогов со свинкой", AchievementRarity.Legendary);
        public static readonly AchievementDefinition Cipher7 = new AchievementDefinition(
            "cipher_7", "Называй меня мастер", "Разгадать 7 шифров", AchievementRarity.Legendary);
        public static readonly AchievementDefinition Minigames = new AchievementDefinition(
            "minigames", "Я ждал этого 4, нет, 5 тысяч лет!", "Открыть доступ к мини-играм", AchievementRarity.Legendary);

        private static readonly AchievementDefinition[] BuiltIn =
        {
            WelcomeDialogue, Dialogues5, Dialogues20, FirstCheckIn,
            CheckIns10, CheckIns25, FirstDiary, ClearNight,
            FirstSnow, Cipher1, FirstMoney, FirstTicket,
            CheckIns50, CheckIns100, Dialogues35, Dialogues50,
            Cipher3, Swing, FirstGems, ShakeSnow,
            CheckIns180, FinalCheckIn, Dialogues100, Dialogues200,
            Cipher7, Minigames
        };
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
            catalog ??= new AchievementSnapshot { unlockedIds = Array.Empty<string>() };
            catalog.definitions = MergeDefinitions(catalog.definitions);
            Catalogs[profile] = catalog;
            return catalog;
        }

        private static AchievementDefinition[] MergeDefinitions(AchievementDefinition[] definitions)
        {
            var remote = definitions ?? Array.Empty<AchievementDefinition>();
            // An older server or cache must not replace the new release catalog with two entries.
            return BuiltIn.Select(local => Array.Find(remote, item => item.Id == local.Id && !string.IsNullOrEmpty(item.title)) ?? local)
                .Concat(remote.Where(item => !BuiltIn.Any(local => local.Id == item.Id))).ToArray();
        }

        public static void RestoreCalendarMilestones(int checkIns, string profileId)
        {
            if (checkIns >= 1) RestoreFromHistory(FirstCheckIn, profileId);
            if (checkIns >= 10) RestoreFromHistory(CheckIns10, profileId);
            if (checkIns >= 25) RestoreFromHistory(CheckIns25, profileId);
            if (checkIns >= 50) RestoreFromHistory(CheckIns50, profileId);
            if (checkIns >= 100) RestoreFromHistory(CheckIns100, profileId);
            if (checkIns >= 180) RestoreFromHistory(CheckIns180, profileId);
            if (checkIns >= 240) RestoreFromHistory(FinalCheckIn, profileId);
        }

        public static void RestoreDialogueMilestones(int completedDialogues)
        {
            var profile = CurrentProfile;
            if (completedDialogues >= 5) RestoreFromHistory(Dialogues5, profile);
            if (completedDialogues >= 20) RestoreFromHistory(Dialogues20, profile);
            if (completedDialogues >= 35) RestoreFromHistory(Dialogues35, profile);
            if (completedDialogues >= 50) RestoreFromHistory(Dialogues50, profile);
            if (completedDialogues >= 100) RestoreFromHistory(Dialogues100, profile);
            if (completedDialogues >= 200) RestoreFromHistory(Dialogues200, profile);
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
            if (IsUnlocked(achievement, profileId)) return;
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
            snapshot.definitions = MergeDefinitions(snapshot.definitions);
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
