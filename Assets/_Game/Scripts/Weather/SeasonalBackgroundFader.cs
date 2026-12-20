using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.Weather
{
    internal sealed class SeasonalBackgroundFader
    {
        private readonly Image _background;
        private readonly Image _incoming;
        private float _elapsed;
        private float _duration;
        private bool _fading;

        public Image VisibleBackground => _fading && _incoming.color.a >= 0.5f ? _incoming : _background;
        public Image FadingBackground => !_fading ? null : VisibleBackground == _background ? _incoming : _background;

        public SeasonalBackgroundFader(Image background)
        {
            _background = background;
            var obj = new GameObject("SeasonBackgroundTransition", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            obj.layer = background.gameObject.layer;
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(background.transform.parent, false);
            rect.SetSiblingIndex(background.transform.GetSiblingIndex() + 1);
            rect.pivot = background.rectTransform.pivot;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _incoming = obj.GetComponent<Image>();
            _incoming.raycastTarget = false;
            _incoming.maskable = false;
            _incoming.preserveAspect = background.preserveAspect;
            _incoming.type = background.type;
            var fitter = obj.GetComponent<AspectRatioFitter>();
            var sourceFitter = background.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = sourceFitter != null ? sourceFitter.aspectMode : AspectRatioFitter.AspectMode.EnvelopeParent;
            _incoming.enabled = false;
        }

        public void SetBackground(Sprite sprite, float duration)
        {
            if (sprite == null || (_fading && _incoming.sprite == sprite))
            {
                return;
            }

            if (_fading)
            {
                // Reversing an unfinished transition preserves the current blend.
                if (sprite == _background.sprite && duration > 0f)
                {
                    var previous = _background.sprite;
                    SetSprite(_background, _incoming.sprite);
                    SetSprite(_incoming, previous);
                    var progress = 1f - Mathf.Clamp01(_elapsed / _duration);
                    _duration = duration;
                    _elapsed = progress * duration;
                    SetIncomingAlpha(Mathf.SmoothStep(0f, 1f, progress));
                    return;
                }

                if (_incoming.color.a >= 0.5f)
                {
                    SetSprite(_background, _incoming.sprite);
                }
                _fading = false;
                _incoming.enabled = false;
            }

            if (_background.sprite == sprite)
            {
                return;
            }

            if (duration <= 0f || _background.sprite == null)
            {
                SetSprite(_background, sprite);
                return;
            }

            SetSprite(_incoming, sprite);
            _duration = duration;
            _elapsed = 0f;
            _fading = true;
            SetIncomingAlpha(0f);
            _incoming.enabled = true;
        }

        public void Advance(float deltaTime)
        {
            if (!_fading)
            {
                return;
            }

            _elapsed += deltaTime;
            SetIncomingAlpha(Mathf.SmoothStep(0f, 1f, _elapsed / _duration));
            if (_elapsed >= _duration)
            {
                SetSprite(_background, _incoming.sprite);
                _incoming.enabled = false;
                _fading = false;
            }
        }

        private void SetIncomingAlpha(float alpha)
        {
            var color = _background.color;
            color.a *= alpha;
            _incoming.color = color;
        }

        private static void SetSprite(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            var fitter = image.GetComponent<AspectRatioFitter>();
            if (fitter != null && sprite.rect.height > 0f)
            {
                fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
            }
        }
    }
}
