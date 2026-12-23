using System.Collections;
using LoveChronicle.Audio;
using LoveChronicle.Identity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    internal sealed class AchievementNotification : MonoBehaviour
    {
        private const float EmptyHoldSeconds = 1f;
        private const float ChargeSeconds = 1f;
        private const float BurstSeconds = 2.8f;
        private const float BubbleLifetimeMin = 3.8f;
        private const float PlaqueHoldSeconds = 2.15f;
        private const float PlaqueGrowSeconds = 0.28f;
        private const float PlaqueShrinkSeconds = 0.24f;
        private const float ChargeShakeAmplitude = 7.392f;
        private const float ChargeShakeStartFrequency = 4f;
        private const float ChargeShakeEndFrequency = 12f;
        private const float ImpactSettleSeconds = 0.06f;
        private const float ParticleFadeSeconds = 1.15f;
        private const int ParticleCount = 116;
        private const int RareParticleCount = 84;
        private const int RareBubbleCount = 32;
        private static readonly Color Gold = new Color32(255, 205, 91, 255);
        private static readonly Color Amber = new Color32(255, 163, 46, 255);
        private static readonly Color Cream = new Color32(255, 246, 202, 255);
        private RectTransform _safeArea, _plaque, _effects;
        private CanvasGroup _group, _details;
        private Image _glow, _crystalHalo, _flash, _whiteFlash;
        private Image _mysteryIcon, _unlockedIcon;
        private AchievementIcons _icons;
        private TMP_Text _title, _label, _mystery;
        private Texture2D _glowTexture, _flashTexture, _sparkTexture, _orbTexture, _crystalTexture;
        private Sprite _glowSprite, _flashSprite, _sparkSprite, _orbSprite, _ringSprite, _crystalSprite;
        private Vector2 _size;
        private Coroutine _animation;
        private AchievementDefinition _presenting;
        private bool _checkPending = true;
        private bool _automatic;
        private readonly RectTransform[] _particles = new RectTransform[ParticleCount];
        private readonly Image[] _particleImages = new Image[ParticleCount];
        private readonly Vector2[] _velocities = new Vector2[ParticleCount];
        private readonly float[] _lifetimes = new float[ParticleCount];
        private readonly float[] _delays = new float[ParticleCount];
        private readonly float[] _phases = new float[ParticleCount];
        private readonly float[] _spin = new float[ParticleCount];

        public static AchievementNotification Create(Sprite plaqueSprite, TMP_FontAsset font,
            Vector2 referenceResolution, bool automatic = true)
        {
            var root = new GameObject("AchievementNotifications", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.layer = 5;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var notification = root.AddComponent<AchievementNotification>();
            notification._automatic = automatic;
            notification.Configure(plaqueSprite, font);
            return notification;
        }

        private void Configure(Sprite plaqueSprite, TMP_FontAsset font)
        {
            if (plaqueSprite == null) return;
            _icons = AchievementIcons.Load();
            _safeArea = AdminUi.Rect(transform, "SafeArea");
            AdminUi.Stretch(_safeArea);
            _safeArea.gameObject.AddComponent<SafeAreaFitter>();
            _plaque = AdminUi.Rect(_safeArea, "UnlockPlaque");
            _plaque.anchorMin = _plaque.anchorMax = new Vector2(0.5f, 1);
            _size = AchievementPlaqueLayout.Size(plaqueSprite);
            _plaque.sizeDelta = _size;
            _group = _plaque.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _glowTexture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            _glowTexture.filterMode = FilterMode.Bilinear;
            _glowTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[64 * 64];
            for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
            {
                var distance = new Vector2((x - 31.5f) / 32, (y - 31.5f) / 32).magnitude;
                var alpha = Mathf.Pow(Mathf.Clamp01(1 - distance), 1.3f);
                pixels[y * 64 + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
            _glowTexture.SetPixels32(pixels);
            _glowTexture.Apply(false, true);
            _glowSprite = Sprite.Create(_glowTexture, new Rect(0, 0, 64, 64), Vector2.one * 0.5f);
            _flashSprite = CreateFlashSprite();
            _sparkSprite = CreateSparkSprite();
            _crystalSprite = CreateCrystalSprite();
            CreateOrbSprites();
            _glow = AdminUi.Image(Centered(_plaque, "Glow", new Vector2(_size.x * 1.65f, _size.y * 4.2f)), Gold, _glowSprite);
            _crystalHalo = AdminUi.Image(Centered(_plaque, "CrystalHalo", new Vector2(_size.x * 1.5f, _size.y * 3.2f)),
                Color.clear, _glowSprite);
            AchievementPlaqueLayout.CreateBackground(Centered(_plaque, "Plaque", _size), plaqueSprite, Color.white);
            _flash = AdminUi.Image(Centered(_plaque, "Flash", new Vector2(_size.x * 1.5f, _size.y * 3f)), Color.white, _glowSprite);

            var mysteryRect = Centered(_plaque, "Mystery", _size);
            _mystery = mysteryRect.gameObject.AddComponent<TextMeshProUGUI>();
            AchievementPlaqueLayout.ConfigureText(_mystery, font);
            _mystery.fontSize = 54;
            _mystery.fontSizeMax = 54;
            _mystery.text = "???";
            _mystery.color = new Color32(168, 115, 82, 255);
            _mysteryIcon = AchievementPlaqueLayout.CreateIcon(_plaque);
            var lockedIcon = _icons != null ? _icons.GetIcon(null, false) : null;
            AchievementPlaqueLayout.SetIcon(_mysteryIcon, lockedIcon);
            _mysteryIcon.color = _mystery.color;
            AchievementPlaqueLayout.SetTextArea(_mystery, lockedIcon != null);

            var details = Centered(_plaque, "Details", _size);
            _details = details.gameObject.AddComponent<CanvasGroup>();
            _details.blocksRaycasts = false;
            _unlockedIcon = AchievementPlaqueLayout.CreateIcon(details);
            _title = AdminUi.Rect(details, "Title").gameObject.AddComponent<TextMeshProUGUI>();
            var textRect = AdminUi.Rect(details, "Description");
            _label = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            AchievementPlaqueLayout.ConfigureDetails(_title, _label, font, true);
            _title.color = _label.color = new Color32(117, 86, 64, 255);

            _whiteFlash = AdminUi.Image(Centered(_plaque, "WhiteFlash", _size * 0.98f), Color.white, _flashSprite);

            _effects = Centered(_safeArea, "Burst", Vector2.zero);
            _effects.anchorMin = _effects.anchorMax = new Vector2(0.5f, 1f);
            for (var i = 0; i < ParticleCount; i++)
            {
                var particle = Centered(_effects, "Spark", new Vector2(12, 12));
                _particles[i] = particle;
                var sprite = i >= RareBubbleCount ? _sparkSprite : i % 2 == 0 ? _orbSprite : _ringSprite;
                _particleImages[i] = AdminUi.Image(particle, Gold, sprite);
            }
            _effects.gameObject.SetActive(false);
            _plaque.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_automatic || !_checkPending || _plaque == null || _animation != null || SceneTransition.IsRunning) return;
            var achievement = AchievementProgress.NextNotification();
            if (achievement != null) _animation = StartCoroutine(Present(achievement, DeviceIdentity.ProfileId));
            else _checkPending = false;
        }

        public IEnumerator PresentPending(AchievementDefinition achievement)
        {
            var profileId = DeviceIdentity.ProfileId;
            if (_plaque == null || _animation != null || !AchievementProgress.IsPending(achievement, profileId)) yield break;
            Canvas.ForceUpdateCanvases();
            _animation = StartCoroutine(Present(achievement, profileId));
            while (_animation != null) yield return null;
        }

        private void OnEnable() => AchievementProgress.Changed += CheckForNotifications;

        private void OnDisable() => AchievementProgress.Changed -= CheckForNotifications;

        private void CheckForNotifications()
        {
            _checkPending = true;
            if (_presenting == null || AchievementProgress.IsUnlocked(_presenting)) return;
            if (_animation != null) StopCoroutine(_animation);
            _animation = null;
            _presenting = null;
            _plaque.gameObject.SetActive(false);
            _effects.gameObject.SetActive(false);
        }

        private IEnumerator Present(AchievementDefinition achievement, string profileId)
        {
            var common = achievement.rarity == AchievementRarity.Common;
            var legendary = achievement.rarity == AchievementRarity.Legendary;
            Color auraColor = common ? new Color32(224, 255, 200, 255) :
                legendary ? new Color32(151, 206, 255, 255) : Gold;
            Color accentColor = common ? new Color32(178, 224, 145, 255) :
                legendary ? new Color32(179, 153, 255, 255) : Amber;
            Color highlightColor = legendary ? new Color32(225, 255, 255, 255) : Cream;
            var activeParticles = common ? 36 : legendary ? ParticleCount : RareParticleCount;
            var bubbleCount = common ? 12 : legendary ? 42 : RareBubbleCount;
            var strength = common ? 0.55f : legendary ? 1.35f : 1f;
            var burstSeconds = common ? 1.8f : legendary ? 3.8f : BurstSeconds;
            var hideAt = burstSeconds + PlaqueHoldSeconds;
            var endAt = hideAt + PlaqueGrowSeconds + PlaqueShrinkSeconds;
            for (var i = 0; i < ParticleCount; i++)
                _particles[i].gameObject.SetActive(i < activeParticles);
            _presenting = achievement;
            _plaque.gameObject.SetActive(true);
            _plaque.localScale = Vector3.one;
            _effects.gameObject.SetActive(false);
            _group.alpha = 1;
            _details.alpha = 0;
            _mystery.gameObject.SetActive(true);
            _mysteryIcon.gameObject.SetActive(_mysteryIcon.sprite != null);
            SetAlpha(_glow, 0);
            SetAlpha(_flash, 0);
            SetAlpha(_whiteFlash, 0);
            _glow.color = new Color(auraColor.r, auraColor.g, auraColor.b, 0);
            _glow.rectTransform.localScale = Vector3.one;
            _crystalHalo.gameObject.SetActive(legendary);
            _crystalHalo.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0);
            _crystalHalo.rectTransform.localScale = Vector3.one;
            var scale = Mathf.Min(1f, _safeArea.rect.width / (_size.x + 48));
            _plaque.localScale = Vector3.one * scale;
            var visibleY = -_size.y * scale * 0.5f - 22;
            var restingPosition = new Vector2(0, visibleY);
            var topInset = ((RectTransform)transform).rect.height * (1 - _safeArea.anchorMax.y);
            var hiddenY = _size.y * scale * 0.5f + topInset + 24;
            _plaque.anchoredPosition = new Vector2(0, hiddenY);
            for (var t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                var progress = 1 - Mathf.Pow(1 - t / 0.4f, 3);
                _plaque.anchoredPosition = new Vector2(0, Mathf.Lerp(hiddenY, visibleY, progress));
                yield return null;
            }
            _plaque.anchoredPosition = restingPosition;
            yield return new WaitForSecondsRealtime(EmptyHoldSeconds);

            GameAudioController.Play(GameSound.Achievement);
            var chargeCycles = (ChargeShakeStartFrequency + ChargeShakeEndFrequency) * ChargeSeconds * 0.5f;
            for (var t = 0f; t < ChargeSeconds; t += Time.unscaledDeltaTime)
            {
                var normalized = t / ChargeSeconds;
                var progress = Mathf.SmoothStep(0, 1, normalized);
                SetAlpha(_glow, progress * (common ? 0.45f : 0.8f));
                SetAlpha(_flash, progress * (common ? 0.35f : 0.65f));
                SetAlpha(_whiteFlash, progress * progress * 0.3f);
                _plaque.localScale = Vector3.one * (scale * Mathf.Lerp(1, 1.045f, progress));
                // Accelerate the oscillation and peak at the instant the charge bursts.
                var cycles = t * Mathf.Lerp(ChargeShakeStartFrequency, (ChargeShakeStartFrequency + ChargeShakeEndFrequency) * 0.5f, normalized);
                var shake = Mathf.Sin((cycles - chargeCycles + 0.25f) * (2f * Mathf.PI)) * ChargeShakeAmplitude * scale * progress * strength;
                _plaque.anchoredPosition = restingPosition + Vector2.right * shake;
                yield return null;
            }

            // The white flash covers the plaque before the rarity-colored aura and text appear.
            _mystery.gameObject.SetActive(false);
            _mysteryIcon.gameObject.SetActive(false);
            var icon = _icons != null ? _icons.GetIcon(achievement, true) : null;
            AchievementPlaqueLayout.SetIcon(_unlockedIcon, icon);
            AchievementPlaqueLayout.ConfigureDetails(_title, _label, _label.font, icon != null);
            _title.text = achievement.Title;
            _label.text = achievement.Text;
            _effects.anchoredPosition = restingPosition;
            _effects.localScale = Vector3.one * scale;
            _effects.gameObject.SetActive(true);
            for (var i = 0; i < activeParticles; i++)
            {
                var orb = i < bubbleCount;
                var spread = orb ? i / (float)(bubbleCount - 1) : (i - bubbleCount) / (float)(activeParticles - bubbleCount - 1);
                var angle = Mathf.Lerp(-Mathf.PI * 1.08f, Mathf.PI * 0.08f, spread) + Random.Range(-0.18f, 0.18f);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                _velocities[i] = (direction * (orb ? Random.Range(75f, 240f) : Random.Range(400f, 850f)) + Vector2.up * Random.Range(12f, orb ? 55f : 150f)) * strength;
                _particles[i].anchoredPosition = new Vector2(Random.Range(-_size.x * 0.38f, _size.x * 0.38f), Random.Range(-30f, 30f)) + direction * 28;
                var size = orb ? Random.Range(11f, 25f) : Random.Range(20f, 45f);
                _particles[i].sizeDelta = Vector2.one * size * (common ? 0.82f : legendary ? 1.12f : 1f);
                if (legendary && !orb && i % 3 != 0)
                    _particles[i].sizeDelta = new Vector2(size * 0.72f, size * 1.25f);
                _particles[i].localRotation = Quaternion.Euler(0, 0, Random.Range(-30f, 30f));
                _particles[i].localScale = Vector3.zero;
                _particleImages[i].sprite = orb ? (i % 2 == 0 ? _orbSprite : _ringSprite) :
                    legendary && i % 3 != 0 ? _crystalSprite : _sparkSprite;
                _particleImages[i].color = orb ? (i % 4 == 0 ? highlightColor : accentColor) :
                    (i % 3 == 0 ? highlightColor : auraColor);
                SetAlpha(_particleImages[i], 0f);
                _delays[i] = orb ? Random.Range(0f, 1.2f) : Random.Range(0f, 0.18f);
                _lifetimes[i] = orb ? Random.Range(Mathf.Min(BubbleLifetimeMin, endAt - _delays[i]), endAt - _delays[i]) :
                    Random.Range(2.5f, 4.2f) * (common ? 0.8f : legendary ? 1.25f : 1f);
                _phases[i] = Random.Range(0f, Mathf.PI * 2f);
                _spin[i] = Random.Range(-180f, 180f);
            }
            for (var t = 0f; t < endAt; t += Time.unscaledDeltaTime)
            {
                if (t < burstSeconds)
                {
                    var punch = Mathf.Sin(Mathf.Clamp01(t / 0.42f) * Mathf.PI) * Mathf.Exp(-2.5f * t);
                    _plaque.localScale = Vector3.one * (scale * (1 + punch * 0.3f * strength));
                    var white = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.12f) / 0.35f));
                    SetAlpha(_whiteFlash, white * (common ? 0.75f : 1f));
                    SetAlpha(_flash, white * (common ? 0.55f : 0.95f));
                    var settle = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / ImpactSettleSeconds));
                    _plaque.anchoredPosition = restingPosition + Vector2.right * (ChargeShakeAmplitude * scale * settle * strength);
                    var aura = Color.Lerp(Color.white, auraColor, Mathf.Clamp01(t / 0.35f));
                    const float auraHoldSeconds = 0.65f;
                    aura.a = (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - auraHoldSeconds) / (burstSeconds - auraHoldSeconds)))) * (common ? 0.66f : 1f);
                    _glow.color = aura;
                    _glow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1, 1.22f, Mathf.Clamp01(t / 1.1f));
                    if (legendary)
                    {
                        var haloAge = Mathf.Clamp01((t - 0.25f) / 1.7f);
                        _crystalHalo.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.85f, haloAge);
                        SetAlpha(_crystalHalo, Mathf.Sin(haloAge * Mathf.PI) * 0.7f);
                    }
                    _details.alpha = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.35f) / 0.3f));
                }
                else if (t < hideAt)
                {
                    _details.alpha = 1f;
                    SetAlpha(_flash, 0);
                    SetAlpha(_whiteFlash, 0);
                    SetAlpha(_glow, 0);
                    SetAlpha(_crystalHalo, 0);
                    _plaque.anchoredPosition = restingPosition;
                    _plaque.localScale = Vector3.one * scale;
                }
                else if (t < hideAt + PlaqueGrowSeconds)
                {
                    var progress = Mathf.SmoothStep(0, 1, (t - hideAt) / PlaqueGrowSeconds);
                    _plaque.localScale = Vector3.one * (scale * Mathf.Lerp(1, 1.12f, progress));
                    _group.alpha = Mathf.Lerp(1, 0.8f, progress);
                }
                else
                {
                    var progress = (t - hideAt - PlaqueGrowSeconds) / PlaqueShrinkSeconds;
                    _plaque.localScale = Vector3.one * (scale * 1.12f * (1 - progress * progress));
                    _group.alpha = 0.8f * (1 - progress);
                }
                for (var i = 0; i < activeParticles; i++)
                {
                    var age = t - _delays[i];
                    if (age < 0f || age >= _lifetimes[i])
                    {
                        SetAlpha(_particleImages[i], 0);
                        continue;
                    }
                    var orb = i < bubbleCount;
                    var delta = Time.unscaledDeltaTime;
                    var wave = age * (orb ? 1.5f + (i % 5) * 0.25f : 7f + i % 5) + _phases[i];
                    var drift = orb ? new Vector2(Mathf.Cos(wave) * 32f, Mathf.Sin(wave * 0.75f) * 22f) : Vector2.zero;
                    _particles[i].anchoredPosition += (_velocities[i] + drift) * delta;
                    _velocities[i] += Vector2.down * ((orb ? 12f : 190f) * delta);
                    _velocities[i] *= Mathf.Exp(-(orb ? 0.5f : 1.05f) * delta);
                    if (!orb) _particles[i].Rotate(0, 0, _spin[i] * delta);
                    var appear = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / (orb ? 0.35f : 0.08f)));
                    var fade = Mathf.SmoothStep(0, 1, Mathf.Clamp01((_lifetimes[i] - age) / (orb ? 2.6f : ParticleFadeSeconds)));
                    var pulse = orb ? 1f + 0.16f * Mathf.Sin(wave) : 0.95f + 0.24f * Mathf.Sin(wave * 1.5f);
                    var size = orb ? Mathf.Lerp(0.85f, 1.25f, age / _lifetimes[i]) : Mathf.Lerp(0.5f, 1.1f, fade);
                    _particles[i].localScale = Vector3.one * (size * pulse * appear);
                    var opacity = orb ? (i % 2 == 1 ? 0.58f : 0.84f) : 1f;
                    SetAlpha(_particleImages[i], appear * fade * opacity * Mathf.Min(1f, pulse));
                }
                yield return null;
            }
            _effects.gameObject.SetActive(false);
            _plaque.gameObject.SetActive(false);
            AchievementProgress.MarkPresented(achievement, profileId);
            _presenting = null;
            _animation = null;
        }

        private Sprite CreateFlashSprite()
        {
            const int width = 128, height = 28, radius = 5;
            _flashTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            _flashTexture.filterMode = FilterMode.Bilinear;
            _flashTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var corner = new Vector2(Mathf.Max(0, Mathf.Abs(x - (width - 1) * 0.5f) - (width * 0.5f - radius)),
                    Mathf.Max(0, Mathf.Abs(y - (height - 1) * 0.5f) - (height * 0.5f - radius)));
                var alpha = Mathf.Clamp01(radius - corner.magnitude);
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
            _flashTexture.SetPixels32(pixels);
            _flashTexture.Apply(false, true);
            return Sprite.Create(_flashTexture, new Rect(0, 0, width, height), Vector2.one * 0.5f);
        }

        private Sprite CreateSparkSprite()
        {
            const int size = 13;
            _sparkTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _sparkTexture.filterMode = FilterMode.Point;
            _sparkTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = Mathf.Abs(x - 6);
                var dy = Mathf.Abs(y - 6);
                if (dx == 0 || dy == 0 || dx + dy <= 4 || dx == 1 && dy <= 3 || dy == 1 && dx <= 3)
                    pixels[y * size + x] = Color.white;
            }
            _sparkTexture.SetPixels32(pixels);
            _sparkTexture.Apply(false, true);
            return Sprite.Create(_sparkTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f);
        }

        private void CreateOrbSprites()
        {
            const int size = 13;
            _orbTexture = new Texture2D(size * 2, size, TextureFormat.RGBA32, false);
            _orbTexture.filterMode = FilterMode.Point;
            _orbTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size * 2];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var distance = new Vector2(x - 6, y - 6).magnitude;
                if (distance > 6f) continue;
                pixels[y * size * 2 + x] = new Color32(255, 255, 255, 255);
                pixels[y * size * 2 + x + size] = new Color32(255, 255, 255, distance >= 4f ? (byte)255 : (byte)45);
            }
            _orbTexture.SetPixels32(pixels);
            _orbTexture.Apply(false, true);
            _orbSprite = Sprite.Create(_orbTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f);
            _ringSprite = Sprite.Create(_orbTexture, new Rect(size, 0, size, size), Vector2.one * 0.5f);
        }

        private Sprite CreateCrystalSprite()
        {
            const int width = 11, height = 17;
            _crystalTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            _crystalTexture.filterMode = FilterMode.Point;
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var dx = Mathf.Abs(x - 5);
                var dy = Mathf.Abs(y - 8);
                if (dx / 5f + dy / 8f > 1f) continue;
                var light = x < 5 ? 1f : x == 5 ? 0.9f : 0.56f;
                pixels[y * width + x] = new Color(light, light, light, 1f);
            }
            _crystalTexture.SetPixels32(pixels);
            _crystalTexture.Apply(false, true);
            return Sprite.Create(_crystalTexture, new Rect(0, 0, width, height), Vector2.one * 0.5f);
        }

        private static RectTransform Centered(Transform parent, string name, Vector2 size)
        {
            var rect = AdminUi.Rect(parent, name);
            rect.anchorMin = rect.anchorMax = Vector2.one * 0.5f;
            rect.sizeDelta = size;
            return rect;
        }

        private static void SetAlpha(Image image, float alpha)
        {
            var color = image.color;
            color.a = alpha;
            image.color = color;
        }

        private void OnDestroy()
        {
            if (_glowSprite != null) Destroy(_glowSprite);
            if (_glowTexture != null) Destroy(_glowTexture);
            if (_flashSprite != null) Destroy(_flashSprite);
            if (_flashTexture != null) Destroy(_flashTexture);
            if (_sparkSprite != null) Destroy(_sparkSprite);
            if (_sparkTexture != null) Destroy(_sparkTexture);
            if (_orbSprite != null) Destroy(_orbSprite);
            if (_ringSprite != null) Destroy(_ringSprite);
            if (_orbTexture != null) Destroy(_orbTexture);
            if (_crystalSprite != null) Destroy(_crystalSprite);
            if (_crystalTexture != null) Destroy(_crystalTexture);
        }
    }
}
