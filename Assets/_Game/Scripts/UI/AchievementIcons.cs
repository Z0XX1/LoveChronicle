using System;
using UnityEngine;

namespace LoveChronicle.UI
{
    [CreateAssetMenu(menuName = "LoveChronicle/Achievement Icons")]
    public sealed class AchievementIcons : ScriptableObject
    {
        [Serializable]
        private sealed class Entry
        {
            public string id;
            public Sprite icon;
        }

        [SerializeField] private Sprite lockedIcon;
        [SerializeField] private Entry[] icons;

        public static AchievementIcons Load() => LoveChronicle.Loading.GameUpdateLoader.LoadAsset<AchievementIcons>("AchievementIcons");

        public Sprite GetIcon(AchievementDefinition achievement, bool unlocked)
        {
            if (!unlocked) return lockedIcon;
            if (icons == null || achievement == null) return null;
            foreach (var entry in icons)
                if (entry != null && entry.id == achievement.Id) return entry.icon;
            return null;
        }
    }
}
