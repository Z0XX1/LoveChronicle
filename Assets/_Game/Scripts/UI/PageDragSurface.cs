using UnityEngine;
using UnityEngine.EventSystems;

namespace LoveChronicle.UI
{
    [DisallowMultipleComponent]
    public sealed class PageDragSurface : MonoBehaviour,
        IInitializePotentialDragHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler
    {
        [SerializeField] private LeftPageSlider slider;
        [SerializeField, Range(0f, 1f)] private float minimumStartXNormalized = 0.65f;

        private RectTransform _rectTransform;
        private RectTransform _inputArea;
        private bool _isForwardingDrag;

        public bool IsOpen => slider != null && slider.IsOpen;
        public bool NavigationBlocked { get; set; }

        private void Awake()
        {
            _rectTransform = transform as RectTransform;
            _inputArea = _rectTransform != null
                ? _rectTransform.parent as RectTransform
                : null;
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            _isForwardingDrag = false;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            var movement = eventData.position - eventData.pressPosition;
            _isForwardingDrag = movement.x < 0f && Mathf.Abs(movement.x) > Mathf.Abs(movement.y) && CanStartDrag(eventData);
            if (_isForwardingDrag)
            {
                slider.OnBeginDrag(eventData);
                eventData.eligibleForClick = false;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_isForwardingDrag)
            {
                slider?.OnDrag(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_isForwardingDrag)
            {
                slider?.OnEndDrag(eventData);
                _isForwardingDrag = false;
            }
        }

        public bool CanStartDrag(PointerEventData eventData)
        {
            if (NavigationBlocked || slider == null || _rectTransform == null || _inputArea == null)
            {
                return false;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _inputArea,
                    eventData.pressPosition,
                    eventData.pressEventCamera,
                    out var localPoint))
            {
                return false;
            }

            var normalizedX = Mathf.InverseLerp(
                _inputArea.rect.xMin,
                _inputArea.rect.xMax,
                localPoint.x);
            return normalizedX >= minimumStartXNormalized;
        }
    }
}
