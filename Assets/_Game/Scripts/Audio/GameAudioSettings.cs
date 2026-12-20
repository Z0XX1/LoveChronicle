using System;
using UnityEngine;

namespace LoveChronicle.Audio
{
    public enum AudioChannel
    {
        Music,
        SoundEffects
    }

    public static class GameAudioSettings
    {
        private const string MusicKey = "LoveChronicle.Audio.MusicEnabled.v1";
        private const string SoundEffectsKey = "LoveChronicle.Audio.SoundEffectsEnabled.v1";

        public static event Action<AudioChannel> Changed;

        public static bool IsEnabled(AudioChannel channel)
        {
            return PlayerPrefs.GetInt(GetKey(channel), 1) != 0;
        }

        public static void SetEnabled(AudioChannel channel, bool enabled)
        {
            if (IsEnabled(channel) == enabled)
            {
                return;
            }

            PlayerPrefs.SetInt(GetKey(channel), enabled ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke(channel);
        }

        public static void Apply(AudioSource source, AudioChannel channel)
        {
            if (source != null)
            {
                source.mute = !IsEnabled(channel);
            }
        }

        private static string GetKey(AudioChannel channel)
        {
            return channel switch
            {
                AudioChannel.Music => MusicKey,
                AudioChannel.SoundEffects => SoundEffectsKey,
                _ => throw new ArgumentOutOfRangeException(nameof(channel))
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents()
        {
            Changed = null;
        }
    }
}
