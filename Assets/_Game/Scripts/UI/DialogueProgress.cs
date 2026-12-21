using System;
using System.Globalization;
using LoveChronicle.Identity;
using UnityEngine;

namespace LoveChronicle.UI
{
    [Serializable]
    public sealed class WelcomeDialogueProgress
    {
        public const string Welcomed = "welcomed";
        public const string Offended = "offended";

        public string outcome;
        public string completedAtUtc;

        public bool TryGetCompletionTime(out DateTimeOffset completedAt)
        {
            return DateTimeOffset.TryParse(completedAtUtc, CultureInfo.InvariantCulture,
                       DateTimeStyles.RoundtripKind, out completedAt) &&
                   (outcome == Welcomed || outcome == Offended);
        }

        public bool IsCoolingDown => TryGetCompletionTime(out var completedAt) &&
                                     DateTimeOffset.UtcNow < completedAt.AddMinutes(5);
    }

    public static class DialogueProgress
    {
        private const string KeyPrefix = "LoveChronicle.Dialogue.Welcome.v1.";
        private static WelcomeDialogueProgress _previewProgress;

        public static bool ReplayWelcomeInEditor
        {
            get
            {
#if UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPreviewProgress()
        {
            _previewProgress = null;
        }

#if UNITY_EDITOR
        public static void ResetWelcomeForTesting() => ResetPreviewProgress();
#endif

        public static WelcomeDialogueProgress Load(string profileId = null)
        {
            if (ReplayWelcomeInEditor)
            {
                return _previewProgress;
            }

            var json = PlayerPrefs.GetString(Key(profileId), string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            try
            {
                var progress = JsonUtility.FromJson<WelcomeDialogueProgress>(json);
                return progress != null && progress.TryGetCompletionTime(out _) ? progress : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public static void Complete(string outcome)
        {
            if (Load() != null)
            {
                AchievementProgress.Unlock(AchievementProgress.WelcomeDialogue);
                return;
            }

            var progress = new WelcomeDialogueProgress
            {
                outcome = outcome,
                completedAtUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)
            };

            if (ReplayWelcomeInEditor)
            {
                _previewProgress = progress;
                AchievementProgress.Unlock(AchievementProgress.WelcomeDialogue);
                return;
            }

            ApplyServerProgress(progress);
            AchievementProgress.Unlock(AchievementProgress.WelcomeDialogue);
        }

        public static void ApplyServerProgress(WelcomeDialogueProgress progress, string profileId = null)
        {
            if (progress == null || !progress.TryGetCompletionTime(out var completedAt))
            {
                return;
            }

            if (ReplayWelcomeInEditor) return;

            var local = Load(profileId);
            if (local != null && local.TryGetCompletionTime(out var localCompletedAt) &&
                (localCompletedAt < completedAt || localCompletedAt == completedAt &&
                    string.CompareOrdinal(local.outcome, progress.outcome) <= 0))
            {
                AchievementProgress.RestoreFromHistory(AchievementProgress.WelcomeDialogue, profileId);
                return;
            }
            var key = Key(profileId);
            var json = JsonUtility.ToJson(progress);
            if (PlayerPrefs.GetString(key, string.Empty) != json)
            {
                PlayerPrefs.SetString(key, json);
                PlayerPrefs.Save();
            }
            AchievementProgress.RestoreFromHistory(AchievementProgress.WelcomeDialogue, profileId);
        }

        private static string Key(string profileId)
        {
            DeviceIdentity.Initialize();
            return KeyPrefix + (profileId ?? DeviceIdentity.ProfileId);
        }
    }
}
