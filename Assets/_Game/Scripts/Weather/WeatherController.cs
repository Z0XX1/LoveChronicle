using System;
using System.Collections;
using TMPro;
using LoveChronicle.Calendar;
using LoveChronicle.Audio;
using LoveChronicle.UI;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Serialization;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace LoveChronicle.Weather
{
    [DisallowMultipleComponent]
    public sealed class WeatherController : MonoBehaviour
    {
        private const string ApiUrl = "https://api.open-meteo.com/v1/forecast?latitude=55.1611&longitude=61.4288" +
                                      "&current=weather_code,is_day,cloud_cover,wind_speed_10m,wind_direction_10m,temperature_2m" +
                                      "&timezone=Asia%2FYekaterinburg&forecast_days=1";
        private const string CacheKey = "LoveChronicle.Weather.Chelyabinsk.v1";
        private const string WeatherModeKey = "LoveChronicle.Environment.Weather.v1";
        private const string TimeOfDayModeKey = "LoveChronicle.Environment.TimeOfDay.v1";
        private const string SeasonModeKey = "LoveChronicle.Environment.Season.v1";
        private const string SnowPhysicsKey = "LoveChronicle.Environment.SnowPhysicsEnabled.v1";

        [Header("Weather")]
        [SerializeField] private RawImage weatherOverlay;
        [SerializeField] private Image skyBackground;
        [SerializeField] private Sprite sunSprite;
        [SerializeField] private Sprite moonSprite;
        [SerializeField] private Shader foregroundShader;
        [SerializeField] private Shader weatherDisplayShader;
        [SerializeField] private LeftPageSlider pageSlider;
        [SerializeField, FormerlySerializedAs("moonPosition")] private Vector2 celestialPosition = new Vector2(0.89f, 0.925f);
        [SerializeField, Min(16f)] private float sunSize = 110f;
        [SerializeField, Min(16f)] private float moonSize = 126f;
        [SerializeField, Min(60f)] private float refreshIntervalSeconds = 900f;
        [SerializeField, Min(15f)] private float retryIntervalSeconds = 60f;
        [SerializeField, Min(1)] private int requestTimeoutSeconds = 12;
        [SerializeField, Min(0f)] private float transitionSeconds = 1.2f;
        [SerializeField, Min(64f)] private float pixelGridWidth = 180f;
        [SerializeField, Range(0.8f, 3f)] private float snowShakeThreshold = 1.35f;
        [SerializeField, Range(0.15f, 0.8f)] private float snowShakeWindow = 0.45f;

        [Header("Seasonal backgrounds")]
        [SerializeField, Min(0f)] private float backgroundFadeSeconds = 1.5f;
        [SerializeField] private LogoSwordAnimator seasonalLogo;
        [SerializeField] private WeatherSeasonMode seasonMode = WeatherSeasonMode.Automatic;
        [SerializeField, Range(1, 12)] private int summerStartMonth = 3;
        [SerializeField, Range(1, 31)] private int summerStartDay = 1;
        [SerializeField, Range(1, 12)] private int winterStartMonth = 12;
        [SerializeField, Range(1, 31)] private int winterStartDay = 1;
        [SerializeField] private SeasonalBackgrounds winterBackgrounds = new SeasonalBackgrounds();
        [SerializeField] private SeasonalBackgrounds summerBackgrounds = new SeasonalBackgrounds();
        [SerializeField] private WeatherBackgroundVariant[] backgroundVariants = Array.Empty<WeatherBackgroundVariant>();

        [Header("Debug")]
        [SerializeField] private bool showDebugMenu = false;
        [SerializeField] private RectTransform debugParent;

        private static readonly int ConditionsId = Shader.PropertyToID("_Conditions");
        private static readonly int LightingId = Shader.PropertyToID("_Lighting");
        private static readonly int GridId = Shader.PropertyToID("_PixelGrid");
        private static readonly int TimeId = Shader.PropertyToID("_WeatherTime");
        private static readonly int CelestialId = Shader.PropertyToID("_Celestial");
        private static readonly int CelestialSizeId = Shader.PropertyToID("_CelestialSize");
        private static readonly int SkyTextureId = Shader.PropertyToID("_SkyTexture");
        private static readonly int SkyUvRectId = Shader.PropertyToID("_SkyUvRect");
        private static readonly int SkyUvTransformId = Shader.PropertyToID("_SkyUvTransform");
        private static readonly int HasSkySourceId = Shader.PropertyToID("_HasSkySource");
        private static readonly int SecondarySkyTextureId = Shader.PropertyToID("_SecondarySkyTexture");
        private static readonly int SecondarySkyUvRectId = Shader.PropertyToID("_SecondarySkyUvRect");
        private static readonly int SecondarySkyUvTransformId = Shader.PropertyToID("_SecondarySkyUvTransform");
        private static readonly int HasSecondarySkySourceId = Shader.PropertyToID("_HasSecondarySkySource");

        private static WeatherKind? _manualWeather;
        private static WeatherTimeOfDay _timeOfDayMode;
        private static WeatherSeasonMode? _seasonOverride;
        private static bool _preferencesLoaded;
        private static long _lastAttemptUtc;
        private static bool _lastRequestFailed;

        private Material _material;
        private Material _foregroundMaterial;
        private WeatherRenderLayer _weatherRenderLayer;
        private WeatherRenderLayer _foregroundRenderLayer;
        private RawImage _foreground;
        private Image _sun;
        private Image _moon;
        private WeatherSnowGraphic _snow;
        private readonly SnowShakeDetector _snowShake = new SnowShakeDetector();
        private WeatherObservation _observation;
        private long _fetchedAtUtc;
        private long _nextRequestUtc;
        private bool _requesting;
        private UnityWebRequest _activeRequest;
        private WeatherLook _currentLook;
        private WeatherLook _startLook;
        private WeatherLook _targetLook;
        private float _transitionElapsed;
        private Vector2 _lastOverlaySize;
        private Sprite _skySprite;
        private Sprite _secondarySkySprite;
        private WeatherDebugMenu _debugMenu;
        private SeasonalBackgroundFader _backgroundFader;
        private WeatherSeason _season;
        private WeatherSeason _appliedSeason;
        private WeatherKind _backgroundWeather;
        private bool _backgroundNight;
        private bool _backgroundsInitialized;
        private float _nextSeasonCheck;
        private float _nextRemoteSyncAt;
        private int _lastThunderEvent = -1;
        private bool _sawClearNight, _sawSnow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _manualWeather = null;
            _timeOfDayMode = WeatherTimeOfDay.Any;
            _seasonOverride = null;
            _preferencesLoaded = false;
            _lastAttemptUtc = 0;
            _lastRequestFailed = false;
        }

        public WeatherKind CurrentKind
        {
            get
            {
                var kind = EffectiveManualWeather ?? (_observation != null
                    ? WeatherConditions.GetKind(_observation) : WeatherKind.Sunny);
                return kind == WeatherKind.Sunny || kind == WeatherKind.ClearNight
                    ? IsNight ? WeatherKind.ClearNight : WeatherKind.Sunny
                    : kind;
            }
        }

        private RemoteEnvironment Remote => RemoteGameProgress.Environment;
        private WeatherKind? EffectiveManualWeather => Remote.weather == 10 ? null : Remote.weather >= 0 ? (WeatherKind?)Remote.weather : _manualWeather;
        public bool IsManual => EffectiveManualWeather.HasValue;
        public WeatherKind? ManualWeather => _manualWeather;
        public WeatherTimeOfDay TimeOfDayMode => _timeOfDayMode;
        public WeatherSeasonMode SeasonMode => _seasonOverride ?? seasonMode;
        public WeatherSeason CurrentSeason => _season;
        public WeatherLook CurrentLook => _currentLook;
        public bool IsWeatherForced => Remote.weather >= 0;
        public bool IsTimeForced => Remote.timeOfDay >= 0;
        public bool IsSeasonForced => Remote.season >= 0;
        public EnvironmentReport CurrentEnvironment => new EnvironmentReport
        {
            weather = (int)CurrentKind,
            timeOfDay = IsNight ? (int)WeatherTimeOfDay.Night : (int)WeatherTimeOfDay.Day,
            season = _season == WeatherSeason.Winter ? (int)WeatherSeasonMode.Winter : (int)WeatherSeasonMode.Summer
        };
        public bool SnowPhysicsEnabled { get; private set; } = true;
        public RectTransform SnowLayer => _snow != null ? _snow.rectTransform : null;

        public string StatusText
        {
            get
            {
                var mode = IsManual ? "ВРУЧНУЮ" : "АВТО";
                var season = _season == WeatherSeason.Winter ? "Зима" : "Лето";
                var status = $"{mode} | {WeatherConditions.GetLabel(CurrentKind)} | {season}";
                if (_observation != null)
                {
                    var temperature = Mathf.RoundToInt(_observation.temperature_2m);
                    var time = _observation.time.Length >= 16 ? _observation.time.Substring(11, 5) : _observation.time;
                    status += $"\nAPI: {temperature} °C | {time}";
                }
                else
                {
                    status += "\nНет данных API";
                }

                if (_requesting)
                    status += " | обновление";
                else if (_lastRequestFailed)
                    status += " | офлайн";

                return status;
            }
        }

        private static long UtcNow => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        private void Awake()
        {
            LoadEnvironmentPreferences();
            SnowPhysicsEnabled = PlayerPrefs.GetInt(SnowPhysicsKey, 1) != 0;
            LoadCachedWeather();
            _appliedRemoteEnvironment = Remote;
            _season = GetSeason();
            if (skyBackground != null)
            {
                _backgroundFader = new SeasonalBackgroundFader(skyBackground);
            }
            ApplyBackgrounds();
            _currentLook = GetActiveLook();
            _targetLook = _currentLook;
            _startLook = _currentLook;
            _transitionElapsed = transitionSeconds;

            if (weatherOverlay != null)
            {
                _material = new Material(weatherOverlay.material);
                weatherOverlay.material = _material;
                CreateWeatherLayers();
                if (weatherDisplayShader != null)
                {
                    _weatherRenderLayer = new WeatherRenderLayer(weatherOverlay, _material, weatherDisplayShader);
                    if (_foreground != null)
                    {
                        _foregroundRenderLayer = new WeatherRenderLayer(_foreground, _foregroundMaterial, weatherDisplayShader);
                    }
                }
                ApplyVisuals(0f);
            }

            RefreshSchedule();
            if (showDebugMenu && debugParent != null)
            {
                _debugMenu = new WeatherDebugMenu(this, debugParent, TMP_Settings.defaultFontAsset);
            }
        }

        private void OnEnable()
        {
            RemoteGameProgress.Changed += ApplyRemoteEnvironment;
            RequestIfDue();
        }

        private void Update()
        {
            RequestIfDue();
            if (Time.unscaledTime >= _nextRemoteSyncAt)
            {
                _nextRemoteSyncAt = Time.unscaledTime + 15f;
                StartCoroutine(RemoteGameProgress.Sync(CurrentEnvironment));
                StartCoroutine(AchievementProgress.Synchronize());
            }
            if (Time.unscaledTime >= _nextSeasonCheck)
            {
                _nextSeasonCheck = Time.unscaledTime + 1f;
                RefreshSeason();
            }
            if (_transitionElapsed < transitionSeconds)
            {
                _transitionElapsed += Time.unscaledDeltaTime;
                var progress = Mathf.SmoothStep(0f, 1f, _transitionElapsed / transitionSeconds);
                _currentLook = new WeatherLook(Vector4.Lerp(_startLook.Conditions, _targetLook.Conditions, progress),
                    Vector4.Lerp(_startLook.Lighting, _targetLook.Lighting, progress));
            }

            _backgroundFader?.Advance(Time.unscaledDeltaTime);
            ApplyVisuals(Time.unscaledDeltaTime);
            var listenForShake = Application.isFocused && (pageSlider == null || !pageSlider.IsOpen) &&
                                 SnowPhysicsEnabled && _snow != null &&
                                 (_snow.HasPiles || _currentLook.Conditions.y > 0.025f);
            _snowShake.SetActive(listenForShake);
            if (listenForShake && _snowShake.TryDetect(snowShakeThreshold, snowShakeWindow, out var impulse))
            {
                if (_snow.ShakeOffSnow(impulse))
                    AchievementProgress.Unlock(AchievementProgress.ShakeSnow);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                _snowShake.Stop();
            }
            if (!paused)
            {
                _nextRemoteSyncAt = 0f;
                RefreshSeason();
                RequestIfDue();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                _snowShake.Stop();
            }
            if (focused)
            {
                _nextRemoteSyncAt = 0f;
                RefreshSeason();
                RequestIfDue();
            }
        }

        private void OnDisable()
        {
            RemoteGameProgress.Changed -= ApplyRemoteEnvironment;
            RemoteGameProgress.CancelSync();
            AchievementProgress.CancelSync();
            _snowShake.Stop();
            var request = _activeRequest;
            _activeRequest = null;
            request?.Abort();
            StopAllCoroutines();
            request?.Dispose();
            _requesting = false;
            RefreshSchedule();
        }

        private void OnDestroy()
        {
            _weatherRenderLayer?.Dispose();
            _foregroundRenderLayer?.Dispose();
            if (_material != null)
            {
                Destroy(_material);
            }

            if (_foregroundMaterial != null)
            {
                Destroy(_foregroundMaterial);
            }
        }

        public void SetManualWeather(WeatherKind kind)
        {
            ApplyEnvironmentPreferences(kind == WeatherKind.ClearNight ? WeatherKind.Sunny : kind,
                kind == WeatherKind.ClearNight ? WeatherTimeOfDay.Night : WeatherTimeOfDay.Day, _seasonOverride);
        }

        public void UseAutomaticWeather()
        {
            ApplyEnvironmentPreferences(null, WeatherTimeOfDay.Any, _seasonOverride);
        }

        public void SetWeatherMode(WeatherKind? kind)
        {
            if (IsWeatherForced) return;
            ApplyEnvironmentPreferences(kind, _timeOfDayMode, _seasonOverride);
        }

        public void SetTimeOfDayMode(WeatherTimeOfDay mode)
        {
            if (IsTimeForced) return;
            ApplyEnvironmentPreferences(_manualWeather, mode, _seasonOverride);
        }

        public void SetSeasonMode(WeatherSeasonMode mode)
        {
            if (IsSeasonForced) return;
            ApplyEnvironmentPreferences(_manualWeather, _timeOfDayMode, mode);
        }

        public void SetSnowPhysicsEnabled(bool enabled)
        {
            if (SnowPhysicsEnabled == enabled)
            {
                return;
            }

            SnowPhysicsEnabled = enabled;
            PlayerPrefs.SetInt(SnowPhysicsKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            _snow?.SetPhysicsEnabled(enabled);
            if (!enabled)
            {
                _snowShake.Stop();
            }
        }

        private static void LoadEnvironmentPreferences()
        {
            if (_preferencesLoaded)
            {
                return;
            }

            var weather = PlayerPrefs.GetInt(WeatherModeKey, -1);
            _manualWeather = Enum.IsDefined(typeof(WeatherKind), weather) && weather != (int)WeatherKind.ClearNight
                ? (WeatherKind?)weather : null;
            var timeOfDay = PlayerPrefs.GetInt(TimeOfDayModeKey, (int)WeatherTimeOfDay.Any);
            _timeOfDayMode = Enum.IsDefined(typeof(WeatherTimeOfDay), timeOfDay)
                ? (WeatherTimeOfDay)timeOfDay : WeatherTimeOfDay.Any;
            var season = PlayerPrefs.GetInt(SeasonModeKey, -1);
            _seasonOverride = Enum.IsDefined(typeof(WeatherSeasonMode), season) ? (WeatherSeasonMode?)season : null;
            _preferencesLoaded = true;
        }

        private void ApplyEnvironmentPreferences(WeatherKind? weather, WeatherTimeOfDay timeOfDay, WeatherSeasonMode? season)
        {
            _manualWeather = weather;
            _timeOfDayMode = timeOfDay;
            _seasonOverride = season;
            PlayerPrefs.SetInt(WeatherModeKey, weather.HasValue ? (int)weather.Value : -1);
            PlayerPrefs.SetInt(TimeOfDayModeKey, (int)timeOfDay);
            PlayerPrefs.SetInt(SeasonModeKey, season.HasValue ? (int)season.Value : -1);
            PlayerPrefs.Save();

            _season = GetSeason();
            ChangeWeather();
            RequestIfDue();
        }

        private WeatherSeason GetSeason()
        {
            var effective = IsSeasonForced ? (WeatherSeasonMode)Remote.season : SeasonMode;
            return effective switch
            {
                WeatherSeasonMode.Winter => WeatherSeason.Winter,
                WeatherSeasonMode.Summer => WeatherSeason.Summer,
                _ => WeatherBackgrounds.GetSeason(DateTimeOffset.UtcNow, summerStartMonth, summerStartDay,
                    winterStartMonth, winterStartDay)
            };
        }

        private void RefreshSeason()
        {
            var current = GetSeason();
            if (current != _season || IsNight != _backgroundNight)
            {
                _season = current;
                ChangeWeather();
            }
        }

        private bool IsNight => (IsTimeForced ? (WeatherTimeOfDay)Remote.timeOfDay : _timeOfDayMode) switch
        {
            WeatherTimeOfDay.Day => false,
            WeatherTimeOfDay.Night => true,
            _ => _observation != null && UtcNow - _fetchedAtUtc <= refreshIntervalSeconds * 2f
                ? _observation.is_day == 0 : IsLocalNight()
        };

        private static bool IsLocalNight()
        {
            var hour = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(GameDayClock.YekaterinburgUtcOffsetHours)).Hour;
            return hour < 6 || hour >= 18;
        }

        private void ApplyBackgrounds()
        {
            var weather = CurrentKind;
            var night = IsNight;
            GameAudioController.SetEnvironment(_season == WeatherSeason.Winter, night, weather);
            if (_backgroundsInitialized && _backgroundWeather == weather && _backgroundNight == night &&
                _appliedSeason == _season)
            {
                return;
            }

            var seasonChanged = _backgroundsInitialized && _appliedSeason != _season;
            _backgroundsInitialized = true;
            _backgroundWeather = weather;
            _backgroundNight = night;
            _appliedSeason = _season;

            var defaults = _season == WeatherSeason.Winter ? winterBackgrounds : summerBackgrounds;
            var main = WeatherBackgrounds.Resolve(defaults, backgroundVariants, _season, weather, night);
            if (skyBackground != null && main != null)
            {
                _backgroundFader?.SetBackground(main, seasonChanged ? backgroundFadeSeconds : 0f);
            }

            seasonalLogo?.SetWinter(_season == WeatherSeason.Winter);
        }

        private WeatherLook GetActiveLook()
        {
            var night = IsNight;
            var manual = EffectiveManualWeather;
            var look = manual.HasValue ? WeatherConditions.GetLook(manual.Value, night)
                : _observation != null ? WeatherConditions.GetLook(_observation, night)
                : WeatherConditions.GetLook(WeatherKind.Sunny, night);

            if (_season == WeatherSeason.Winter && CurrentKind == WeatherKind.Cloudy)
            {
                var conditions = look.Conditions;
                conditions.y = 0.13f;
                return new WeatherLook(conditions, look.Lighting);
            }

            return look;
        }

        private void ChangeWeather()
        {
            ApplyBackgrounds();
            _startLook = _currentLook;
            _targetLook = GetActiveLook();
            _transitionElapsed = 0f;
            if (transitionSeconds <= 0f)
            {
                _currentLook = _targetLook;
            }

            _debugMenu?.Refresh();
        }

        private RemoteEnvironment _appliedRemoteEnvironment;

        private void ApplyRemoteEnvironment()
        {
            var current = Remote;
            var previous = _appliedRemoteEnvironment;
            if (previous != null && previous.weather == current.weather && previous.timeOfDay == current.timeOfDay && previous.season == current.season)
                return;
            _appliedRemoteEnvironment = current;
            _season = GetSeason();
            ChangeWeather();
            _nextRemoteSyncAt = 0f;
        }

        private void CreateWeatherLayers()
        {
            var parent = weatherOverlay.rectTransform.parent;
            var celestial = CreateLayer("CelestialSprites", parent);
            celestial.SetSiblingIndex(weatherOverlay.transform.GetSiblingIndex() + 1);
            _sun = CreateCelestialImage("Sun", celestial, sunSprite, celestialPosition, sunSize);
            _moon = CreateCelestialImage("Moon", celestial, moonSprite, celestialPosition, moonSize);

            var snow = CreateLayer("Snowflakes", parent);
            // The changing particle mesh must not rebuild the batches of the entire main UI.
            snow.gameObject.AddComponent<Canvas>();
            _snow = snow.gameObject.AddComponent<WeatherSnowGraphic>();
            _snow.raycastTarget = false;
            _snow.maskable = false;
            _snow.SetButtonSurfaces(GetComponentsInChildren<Button>(true));
            _snow.SetPhysicsEnabled(SnowPhysicsEnabled);

            if (foregroundShader != null)
            {
                var foreground = CreateLayer("WeatherForeground", parent);
                _foreground = foreground.gameObject.AddComponent<RawImage>();
                _foreground.raycastTarget = false;
                _foreground.maskable = false;
                _foregroundMaterial = new Material(foregroundShader);
                _foreground.material = _foregroundMaterial;
            }
        }

        private static RectTransform CreateLayer(string name, Transform parent)
        {
            var layer = new GameObject(name, typeof(RectTransform));
            layer.layer = parent.gameObject.layer;
            var rect = layer.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image CreateCelestialImage(string name, Transform parent, Sprite sprite, Vector2 position, float size)
        {
            var rect = CreateLayer(name, parent);
            rect.anchorMin = rect.anchorMax = position;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(size, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.maskable = false;
            image.enabled = sprite != null;
            return image;
        }

        private void ApplyVisuals(float deltaTime)
        {
            if (_material == null)
            {
                return;
            }

            if (pageSlider != null && pageSlider.IsOpen)
            {
                return;
            }

            if (!SceneTransition.IsRunning && Application.isFocused)
            {
                var clearNight = _backgroundWeather == WeatherKind.ClearNight && _currentLook.Lighting.y > 0.8f &&
                    _currentLook.Conditions.w < 0.35f;
                var snow = _currentLook.Conditions.y > 0.1f;
                if (clearNight && !_sawClearNight) AchievementProgress.Unlock(AchievementProgress.ClearNight);
                if (snow && !_sawSnow) AchievementProgress.Unlock(AchievementProgress.FirstSnow);
                _sawClearNight = clearNight;
                _sawSnow = snow;
            }

            _material.SetVector(ConditionsId, _currentLook.Conditions);
            _material.SetVector(LightingId, _currentLook.Lighting);
            var weatherTime = Time.unscaledTime;
            _material.SetFloat(TimeId, weatherTime);

            // Match the lightning cycle in MainWeather and WeatherForeground.
            if (_currentLook.Lighting.z > 0.001f && CurrentKind == WeatherKind.Thunderstorm)
            {
                const float lightningInterval = 7.6f;
                var stormTime = weatherTime + 1.7f;
                var eventIndex = Mathf.FloorToInt(stormTime / lightningInterval);
                var flashClock = stormTime - eventIndex * lightningInterval;
                if (eventIndex != _lastThunderEvent && flashClock < 0.25f)
                {
                    _lastThunderEvent = eventIndex;
                    GameAudioController.PlayThunder();
                }
            }

            if (_foregroundMaterial != null)
            {
                _foregroundMaterial.SetVector(ConditionsId, _currentLook.Conditions);
                _foregroundMaterial.SetVector(LightingId, _currentLook.Lighting);
                _foregroundMaterial.SetFloat(TimeId, weatherTime);
                _foreground.enabled = _currentLook.Conditions.z > 0.001f || _currentLook.Lighting.x > 0.001f ||
                                     _currentLook.Lighting.y > 0.001f || _currentLook.Lighting.z > 0.001f ||
                                     _currentLook.Conditions.w > 0.001f;
            }

            var sunVisibility = _currentLook.Lighting.x * (1f - _currentLook.Conditions.w * 0.5f);
            var moonVisibility = _currentLook.Lighting.y * Mathf.Clamp01(1f - _currentLook.Conditions.w * 1.25f);
            UpdateCelestial(_sun, sunVisibility * 0.23f, celestialPosition, sunSize);
            UpdateCelestial(_moon, moonVisibility, celestialPosition, moonSize);
            _snow?.Advance(_currentLook.Conditions.y, _currentLook.Lighting.w, deltaTime);

            var celestial = new Vector4(celestialPosition.x, celestialPosition.y, 0f, 0f);
            _material.SetVector(CelestialId, celestial);
            if (_foregroundMaterial != null)
            {
                _foregroundMaterial.SetVector(CelestialId, celestial);
            }

            var size = weatherOverlay.rectTransform.rect.size;
            if (size.x <= 0f || size.y <= 0f)
            {
                return;
            }
            if (size != _lastOverlaySize)
            {
                _lastOverlaySize = size;
                var width = Mathf.Max(64f, pixelGridWidth);
                var grid = new Vector4(width, Mathf.Round(width * size.y / size.x), 0f, 0f);
                _material.SetVector(GridId, grid);
                if (_foregroundMaterial != null)
                {
                    _foregroundMaterial.SetVector(GridId, grid);
                }
            }

            _material.SetVector(CelestialSizeId, new Vector4(sunSize / size.x, moonSize / size.x, 0f, 0f));

            if (_currentLook.Lighting.y > 0.001f)
            {
                UpdateSkySource();
            }

            // Two samples per weather-grid pixel preserve the softer glow and moving sun rays.
            var renderWidth = Mathf.RoundToInt(Mathf.Max(64f, pixelGridWidth) * 2f);
            var renderHeight = Mathf.Clamp(Mathf.RoundToInt(renderWidth * size.y / size.x), 1, SystemInfo.maxTextureSize);
            _weatherRenderLayer?.Render(renderWidth, renderHeight);
            _foregroundRenderLayer?.Render(renderWidth, renderHeight);
        }

        private void UpdateSkySource()
        {
            var source = _backgroundFader != null ? _backgroundFader.VisibleBackground : skyBackground;
            UpdateSkySource(source, ref _skySprite, SkyTextureId, SkyUvRectId, SkyUvTransformId, HasSkySourceId);
            UpdateSkySource(_backgroundFader?.FadingBackground, ref _secondarySkySprite,
                SecondarySkyTextureId, SecondarySkyUvRectId, SecondarySkyUvTransformId, HasSecondarySkySourceId);
        }

        private void UpdateSkySource(Image source, ref Sprite cachedSprite, int textureId, int rectId, int transformId, int availableId)
        {
            var sprite = source != null ? source.overrideSprite : null;
            if (sprite == null)
            {
                _material.SetFloat(availableId, 0f);
                return;
            }

            var background = source.rectTransform;
            var rect = background.rect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                _material.SetFloat(availableId, 0f);
                return;
            }

            if (cachedSprite != sprite)
            {
                cachedSprite = sprite;
                _material.SetTexture(textureId, sprite.texture);
                _material.SetVector(rectId, DataUtility.GetOuterUV(sprite));
            }

            // Map the overlay to the actual background, including the crop from AspectRatioFitter.
            var overlay = weatherOverlay.rectTransform;
            var min = background.InverseTransformPoint(overlay.TransformPoint(overlay.rect.min));
            var max = background.InverseTransformPoint(overlay.TransformPoint(overlay.rect.max));
            _material.SetVector(transformId, new Vector4(
                (max.x - min.x) / rect.width, (max.y - min.y) / rect.height,
                (min.x - rect.xMin) / rect.width, (min.y - rect.yMin) / rect.height));
            _material.SetFloat(availableId, 1f);
        }

        private static void UpdateCelestial(Image image, float opacity, Vector2 position, float size)
        {
            if (image != null && image.sprite != null)
            {
                var rect = image.rectTransform;
                if (rect.anchorMin != position)
                {
                    rect.anchorMin = rect.anchorMax = position;
                    rect.anchoredPosition = Vector2.zero;
                }
                if (rect.sizeDelta.x != size)
                {
                    rect.sizeDelta = new Vector2(size, size);
                }
                image.color = new Color(1f, 1f, 1f, opacity);
                image.enabled = opacity > 0.001f;
            }
        }

        private void RefreshSchedule()
        {
            var now = UtcNow;
            var retryAt = _lastAttemptUtc > 0 ? _lastAttemptUtc + (long)retryIntervalSeconds : now;
            var refreshAt = _fetchedAtUtc > 0 ? _fetchedAtUtc + (long)refreshIntervalSeconds : now;
            _nextRequestUtc = Math.Max(Math.Min(retryAt, now + (long)retryIntervalSeconds),
                Math.Min(refreshAt, now + (long)refreshIntervalSeconds));
        }

        private void RequestIfDue()
        {
            if (!isActiveAndEnabled || _requesting || UtcNow < _nextRequestUtc)
            {
                return;
            }

            _requesting = true;
            _lastAttemptUtc = UtcNow;
            _debugMenu?.Refresh();
            StartCoroutine(FetchWeather());
        }

        private IEnumerator FetchWeather()
        {
            var request = UnityWebRequest.Get(ApiUrl);
            _activeRequest = request;
            request.timeout = requestTimeoutSeconds;
            yield return request.SendWebRequest();

            var observation = request.result == UnityWebRequest.Result.Success
                ? ParseObservation(request.downloadHandler.text) : null;
            _activeRequest = null;
            request.Dispose();

            _lastRequestFailed = observation == null;
            if (observation != null)
            {
                _observation = observation;
                _fetchedAtUtc = UtcNow;
                PlayerPrefs.SetString(CacheKey, JsonUtility.ToJson(new WeatherCache
                {
                    observation = observation,
                    fetchedAtUtc = _fetchedAtUtc
                }));
                PlayerPrefs.Save();
            }

            _requesting = false;
            _nextRequestUtc = UtcNow + (long)(_lastRequestFailed ? retryIntervalSeconds : refreshIntervalSeconds);
            if (!_lastRequestFailed && (!IsManual || _timeOfDayMode == WeatherTimeOfDay.Any))
            {
                ChangeWeather();
            }
            _debugMenu?.Refresh();
        }

        private static WeatherObservation ParseObservation(string json)
        {
            try
            {
                var response = JsonUtility.FromJson<WeatherResponse>(json);
                return response?.current != null && response.current.IsValid ? response.current : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private void LoadCachedWeather()
        {
            try
            {
                var json = PlayerPrefs.GetString(CacheKey, string.Empty);
                if (string.IsNullOrEmpty(json))
                {
                    return;
                }

                var cached = JsonUtility.FromJson<WeatherCache>(json);
                if (cached?.observation != null && cached.observation.IsValid)
                {
                    _observation = cached.observation;
                    _fetchedAtUtc = cached.fetchedAtUtc;
                }
            }
            catch (ArgumentException)
            {
                // The next successful request will replace a damaged cache.
            }
        }

        [Serializable]
        private sealed class WeatherResponse
        {
            public WeatherObservation current = null;
        }

        [Serializable]
        private sealed class WeatherCache
        {
            public WeatherObservation observation;
            public long fetchedAtUtc;
        }
    }
}
