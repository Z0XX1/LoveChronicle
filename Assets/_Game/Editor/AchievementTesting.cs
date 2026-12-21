using System.IO;
using LoveChronicle.UI;
using UnityEditor;
using UnityEngine;

namespace LoveChronicle.Editor
{
    [InitializeOnLoad]
    internal static class AchievementTesting
    {
        static AchievementTesting() => EditorApplication.delayCall += ProcessResetRequest;

        [MenuItem("Tools/LoveChronicle/Сбросить достижения")]
        private static void ResetAchievements()
        {
            DialogueProgress.ResetWelcomeForTesting();
            AchievementProgress.ResetForTesting();
            Debug.Log("LoveChronicle: достижения сброшены. Их можно получить повторно.");
        }

        private static void ProcessResetRequest()
        {
            var path = Path.Combine(Application.dataPath, "..", "Library", "LoveChronicle.ResetAchievements.request");
            if (!File.Exists(path)) return;
            ResetAchievements();
            File.Delete(path);
        }
    }
}
