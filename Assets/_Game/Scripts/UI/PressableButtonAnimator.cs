using System;
using System.Collections;
using LoveChronicle.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    [DisallowMultipleComponent]
    public sealed class PressableButtonAnimator : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerExitHandler,
        ICancelHandler
    {
        [SerializeField, Range(0.75f, 1f)] private float pressedScale = 0.9f;
        [SerializeField] private float pressSeconds = 0.06f;
        [SerializeField] private float releaseSeconds = 0.12f;
        [SerializeField] private bool playClickSound = true;

        private RectTransform _rectTransform;
        private Button _button;
        private Vector3 _restScale;
        private Coroutine _scaleAnimation;

        public event Action<PressableButtonAnimator> Pressed;

        private void Awake()
        {
            _rectTransform = transform as RectTransform;
            _button = GetComponent<Button>();
            _restScale = _rectTransform != null ? _rectTransform.localScale : transform.localScale;
        }

        private void OnDisable()
        {
            if (_scaleAnimation != null)
            {
                StopCoroutine(_scaleAnimation);
                _scaleAnimation = null;
            }

            SetScale(_restScale);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_button == null || _button.IsInteractable())
            {
                if (eventData.button == PointerEventData.InputButton.Left)
                {
                    if (playClickSound) GameAudioController.Play(GameSound.Button);
                    Pressed?.Invoke(this);
                }
                AnimateScale(_restScale * pressedScale, pressSeconds);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            AnimateScale(_restScale, releaseSeconds);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            AnimateScale(_restScale, releaseSeconds);
        }

        public void OnCancel(BaseEventData eventData)
        {
            AnimateScale(_restScale, releaseSeconds);
        }

        private void AnimateScale(Vector3 targetScale, float duration)
        {
            if (!isActiveAndEnabled)
            {
                SetScale(targetScale);
                return;
            }

            if (_scaleAnimation != null)
            {
                StopCoroutine(_scaleAnimation);
            }

            _scaleAnimation = StartCoroutine(ScaleTo(targetScale, Mathf.Max(0.01f, duration)));
        }

        private IEnumerator ScaleTo(Vector3 targetScale, float duration)
        {
            var startScale = _rectTransform != null ? _rectTransform.localScale : transform.localScale;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                SetScale(Vector3.LerpUnclamped(startScale, targetScale, progress));
                yield return null;
            }

            SetScale(targetScale);
            _scaleAnimation = null;
        }

        private void SetScale(Vector3 scale)
        {
            if (_rectTransform != null)
            {
                _rectTransform.localScale = scale;
            }
            else
            {
                transform.localScale = scale;
            }
        }
    }
}
