using UnityEngine;

namespace LoveChronicle.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class GameAudioSource : MonoBehaviour
    {
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioChannel channel = AudioChannel.SoundEffects;

        private void Awake()
        {
            if (source == null)
            {
                source = GetComponent<AudioSource>();
            }

            GameAudioSettings.Apply(source, channel);
        }

        private void OnEnable()
        {
            GameAudioSettings.Changed += OnSettingsChanged;
            GameAudioSettings.Apply(source, channel);
        }

        private void OnDisable()
        {
            GameAudioSettings.Changed -= OnSettingsChanged;
        }

        private void OnSettingsChanged(AudioChannel changedChannel)
        {
            if (changedChannel == channel)
            {
                GameAudioSettings.Apply(source, channel);
            }
        }
    }
}
