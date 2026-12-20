using UnityEngine;

namespace LoveChronicle.UI
{
    public static class GameInterfaceSettings
    {
        private const string RotationHintKey = "LoveChronicle.Interface.RotationHintEnabled.v1";

        public static bool RotationHintEnabled
        {
            get => PlayerPrefs.GetInt(RotationHintKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(RotationHintKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }
}
