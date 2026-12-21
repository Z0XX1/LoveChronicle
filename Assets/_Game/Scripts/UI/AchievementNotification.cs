using System.Collections;
using LoveChronicle.Identity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    internal sealed class AchievementNotification : MonoBehaviour
    {
        private const float EmptyHoldSeconds = 2f;
        private const int ParticleCount = 36;
        private static readonly Color Gold = new Color32(255, 205, 91, 255);
        private static readonly Color Cream = new Color32(255, 246, 202, 255);
        private RectTransform _safeArea, _plaque, _effects;
        private CanvasGroup _group, _details;
        private Image _glow, _flash;
        private TMP_Text _label;
        private Texture2D _glowTexture;
        private Sprite _glowSprite;
        private Vector2 _size;
        private Coroutine _animation;
        private bool _checkPending = true;
        private readonly RectTransform[] _particles = new RectTransform[ParticleCount];
        private readonly Image[] _particleImages = new Image[ParticleCount];
        private readonly Vector2[] _velocities = new Vector2[ParticleCount];

        public void Configure(Sprite plaqueSprite, Sprite icon, TMP_FontAsset font)
        {
            if (plaqueSprite == null) return;
            _safeArea = AdminUi.Rect(transform, "SafeArea");
            AdminUi.Stretch(_safeArea);
            _safeArea.gameObject.AddComponent<SafeAreaFitter>();
            _plaque = AdminUi.Rect(_safeArea, "UnlockPlaque");
            _plaque.anchorMin = _plaque.anchorMax = new Vector2(0.5f, 1);
            _size = plaqueSprite.rect.size * 7f;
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
                var alpha = Mathf.Pow(Mathf.Clamp01(1 - distance), 2f);
                pixels[y * 64 + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
            _glowTexture.SetPixels32(pixels);
            _glowTexture.Apply(false, true);
            _glowSprite = Sprite.Create(_glowTexture, new Rect(0, 0, 64, 64), Vector2.one * 0.5f);
            _glow = AdminUi.Image(Centered(_plaque, "Glow", new Vector2(_size.x * 1.5f, _size.y * 3.4f)), Gold, _glowSprite);
            var plaqueImage = AdminUi.Image(Centered(_plaque, "Plaque", _size), Color.white, plaqueSprite);
            plaqueImage.preserveAspect = true;
            _flash = AdminUi.Image(Centered(_plaque, "Flash", _size * 1.2f), Cream, _glowSprite);

            var details = Centered(_plaque, "Details", _size);
            _details = details.gameObject.AddComponent<CanvasGroup>();
            _details.blocksRaycasts = false;
            var iconRect = AdminUi.Rect(details, "Icon");
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.115f, 0.5f);
            iconRect.sizeDelta = new Vector2(100, 100);
            AdminUi.Image(iconRect, Color.white, icon).preserveAspect = true;
            var textRect = AdminUi.Rect(details, "Description");
            textRect.anchorMin = new Vector2(0.22f, 0.13f);
            textRect.anchorMax = new Vector2(0.95f, 0.87f);
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            _label = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            _label.font = font;
            _label.color = new Color32(117, 86, 64, 255);
            _label.fontSize = 43;
            _label.enableAutoSizing = true;
            _label.fontSizeMin = 30;
            _label.fontSizeMax = 43;
            _label.alignment = TextAlignmentOptions.Center;
            _label.raycastTarget = false;

            _effects = Centered(_plaque, "Burst", Vector2.zero);
            for (var i = 0; i < ParticleCount; i++)
            {
                var particle = Centered(_effects, "Spark", new Vector2(12, 12));
                _particles[i] = particle;
                _particleImages[i] = AdminUi.Image(particle, Gold);
            }
            _plaque.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_checkPending || _plaque == null || _animation != null || SceneTransition.IsRunning) return;
            var achievement = AchievementProgress.NextNotification();
            if (achievement != null) _animation = StartCoroutine(Present(achievement, DeviceIdentity.ProfileId));
            else _checkPending = false;
        }

        private void OnEnable() => AchievementProgress.Changed += CheckForNotifications;

        private void OnDisable() => AchievementProgress.Changed -= CheckForNotifications;

        private void CheckForNotifications() => _checkPending = true;

        private IEnumerator Present(AchievementDefinition achievement, string profileId)
        {
            _plaque.gameObject.SetActive(true);
            _plaque.localScale = Vector3.one;
            _effects.gameObject.SetActive(false);
            _group.alpha = 1;
            _details.alpha = 0;
            SetAlpha(_glow, 0);
            SetAlpha(_flash, 0);
            var scale = Mathf.Min(1f, _safeArea.rect.width / (_size.x + 48));
            _plaque.localScale = Vector3.one * scale;
            var visibleY = -_size.y * scale * 0.5f - 22;
            var topInset = ((RectTransform)transform).rect.height * (1 - _safeArea.anchorMax.y);
            var hiddenY = _size.y * scale * 0.5f + topInset + 24;
            _plaque.anchoredPosition = new Vector2(0, hiddenY);
            for (var t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                var progress = 1 - Mathf.Pow(1 - t / 0.4f, 3);
                _plaque.anchoredPosition = new Vector2(0, Mathf.Lerp(hiddenY, visibleY, progress));
                yield return null;
            }
            _plaque.anchoredPosition = new Vector2(0, visibleY);
            yield return new WaitForSecondsRealtime(EmptyHoldSeconds);

            for (var t = 0f; t < 0.65f; t += Time.unscaledDeltaTime)
            {
                var progress = Mathf.SmoothStep(0, 1, t / 0.65f);
                SetAlpha(_glow, progress * 0.95f);
                SetAlpha(_flash, progress * 0.55f);
                _plaque.localScale = Vector3.one * (scale * Mathf.Lerp(1, 1.055f, progress));
                yield return null;
            }

            // A short gold flash and radial burst precede the reveal of the earned achievement.
            _label.text = achievement.Text;
            _effects.gameObject.SetActive(true);
            for (var i = 0; i < ParticleCount; i++)
            {
                var angle = i * Mathf.PI * 2 / ParticleCount + Random.Range(-0.1f, 0.1f);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                _velocities[i] = direction * Random.Range(310f, 720f);
                _particles[i].anchoredPosition = direction * 45;
                var size = Random.Range(7f, 24f);
                _particles[i].sizeDelta = new Vector2(size, size * Random.Range(0.65f, 1.7f));
                _particles[i].localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 180f));
                _particleImages[i].color = i % 3 == 0 ? Cream : Gold;
            }
            for (var t = 0f; t < 1.05f; t += Time.unscaledDeltaTime)
            {
                var punch = Mathf.Sin(Mathf.Clamp01(t / 0.34f) * Mathf.PI) * Mathf.Exp(-3 * t);
                _plaque.localScale = Vector3.one * (scale * (1 + punch * 0.22f));
                SetAlpha(_flash, Mathf.Clamp01(1 - t / 0.22f));
                SetAlpha(_glow, Mathf.Clamp01(1 - t / 1.05f));
                _details.alpha = Mathf.Clamp01((t - 0.16f) / 0.18f);
                for (var i = 0; i < ParticleCount; i++)
                {
                    _particles[i].anchoredPosition += _velocities[i] * Time.unscaledDeltaTime;
                    _velocities[i] += Vector2.down * (350 * Time.unscaledDeltaTime);
                    _velocities[i] *= Mathf.Exp(-2.2f * Time.unscaledDeltaTime);
                    SetAlpha(_particleImages[i], Mathf.Clamp01((1.05f - t) / 0.55f));
                }
                yield return null;
            }
            _effects.gameObject.SetActive(false);
            _details.alpha = 1;
            SetAlpha(_flash, 0);
            SetAlpha(_glow, 0);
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
            _animation = null;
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
        }
    }
}
