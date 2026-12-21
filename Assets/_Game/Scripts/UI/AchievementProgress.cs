using System;
using System.Collections.Generic;
using LoveChronicle.Identity;
using UnityEngine;

namespace LoveChronicle.UI
{
    public sealed class AchievementDefinition
    {
        public string Id { get; }
        public string Text { get; }

        public AchievementDefinition(string id, string text)
        {
            Id = id;
            Text = text;
        }
    }

    public static class AchievementProgress
    {
        public static readonly AchievementDefinition WelcomeDialogue = new AchievementDefinition(
            "welcome_dialogue", "Пройти вступительный диалог со свинкой.");
        public static readonly AchievementDefinition FirstCheckIn = new AchievementDefinition(
            "first_check_in", "Отметить свой 1-ый день.");

        public static IReadOnlyList<AchievementDefinition> All { get; } = Array.AsReadOnly(new[] { WelcomeDialogue, FirstCheckIn });
        private const int Pending = 1;
        private const int Presented = 2;

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents() => Changed = null;

        public static bool IsUnlocked(AchievementDefinition achievement, string profileId = null) =>
            PlayerPrefs.GetInt(Key(achievement, profileId), 0) > 0;

        public static void Unlock(AchievementDefinition achievement, string profileId = null)
        {
            if (IsUnlocked(achievement, profileId)) return;
            PlayerPrefs.SetInt(Key(achievement, profileId), Pending);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static AchievementDefinition NextNotification(string profileId = null)
        {
            foreach (var achievement in All)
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

        private static string Key(AchievementDefinition achievement, string profileId)
        {
            DeviceIdentity.Initialize();
            return "LoveChronicle.Achievement.v1." + (profileId ?? DeviceIdentity.ProfileId) + "." + achievement.Id;
        }
    }
}
