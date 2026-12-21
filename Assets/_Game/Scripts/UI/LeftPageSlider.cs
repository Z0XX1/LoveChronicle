using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LoveChronicle.UI
{
    [DisallowMultipleComponent]
    public sealed class LeftPageSlider : MonoBehaviour,
        IInitializePotentialDragHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler
    {
        [SerializeField] private RectTransform page;
        [SerializeField] private RectTransform mainPage;
        [SerializeField] private RectTransform handle;
        [SerializeField] private RectTransform handleVisual;
        [SerializeField, Range(0.15f, 0.75f)] private float manualPullFraction = 0.6f;
        [SerializeField, Range(0.2f, 0.8f)] private float openThreshold = 0.42f;
        [SerializeField] private float flickVelocity = 650f;
        [SerializeField] private float settleDuration = 0.34f;

        private RectTransform _viewport;
        private Canvas _canvas;
        private Coroutine _settleAnimation;
        private float _progress;
        private float _dragStartPointerX;
        private float _dragStartPageX;
        private float _lastPointerX;
        private float _lastPointerTime;
        private float _dragVelocity;
        private bool _dragging;
        private bool _dragStartedOpen;
        private Vector2 _mainPageRestAnchorMin;
        private Vector2 _mainPageRestAnchorMax;

        public bool IsOpen => _progress >= 0.999f;

        private void Awake()
        {
            if (page == null)
            {
                page = transform.parent as RectTransform;
            }

            if (handle == null)
            {
                handle = transform as RectTransform;
            }

            if (handleVisual == null && mainPage != null)
            {
                handleVisual = mainPage.Find("losyao") as RectTransform;
            }

            if (handleVisual == null && handle != null && handle.childCount > 0)
            {
                handleVisual = handle.GetChild(0) as RectTransform;
            }

            _viewport = page != null ? page.parent as RectTransform : null;
            _canvas = GetComponentInParent<Canvas>();
            if (mainPage != null)
            {
                _mainPageRestAnchorMin = mainPage.anchorMin;
                _mainPageRestAnchorMax = mainPage.anchorMax;
            }

            if (page != null)
            {
                page.sizeDelta = new Vector2(0f, page.sizeDelta.y);
                page.anchoredPosition = new Vector2(0f, page.anchoredPosition.y);
            }

            ApplyProgress(0f);
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            eventData.useDragThreshold = false;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (page == null || _viewport == null)
            {
                return;
            }

            StopSettleAnimation();
            _dragging = true;
            _dragStartedOpen = _progress > 0.5f;
            _dragVelocity = 0f;
            _dragStartPointerX = GetLocalPointerX(eventData, eventData.pressPosition);
            _dragStartPageX = GetPageWidth() * _progress;
            _lastPointerX = _dragStartPointerX;
            _lastPointerTime = Time.unscaledTime;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging || page == null)
            {
                return;
            }

            var pointerX = GetLocalPointerX(eventData, eventData.position);
            var pageWidth = GetPageWidth();
            var manualDistance = pageWidth * manualPullFraction;
            var minimumPageX = _dragStartedOpen ? pageWidth - manualDistance : 0f;
            var maximumPageX = _dragStartedOpen ? pageWidth : manualDistance;
            var pageX = Mathf.Clamp(
                _dragStartPageX + pointerX - _dragStartPointerX,
                minimumPageX,
                maximumPageX);
            ApplyProgress(pageWidth > 0f ? pageX / pageWidth : 0f);

            var now = Time.unscaledTime;
            var elapsed = Mathf.Max(0.001f, now - _lastPointerTime);
            var currentVelocity = (pointerX - _lastPointerX) / elapsed;
            _dragVelocity = Mathf.Lerp(_dragVelocity, currentVelocity, 0.45f);
            _lastPointerX = pointerX;
            _lastPointerTime = now;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging)
            {
                return;
            }

            _dragging = false;
            var shouldOpen = Mathf.Abs(_dragVelocity) >= flickVelocity
                ? _dragVelocity > 0f
                : _dragStartedOpen
                    ? _progress > 1f - openThreshold
                    : _progress >= openThreshold;
            SetOpen(shouldOpen);
        }

        public void SetOpen(bool open)
        {
            StopSettleAnimation();
            _settleAnimation = StartCoroutine(AnimateTo(open ? 1f : 0f));
        }

        public void Open()
        {
            SetOpen(true);
        }

        public void Close()
        {
            SetOpen(false);
        }

        private IEnumerator AnimateTo(float target)
        {
            var start = _progress;
            var distance = Mathf.Abs(target - start);
            if (distance <= 0.001f)
            {
                ApplyProgress(target);
                _settleAnimation = null;
                yield break;
            }

            var duration = Mathf.Max(0.08f, settleDuration * distance);
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var normalized = Mathf.Clamp01(elapsed / duration);
                var eased = 1f - Mathf.Pow(1f - normalized, 3f);
                ApplyProgress(Mathf.LerpUnclamped(start, target, eased));
                yield return null;
            }

            ApplyProgress(target);
            _settleAnimation = null;
        }

        private void ApplyProgress(float progress)
        {
            _progress = Mathf.Clamp01(progress);
            if (page == null)
            {
                return;
            }

            // Both pages are always one viewport wide. Moving their anchors keeps them
            // adjacent and responsive even while the screen or Canvas is resizing.
            page.anchorMin = new Vector2(_progress - 1f, page.anchorMin.y);
            page.anchorMax = new Vector2(_progress, page.anchorMax.y);
            if (mainPage != null)
            {
                var offset = Vector2.right * _progress;
                mainPage.anchorMin = _mainPageRestAnchorMin + offset;
                mainPage.anchorMax = _mainPageRestAnchorMax + offset;
            }

            if (handle != null)
            {
                var retreatProgress = Mathf.InverseLerp(manualPullFraction, 1f, _progress);
                handle.anchoredPosition = new Vector2(
                    -handle.rect.width * retreatProgress,
                    handle.anchoredPosition.y);
            }
        }

        private float GetPageWidth()
        {
            if (_viewport != null && _viewport.rect.width > 0f)
            {
                return _viewport.rect.width;
            }

            return page != null ? Mathf.Max(1f, page.rect.width) : 1f;
        }

        private float GetLocalPointerX(PointerEventData eventData, Vector2 position)
        {
            if (_viewport != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _viewport,
                    position,
                    eventData.pressEventCamera,
                    out var localPoint))
            {
                return localPoint.x;
            }

            var scaleFactor = _canvas != null ? Mathf.Max(0.001f, _canvas.scaleFactor) : 1f;
            return position.x / scaleFactor;
        }

        private void StopSettleAnimation()
        {
            if (_settleAnimation == null)
            {
                return;
            }

            StopCoroutine(_settleAnimation);
            _settleAnimation = null;
        }
    }
}
