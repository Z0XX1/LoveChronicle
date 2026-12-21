using System;
using System.Collections;
using TMPro;
using LoveChronicle.Calendar;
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
        [SerializeField, FormerlySerializedAs("moonPosition")] private Vector2 celestialPosition = new Vector2(0.89f, 0.925f);
        [SerializeField, Min(16f)] private float sunSize = 110f;
        [SerializeField, Min(16f)] private float moonSize = 126f;
        [SerializeField, Min(60f)] private float refreshIntervalSeconds = 900f;
        [SerializeField, Min(15f)] private float retryIntervalSeconds = 60f;
        [SerializeField, Min(1)] private int requestTimeoutSeconds = 12;
        [SerializeField, Min(0f)] private float transitionSeconds = 1.2f;
        [SerializeField, Min(64f)] private float pixelGridWidth = 180f;

        [Header("Seasonal backgrounds")]
        [SerializeField] private Image bookBackground;
        [SerializeField] private Shader bookNightShader;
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
        private static readonly int BookNightId = Shader.PropertyToID("_Night");
        private static readonly int BookAlreadyNightId = Shader.PropertyToID("_AlreadyNight");

        private static WeatherKind? _manualWeather;
        private static WeatherTimeOfDay _timeOfDayMode;
        private static WeatherSeasonMode? _seasonOverride;
        private static bool _preferencesLoaded;
        private static long _lastAttemptUtc;
        private static bool _lastRequestFailed;

        private Material _material;
        private Material _foregroundMaterial;
        private RawImage _foreground;
        private Image _sun;
        private Image _moon;
        private WeatherSnowGraphic _snow;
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
        private Material _bookMaterial;
        private SeasonalBackgroundFader _backgroundFader;
        private Sprite _currentBookSprite;
        private bool _bookAlreadyNight;
        private WeatherSeason _season;
        private WeatherSeason _appliedSeason;
        private WeatherKind _backgroundWeather;
        private bool _backgroundNight;
        private bool _backgroundsInitialized;
        private float _nextSeasonCheck;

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
                var kind = _manualWeather ?? (_observation != null
                    ? WeatherConditions.GetKind(_observation) : WeatherKind.Sunny);
                return kind == WeatherKind.Sunny || kind == WeatherKind.ClearNight
                    ? IsNight ? WeatherKind.ClearNight : WeatherKind.Sunny
                    : kind;
            }
        }

        public bool IsManual => _manualWeather.HasValue;
        public WeatherKind? ManualWeather => _manualWeather;
        public WeatherTimeOfDay TimeOfDayMode => _timeOfDayMode;
        public WeatherSeasonMode SeasonMode => _seasonOverride ?? seasonMode;
        public WeatherSeason CurrentSeason => _season;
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
            _season = GetSeason();
            if (skyBackground != null)
            {
                _backgroundFader = new SeasonalBackgroundFader(skyBackground);
            }
            if (bookBackground != null && bookNightShader != null)
            {
                _bookMaterial = new Material(bookNightShader);
                bookBackground.material = _bookMaterial;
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
            RequestIfDue();
        }

        private void Update()
        {
            RequestIfDue();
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
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused)
            {
                RefreshSeason();
                RequestIfDue();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused)
            {
                RefreshSeason();
                RequestIfDue();
            }
        }

        private void OnDisable()
        {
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
            if (_material != null)
            {
                Destroy(_material);
            }

            if (_foregroundMaterial != null)
            {
                Destroy(_foregroundMaterial);
            }
            if (_bookMaterial != null)
            {
                Destroy(_bookMaterial);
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
            ApplyEnvironmentPreferences(kind, _timeOfDayMode, _seasonOverride);
        }

        public void SetTimeOfDayMode(WeatherTimeOfDay mode)
        {
            ApplyEnvironmentPreferences(_manualWeather, mode, _seasonOverride);
        }

        public void SetSeasonMode(WeatherSeasonMode mode)
        {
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
            return SeasonMode switch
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

        private bool IsNight => _timeOfDayMode switch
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
            WeatherBackgrounds.Resolve(defaults, backgroundVariants, _season, weather, night,
                out var main, out var book, out var bookAlreadyNight);
            if (skyBackground != null && main != null)
            {
                _backgroundFader?.SetBackground(main, seasonChanged ? backgroundFadeSeconds : 0f);
            }

            if (bookBackground != null && book != null)
            {
                // The existing winter night artwork already has the matching tint.
                _bookAlreadyNight = night && bookAlreadyNight;
                _currentBookSprite = book;
            }

            seasonalLogo?.SetWinter(_season == WeatherSeason.Winter);
        }

        private WeatherLook GetActiveLook()
        {
            var night = IsNight;
            var look = _manualWeather.HasValue ? WeatherConditions.GetLook(_manualWeather.Value, night)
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

        private void CreateWeatherLayers()
        {
            var parent = weatherOverlay.rectTransform.parent;
            var celestial = CreateLayer("CelestialSprites", parent);
            celestial.SetSiblingIndex(weatherOverlay.transform.GetSiblingIndex() + 1);
            _sun = CreateCelestialImage("Sun", celestial, sunSprite, celestialPosition, sunSize);
            _moon = CreateCelestialImage("Moon", celestial, moonSprite, celestialPosition, moonSize);

            var snow = CreateLayer("Snowflakes", parent);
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
            UpdateBookLighting();
            if (_material == null)
            {
                return;
            }

            _material.SetVector(ConditionsId, _currentLook.Conditions);
            _material.SetVector(LightingId, _currentLook.Lighting);
            _material.SetFloat(TimeId, Time.unscaledTime);

            if (_foregroundMaterial != null)
            {
                _foregroundMaterial.SetVector(ConditionsId, _currentLook.Conditions);
                _foregroundMaterial.SetVector(LightingId, _currentLook.Lighting);
                _foregroundMaterial.SetFloat(TimeId, Time.unscaledTime);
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
            if (size != _lastOverlaySize && size.x > 0f && size.y > 0f)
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

            if (size.x > 0f)
            {
                _material.SetVector(CelestialSizeId, new Vector4(sunSize / size.x, moonSize / size.x, 0f, 0f));
            }

            if (_currentLook.Lighting.y > 0.001f)
            {
                UpdateSkySource();
            }
        }

        private void UpdateBookLighting()
        {
            if (bookBackground == null || _currentBookSprite == null)
            {
                return;
            }

            if (_bookMaterial == null)
            {
                bookBackground.sprite = _currentBookSprite;
                return;
            }

            var night = _currentLook.Lighting.y;
            var defaults = _season == WeatherSeason.Winter ? winterBackgrounds : summerBackgrounds;
            // During the light transition use the day artwork so the border darkens smoothly.
            var showNightArtwork = _bookAlreadyNight && night >= 0.999f;
            var sprite = _bookAlreadyNight && !showNightArtwork && defaults?.bookDefault != null
                ? defaults.bookDefault : _currentBookSprite;
            if (bookBackground.sprite != sprite)
            {
                bookBackground.sprite = sprite;
            }

            _bookMaterial.SetFloat(BookNightId, night);
            _bookMaterial.SetFloat(BookAlreadyNightId, showNightArtwork ? 1f : 0f);
            _bookMaterial.SetVector(SkyUvRectId, DataUtility.GetOuterUV(sprite));
            _bookMaterial.SetVector(ConditionsId, _currentLook.Conditions);
            _bookMaterial.SetVector(LightingId, _currentLook.Lighting);
            _bookMaterial.SetFloat(TimeId, Time.unscaledTime);
            _bookMaterial.SetVector(CelestialId, new Vector4(celestialPosition.x, celestialPosition.y, 0f, 0f));
            var size = bookBackground.rectTransform.rect.size;
            if (size.x > 0f && size.y > 0f)
            {
                _bookMaterial.SetVector(GridId, new Vector4(pixelGridWidth, pixelGridWidth * size.y / size.x, 0f, 0f));
            }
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
