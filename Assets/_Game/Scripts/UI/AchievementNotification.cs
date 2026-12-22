using System.Collections;
using LoveChronicle.Identity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    internal sealed class AchievementNotification : MonoBehaviour
    {
        private const float EmptyHoldSeconds = 1f;
        private const float ChargeSeconds = 0.65f;
        private const float BurstSeconds = 2.8f;
        private const float ChargeShakeAmplitude = 7.392f;
        private const float ChargeShakeStartFrequency = 4f;
        private const float ChargeShakeEndFrequency = 12f;
        private const float ImpactSettleSeconds = 0.06f;
        private const float ParticleFadeSeconds = 1.15f;
        private const int ParticleCount = 84;
        private static readonly Color Gold = new Color32(255, 205, 91, 255);
        private static readonly Color Amber = new Color32(255, 163, 46, 255);
        private static readonly Color Cream = new Color32(255, 246, 202, 255);
        private RectTransform _safeArea, _plaque, _effects;
        private CanvasGroup _group, _details;
        private Image _glow, _flash, _whiteFlash;
        private TMP_Text _label, _mystery;
        private Texture2D _glowTexture, _flashTexture, _sparkTexture;
        private Sprite _glowSprite, _flashSprite, _sparkSprite;
        private Vector2 _size;
        private Coroutine _animation;
        private AchievementDefinition _presenting;
        private bool _checkPending = true;
        private bool _automatic;
        private readonly RectTransform[] _particles = new RectTransform[ParticleCount];
        private readonly Image[] _particleImages = new Image[ParticleCount];
        private readonly Vector2[] _velocities = new Vector2[ParticleCount];
        private readonly float[] _lifetimes = new float[ParticleCount];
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
            _glow = AdminUi.Image(Centered(_plaque, "Glow", new Vector2(_size.x * 1.65f, _size.y * 4.2f)), Gold, _glowSprite);
            var plaqueImage = AdminUi.Image(Centered(_plaque, "Plaque", _size), Color.white, plaqueSprite);
            plaqueImage.preserveAspect = true;
            _flash = AdminUi.Image(Centered(_plaque, "Flash", new Vector2(_size.x * 1.5f, _size.y * 3f)), Color.white, _glowSprite);

            var mysteryRect = Centered(_plaque, "Mystery", _size);
            _mystery = mysteryRect.gameObject.AddComponent<TextMeshProUGUI>();
            AchievementPlaqueLayout.ConfigureText(_mystery, font);
            _mystery.fontSize = 54;
            _mystery.fontSizeMax = 54;
            _mystery.text = "???";
            _mystery.color = new Color32(168, 115, 82, 255);

            var details = Centered(_plaque, "Details", _size);
            _details = details.gameObject.AddComponent<CanvasGroup>();
            _details.blocksRaycasts = false;
            var textRect = AdminUi.Rect(details, "Description");
            _label = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            AchievementPlaqueLayout.ConfigureText(_label, font);
            _label.color = new Color32(117, 86, 64, 255);

            _whiteFlash = AdminUi.Image(Centered(_plaque, "WhiteFlash", _size * 0.98f), Color.white, _flashSprite);

            _effects = Centered(_plaque, "Burst", Vector2.zero);
            for (var i = 0; i < ParticleCount; i++)
            {
                var particle = Centered(_effects, "Spark", new Vector2(12, 12));
                _particles[i] = particle;
                _particleImages[i] = AdminUi.Image(particle, Gold, i % 3 != 0 ? _sparkSprite : null);
            }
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
        }

        private IEnumerator Present(AchievementDefinition achievement, string profileId)
        {
            _presenting = achievement;
            _plaque.gameObject.SetActive(true);
            _plaque.localScale = Vector3.one;
            _effects.gameObject.SetActive(false);
            _group.alpha = 1;
            _details.alpha = 0;
            _mystery.gameObject.SetActive(true);
            SetAlpha(_glow, 0);
            SetAlpha(_flash, 0);
            SetAlpha(_whiteFlash, 0);
            _glow.color = new Color(1, 0.84f, 0.44f, 0);
            _glow.rectTransform.localScale = Vector3.one;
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

            var chargeCycles = (ChargeShakeStartFrequency + ChargeShakeEndFrequency) * ChargeSeconds * 0.5f;
            for (var t = 0f; t < ChargeSeconds; t += Time.unscaledDeltaTime)
            {
                var normalized = t / ChargeSeconds;
                var progress = Mathf.SmoothStep(0, 1, normalized);
                SetAlpha(_glow, progress * 0.8f);
                SetAlpha(_flash, progress * 0.65f);
                SetAlpha(_whiteFlash, progress * progress * 0.3f);
                _plaque.localScale = Vector3.one * (scale * Mathf.Lerp(1, 1.045f, progress));
                // Accelerate the oscillation and peak at the instant the charge bursts.
                var cycles = t * Mathf.Lerp(ChargeShakeStartFrequency, (ChargeShakeStartFrequency + ChargeShakeEndFrequency) * 0.5f, normalized);
                var shake = Mathf.Sin((cycles - chargeCycles + 0.25f) * (2f * Mathf.PI)) * ChargeShakeAmplitude * scale * progress;
                _plaque.anchoredPosition = restingPosition + Vector2.right * shake;
                yield return null;
            }

            // The white flash covers the plaque before the golden aura and text appear.
            _mystery.gameObject.SetActive(false);
            _label.text = achievement.Text;
            _effects.gameObject.SetActive(true);
            for (var i = 0; i < ParticleCount; i++)
            {
                var angle = Mathf.Lerp(-Mathf.PI * 1.08f, Mathf.PI * 0.08f, i / (float)(ParticleCount - 1)) + Random.Range(-0.18f, 0.18f);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                _velocities[i] = direction * Random.Range(390f, 980f) + Vector2.up * Random.Range(20f, 150f);
                _particles[i].anchoredPosition = new Vector2(Random.Range(-_size.x * 0.38f, _size.x * 0.38f), Random.Range(-30f, 30f)) + direction * 28;
                var size = Random.Range(9f, 28f);
                _particles[i].sizeDelta = i % 3 == 0 ? new Vector2(size * 0.55f, size * Random.Range(0.8f, 1.5f)) : Vector2.one * size;
                _particles[i].localRotation = Quaternion.Euler(0, 0, Random.Range(-30f, 30f));
                _particles[i].localScale = Vector3.one;
                _particleImages[i].color = i % 4 == 0 ? Cream : i % 4 == 1 ? Amber : Gold;
                _lifetimes[i] = Random.Range(1.7f, BurstSeconds);
                _spin[i] = Random.Range(-180f, 180f);
            }
            for (var t = 0f; t < BurstSeconds; t += Time.unscaledDeltaTime)
            {
                var punch = Mathf.Sin(Mathf.Clamp01(t / 0.42f) * Mathf.PI) * Mathf.Exp(-2.5f * t);
                _plaque.localScale = Vector3.one * (scale * (1 + punch * 0.3f));
                var white = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.12f) / 0.35f));
                SetAlpha(_whiteFlash, white);
                SetAlpha(_flash, white * 0.95f);
                var settle = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / ImpactSettleSeconds));
                _plaque.anchoredPosition = restingPosition + Vector2.right * (ChargeShakeAmplitude * scale * settle);
                var aura = Color.Lerp(Color.white, Gold, Mathf.Clamp01(t / 0.35f));
                const float auraHoldSeconds = 0.65f;
                aura.a = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - auraHoldSeconds) / (BurstSeconds - auraHoldSeconds)));
                _glow.color = aura;
                _glow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1, 1.22f, Mathf.Clamp01(t / 1.1f));
                _details.alpha = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.35f) / 0.3f));
                for (var i = 0; i < ParticleCount; i++)
                {
                    if (t >= _lifetimes[i])
                    {
                        SetAlpha(_particleImages[i], 0);
                        continue;
                    }
                    _particles[i].anchoredPosition += _velocities[i] * Time.unscaledDeltaTime;
                    _velocities[i] += Vector2.down * (330 * Time.unscaledDeltaTime);
                    _velocities[i] *= Mathf.Exp(-0.85f * Time.unscaledDeltaTime);
                    _particles[i].Rotate(0, 0, _spin[i] * Time.unscaledDeltaTime);
                    var fade = Mathf.SmoothStep(0, 1, Mathf.Clamp01((_lifetimes[i] - t) / ParticleFadeSeconds));
                    var twinkle = i % 3 == 0 ? 1f : 0.9f + 0.1f * Mathf.Sin(t * (8 + i % 5) + i);
                    _particles[i].localScale = Vector3.one * (Mathf.Lerp(0.4f, 1, fade) * twinkle);
                    SetAlpha(_particleImages[i], fade * twinkle);
                }
                yield return null;
            }
            _effects.gameObject.SetActive(false);
            _details.alpha = 1;
            SetAlpha(_flash, 0);
            SetAlpha(_whiteFlash, 0);
            SetAlpha(_glow, 0);
            _plaque.anchoredPosition = restingPosition;
            _plaque.localScale = Vector3.one * scale;
            yield return new WaitForSecondsRealtime(2.15f);

            for (var t = 0f; t < 0.28f; t += Time.unscaledDeltaTime)
            {
                var progress = Mathf.SmoothStep(0, 1, t / 0.28f);
                _plaque.localScale = Vector3.one * (scale * Mathf.Lerp(1, 1.12f, progress));
                _group.alpha = Mathf.Lerp(1, 0.8f, progress);
                yield return null;
            }
            for (var t = 0f; t < 0.24f; t += Time.unscaledDeltaTime)
            {
                var progress = t / 0.24f;
                _plaque.localScale = Vector3.one * (scale * 1.12f * (1 - progress * progress));
                _group.alpha = 0.8f * (1 - progress);
                yield return null;
            }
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
            const int size = 9;
            _sparkTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _sparkTexture.filterMode = FilterMode.Point;
            _sparkTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = Mathf.Abs(x - 4);
                var dy = Mathf.Abs(y - 4);
                if (dx == 0 || dy == 0 || dx + dy <= 2) pixels[y * size + x] = Color.white;
            }
            _sparkTexture.SetPixels32(pixels);
            _sparkTexture.Apply(false, true);
            return Sprite.Create(_sparkTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f);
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
        }
    }
}
