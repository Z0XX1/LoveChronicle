using System;
using LoveChronicle.Weather;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LoveChronicle.Audio
{
    public enum GameSound
    {
        Button,
        DialogueChoice,
        DialogueEnter,
        DialogueExit,
        DiaryDay,
        Achievement,
        Toggle,
        KnockFirst,
        KnockSecond,
        KnockThird,
        NumberOne,
        NumberTwo,
        NumberThree,
        CalendarConfetti
    }

    public sealed class GameAudioController : MonoBehaviour
    {
        private const string LastWinterTrackKey = "LoveChronicle.Audio.LastWinterTrack.v1";
        private static GameAudioController _instance;
        private static float _sceneVolume = 1f;

        [Header("Winter music")]
        [SerializeField] private AudioClip[] winterTracks;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.0875f;
        [SerializeField, Min(0f)] private float musicFadeSeconds = 3f;

        [Header("Dialogue music")]
        [SerializeField] private AudioClip dialogueMusic;
        [SerializeField, Range(0f, 1f)] private float dialogueMusicVolume = 0.0875f;
        [SerializeField, Min(0f)] private float dialogueMusicFadeSeconds = 3f;

        [Header("Night ambience")]
        [SerializeField] private AudioClip crickets;
        [SerializeField, Range(0f, 1f)] private float cricketsVolume = 0.07f;
        [SerializeField] private Vector2 cricketDurationRange = new Vector2(3f, 8f);
        [SerializeField] private Vector2 cricketPauseRange = new Vector2(7f, 16f);

        [Header("Rain ambience")]
        [SerializeField] private AudioClip rain;
        [SerializeField, Range(0f, 1f)] private float rainVolume = 0.06f;
        [SerializeField, Range(0f, 1f)] private float heavyRainVolume = 0.10f;

        [Header("Storm ambience")]
        [SerializeField] private AudioClip[] thunderClips;
        [SerializeField, Range(0f, 1f)] private float thunderVolume = 0.12f;
        [SerializeField] private AudioClip snowstorm;
        [SerializeField, Range(0f, 1f)] private float snowstormVolume = 0.06f;
        [SerializeField, Min(0.1f)] private float snowstormFadeSeconds = 3f;

        [Header("Sound effects")]
        [SerializeField] private AudioClip button;
        [SerializeField] private AudioClip dialogueLetter;
        [SerializeField] private AudioClip dialogueChoice;
        [SerializeField] private AudioClip dialogueEnter;
        [SerializeField] private AudioClip dialogueExit;
        [SerializeField] private AudioClip diaryDay;
        [SerializeField] private AudioClip achievement;
        [SerializeField] private AudioClip toggle;
        [SerializeField] private AudioClip knockFirst;
        [SerializeField] private AudioClip knockSecond;
        [SerializeField] private AudioClip knockThird;
        [SerializeField] private AudioClip numberOne;
        [SerializeField] private AudioClip numberTwo;
        [SerializeField] private AudioClip numberThree;
        [SerializeField] private AudioClip calendarConfetti;
        [SerializeField, Range(0f, 1f)] private float effectsVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] private float calendarEffectsVolume = 0.525f;
        [SerializeField, Range(0f, 1f)] private float diaryDayVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float dialogueLetterVolume = 0.3f;

        private AudioSource _music, _dialogueMusic, _ambience, _rain, _thunder, _snowstorm, _effects, _typing;
        private float _targetRainVolume, _currentRainVolume;
        private bool _thunderstorm, _heavySnow;
        private float _snowstormFade;
        private bool _winter, _night, _mainScene, _musicPaused, _applicationPaused;
        private bool _dialogueMusicRequested, _dialogueMusicPaused;
        private float _musicFade, _dialogueMusicFade;
        private bool _cricketsAllowed, _cricketPlaying;
        private float _cricketTime, _cricketDuration, _cricketEnvelope;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance()
        {
            _instance = null;
            _sceneVolume = 1f;
        }

        private static GameAudioController Instance
        {
            get
            {
                if (_instance == null)
                {
                    var prefab = LoveChronicle.Loading.GameUpdateLoader.LoadAsset<GameObject>("GameAudio");
                    if (prefab != null) Instantiate(prefab).name = prefab.name;
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            _music = CreateSource("Music", 0f);
            _dialogueMusic = CreateSource("Dialogue Music", 0f, loop: true);
            _dialogueMusic.clip = dialogueMusic;
            _ambience = CreateSource("Night Ambience", 0f, loop: true);
            _rain = CreateSource("Rain Ambience", 0f, loop: true);
            _thunder = CreateSource("Distant Thunder", thunderVolume * _sceneVolume);
            var thunderFilter = _thunder.gameObject.AddComponent<AudioLowPassFilter>();
            thunderFilter.cutoffFrequency = 3200f;
            _snowstorm = CreateSource("Snowstorm Ambience", 0f, loop: true);
            _snowstorm.clip = snowstorm;
            _effects = CreateSource("Sound Effects", 1f);
            _typing = CreateSource("Dialogue Typing", dialogueLetterVolume);
            _ambience.clip = crickets;
            _rain.clip = rain;
            _mainScene = SceneManager.GetActiveScene().name == "Main";
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameAudioSettings.Changed += OnSettingsChanged;
            ApplySettings();
        }

        private AudioSource CreateSource(string sourceName, float volume, bool loop = false)
        {
            var child = new GameObject(sourceName);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = loop;
            source.volume = volume;
            return source;
        }

        public static void SetEnvironment(bool winter, bool night, WeatherKind weather)
        {
            var audio = Instance;
            if (audio == null) return;
            audio._winter = winter;
            audio._night = night;
            audio._thunderstorm = weather == WeatherKind.Thunderstorm;
            audio._heavySnow = weather == WeatherKind.HeavySnow;
            audio._targetRainVolume = weather switch
            {
                WeatherKind.Drizzle => audio.rainVolume * 0.5f,
                WeatherKind.Rain => audio.rainVolume,
                WeatherKind.HeavyRain or WeatherKind.Thunderstorm => audio.heavyRainVolume,
                _ => 0f
            };
            audio.RefreshPlayback();
        }

        public static void SetSceneVolume(float volume)
        {
            _sceneVolume = Mathf.Clamp01(volume);
            if (_instance == null) return;

            _instance.UpdateMusicVolume();
            _instance.UpdateDialogueMusicVolume();
            _instance._ambience.volume = _instance.cricketsVolume * _instance._cricketEnvelope * _sceneVolume;
            _instance._rain.volume = _instance._currentRainVolume * _sceneVolume;
            _instance._thunder.volume = _instance.thunderVolume * _sceneVolume;
            _instance.UpdateSnowstormVolume();
            _instance.RefreshPlayback();
        }

        public static void PlayThunder()
        {
            var audio = _instance;
            if (audio == null || !audio._mainScene || !audio._thunderstorm || _sceneVolume <= 0f ||
                audio._applicationPaused || !GameAudioSettings.IsEnabled(AudioChannel.SoundEffects) ||
                audio.thunderClips == null || audio.thunderClips.Length == 0)
            {
                return;
            }

            var clip = audio.thunderClips[UnityEngine.Random.Range(0, audio.thunderClips.Length)];
            if (clip != null)
            {
                audio._thunder.PlayOneShot(clip, UnityEngine.Random.Range(0.8f, 1f));
            }
        }

        public static float CalendarConfettiDurationSeconds =>
            _instance != null && _instance.calendarConfetti != null ? _instance.calendarConfetti.length : 0f;

        public static void StartDialogueMusic()
        {
            var audio = Instance;
            if (audio == null) return;
            audio._dialogueMusicRequested = true;
            audio.RefreshPlayback();
        }

        public static void Play(GameSound sound)
        {
            if (!GameAudioSettings.IsEnabled(AudioChannel.SoundEffects)) return;
            var audio = Instance;
            if (audio == null) return;
            var clip = sound switch
            {
                GameSound.Button => audio.button,
                GameSound.DialogueChoice => audio.dialogueChoice,
                GameSound.DialogueEnter => audio.dialogueEnter,
                GameSound.DialogueExit => audio.dialogueExit,
                GameSound.DiaryDay => audio.diaryDay,
                GameSound.Achievement => audio.achievement,
                GameSound.Toggle => audio.toggle,
                GameSound.KnockFirst => audio.knockFirst,
                GameSound.KnockSecond => audio.knockSecond,
                GameSound.KnockThird => audio.knockThird,
                GameSound.NumberOne => audio.numberOne,
                GameSound.NumberTwo => audio.numberTwo,
                GameSound.NumberThree => audio.numberThree,
                GameSound.CalendarConfetti => audio.calendarConfetti,
                _ => null
            };
            var volume = sound switch
            {
                GameSound.DiaryDay => audio.diaryDayVolume,
                GameSound.NumberOne or GameSound.NumberTwo or GameSound.NumberThree or GameSound.CalendarConfetti => audio.calendarEffectsVolume,
                _ => audio.effectsVolume
            };
            if (clip != null) audio._effects.PlayOneShot(clip, volume);
        }

        public static void PlayDialogueLetter()
        {
            if (!GameAudioSettings.IsEnabled(AudioChannel.SoundEffects)) return;
            var audio = Instance;
            if (audio == null || audio.dialogueLetter == null || audio._typing.isPlaying) return;
            audio._typing.clip = audio.dialogueLetter;
            audio._typing.Play();
        }

        public static void StopDialogueLetters()
        {
            if (_instance != null) _instance._typing.Stop();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                _mainScene = scene.name == "Main";
                _dialogueMusicRequested = false;
                _dialogueMusicPaused = false;
                _dialogueMusicFade = 0f;
                _dialogueMusic.Stop();
                UpdateDialogueMusicVolume();
                StopDialogueLetters();
                RefreshPlayback();
            }
        }

        private void OnSettingsChanged(AudioChannel channel)
        {
            ApplySettings();
            if (!GameAudioSettings.IsEnabled(AudioChannel.SoundEffects))
            {
                _effects.Stop();
                _typing.Stop();
            }
            RefreshPlayback();
        }

        private void ApplySettings()
        {
            GameAudioSettings.Apply(_music, AudioChannel.Music);
            GameAudioSettings.Apply(_dialogueMusic, AudioChannel.Music);
            GameAudioSettings.Apply(_ambience, AudioChannel.SoundEffects);
            GameAudioSettings.Apply(_rain, AudioChannel.SoundEffects);
            GameAudioSettings.Apply(_thunder, AudioChannel.SoundEffects);
            GameAudioSettings.Apply(_snowstorm, AudioChannel.SoundEffects);
            GameAudioSettings.Apply(_effects, AudioChannel.SoundEffects);
            GameAudioSettings.Apply(_typing, AudioChannel.SoundEffects);
        }

        private bool ShouldPlayMusic => _mainScene && _winter && _sceneVolume > 0f && !_applicationPaused &&
                                        GameAudioSettings.IsEnabled(AudioChannel.Music);

        private void RefreshPlayback()
        {
            if (ShouldPlayMusic)
            {
                if (_musicPaused)
                {
                    _music.UnPause();
                    _musicPaused = false;
                }
                if (!_music.isPlaying) PlayNextTrack();
            }
            else if (_music.isPlaying)
            {
                _music.Pause();
                _musicPaused = true;
                _musicFade = 0f;
                UpdateMusicVolume();
            }

            var playDialogueMusic = _dialogueMusicRequested && dialogueMusic != null && _sceneVolume > 0f &&
                                    !_applicationPaused && GameAudioSettings.IsEnabled(AudioChannel.Music);
            if (playDialogueMusic)
            {
                if (_dialogueMusicPaused)
                {
                    _dialogueMusic.UnPause();
                    _dialogueMusicPaused = false;
                }
                else if (!_dialogueMusic.isPlaying) _dialogueMusic.Play();
            }
            else if (_dialogueMusic.isPlaying)
            {
                _dialogueMusic.Pause();
                _dialogueMusicPaused = true;
                _dialogueMusicFade = 0f;
                UpdateDialogueMusicVolume();
            }

            RefreshCricketsPlayback();
            RefreshRainPlayback();
            RefreshSnowstormPlayback();
            if ((!_mainScene || !_thunderstorm || _sceneVolume <= 0f || _applicationPaused ||
                 !GameAudioSettings.IsEnabled(AudioChannel.SoundEffects)) && _thunder.isPlaying)
            {
                _thunder.Stop();
            }
        }

        private void UpdateMusicVolume()
        {
            _music.volume = musicVolume * Mathf.SmoothStep(0f, 1f, _musicFade) * _sceneVolume;
        }

        private void UpdateDialogueMusicVolume()
        {
            _dialogueMusic.volume = dialogueMusicVolume * Mathf.SmoothStep(0f, 1f, _dialogueMusicFade) * _sceneVolume;
        }

        private void RefreshCricketsPlayback()
        {
            var allowed = _mainScene && _night && _sceneVolume > 0f && !_applicationPaused && crickets != null &&
                          GameAudioSettings.IsEnabled(AudioChannel.SoundEffects);
            if (allowed == _cricketsAllowed) return;
            _cricketsAllowed = allowed;
            _cricketPlaying = false;
            _cricketEnvelope = 0f;
            _ambience.volume = 0f;
            _ambience.Stop();
            _cricketTime = allowed ? UnityEngine.Random.Range(1f, 3f) : 0f;
        }

        private void UpdateCrickets(float deltaTime)
        {
            if (!_cricketsAllowed) return;

            _cricketTime -= deltaTime;
            if (_cricketTime <= 0f)
            {
                if (_cricketPlaying)
                {
                    _ambience.Stop();
                    _cricketPlaying = false;
                    _cricketEnvelope = 0f;
                    _cricketTime = UnityEngine.Random.Range(cricketPauseRange.x, cricketPauseRange.y);
                }
                else
                {
                    _cricketDuration = Mathf.Max(0.1f, UnityEngine.Random.Range(cricketDurationRange.x, cricketDurationRange.y));
                    _cricketTime = _cricketDuration;
                    _cricketPlaying = true;
                    _cricketEnvelope = 0f;
                    _ambience.volume = 0f;
                    _ambience.Play();
                }
            }

            if (_cricketPlaying)
            {
                const float fadeSeconds = 0.8f;
                _cricketEnvelope = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(Mathf.Min(_cricketDuration - _cricketTime, _cricketTime) / fadeSeconds));
            }
            _ambience.volume = cricketsVolume * _cricketEnvelope * _sceneVolume;
        }

        private void RefreshRainPlayback()
        {
            var playRain = _mainScene && _sceneVolume > 0f && !_applicationPaused && rain != null &&
                           GameAudioSettings.IsEnabled(AudioChannel.SoundEffects) && (_targetRainVolume > 0f || _currentRainVolume > 0f);
            if (playRain && !_rain.isPlaying) _rain.Play();
            else if (!playRain && _rain.isPlaying) _rain.Stop();
        }

        private void RefreshSnowstormPlayback()
        {
            var allowed = _mainScene && _sceneVolume > 0f && !_applicationPaused && snowstorm != null &&
                          GameAudioSettings.IsEnabled(AudioChannel.SoundEffects);
            if (!allowed)
            {
                if (_snowstorm.isPlaying) _snowstorm.Stop();
                _snowstormFade = 0f;
                UpdateSnowstormVolume();
                return;
            }

            if (_heavySnow && !_snowstorm.isPlaying)
            {
                _snowstormFade = 0f;
                UpdateSnowstormVolume();
                _snowstorm.Play();
            }
        }

        private void UpdateSnowstormVolume()
        {
            var fade = _snowstormFade;
            if (_snowstorm.isPlaying && snowstorm != null)
            {
                // Fade the edges of each loop so a new gust does not start abruptly.
                var sample = _snowstorm.timeSamples;
                var edgeSeconds = Mathf.Min(sample, snowstorm.samples - sample) / (float)snowstorm.frequency;
                var loopFade = Mathf.Clamp01(edgeSeconds / Mathf.Max(0.1f, snowstormFadeSeconds));
                fade = Mathf.Min(fade, loopFade);
            }

            _snowstorm.volume = snowstormVolume * Mathf.SmoothStep(0f, 1f, fade) * _sceneVolume;
        }

        private void UpdateSnowstorm(float deltaTime)
        {
            if (!_snowstorm.isPlaying) return;

            var target = _heavySnow ? 1f : 0f;
            if (_snowstormFade != target)
            {
                _snowstormFade = Mathf.MoveTowards(_snowstormFade, target,
                    deltaTime / Mathf.Max(0.1f, snowstormFadeSeconds));
            }
            UpdateSnowstormVolume();
            if (!_heavySnow && _snowstormFade <= 0f) _snowstorm.Stop();
        }

        private void Update()
        {
            if (ShouldPlayMusic && !_music.isPlaying) RefreshPlayback();
            if (_music.isPlaying && _musicFade < 1f)
            {
                _musicFade = Mathf.MoveTowards(_musicFade, 1f,
                    Time.unscaledDeltaTime / Mathf.Max(0.001f, musicFadeSeconds));
                UpdateMusicVolume();
            }
            if (_dialogueMusic.isPlaying && _dialogueMusicFade < 1f)
            {
                _dialogueMusicFade = Mathf.MoveTowards(_dialogueMusicFade, 1f,
                    Time.unscaledDeltaTime / Mathf.Max(0.001f, dialogueMusicFadeSeconds));
                UpdateDialogueMusicVolume();
            }
            UpdateCrickets(Time.unscaledDeltaTime);
            UpdateSnowstorm(Time.unscaledDeltaTime);
            if (_currentRainVolume != _targetRainVolume)
            {
                _currentRainVolume = Mathf.MoveTowards(_currentRainVolume, _targetRainVolume, 0.15f * Time.unscaledDeltaTime);
                _rain.volume = _currentRainVolume * _sceneVolume;
                RefreshRainPlayback();
            }
        }

        private void PlayNextTrack()
        {
            if (winterTracks == null || winterTracks.Length == 0) return;
            var last = PlayerPrefs.GetString(LastWinterTrackKey, string.Empty);
            var candidates = Array.FindAll(winterTracks, clip => clip != null && clip.name != last);
            if (candidates.Length == 0) candidates = Array.FindAll(winterTracks, clip => clip != null);
            if (candidates.Length == 0) return;

            var next = candidates[UnityEngine.Random.Range(0, candidates.Length)];
            _music.clip = next;
            _musicFade = 0f;
            UpdateMusicVolume();
            _music.Play();
            PlayerPrefs.SetString(LastWinterTrackKey, next.name);
            PlayerPrefs.Save();
        }

        private void OnApplicationPause(bool paused)
        {
            _applicationPaused = paused;
            RefreshPlayback();
        }

        private void OnDestroy()
        {
            if (_instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameAudioSettings.Changed -= OnSettingsChanged;
            _instance = null;
        }
    }
}
