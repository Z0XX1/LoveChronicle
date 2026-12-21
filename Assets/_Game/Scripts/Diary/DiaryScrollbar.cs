using LoveChronicle.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LoveChronicle.Diary
{
    public sealed class DiaryScrollbar : Scrollbar, IEndDragHandler
    {
        private PageDragSurface _pageSurface;
        private bool _turningPage;
        private bool _dragged;
        private bool _verticalDrag;

        public void ConfigureGestures(PageDragSurface pageSurface) => _pageSurface = pageSurface;

        public override void OnInitializePotentialDrag(PointerEventData eventData)
        {
            base.OnInitializePotentialDrag(eventData);
            // Wait for enough movement to distinguish scrolling from a page swipe.
            eventData.useDragThreshold = true;
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            _turningPage = false;
            _verticalDrag = false;
            _dragged = false;
            // Defer scrollbar track movement until we know which gesture the player intends.
        }

        public override void OnBeginDrag(PointerEventData eventData)
        {
            _dragged = true;
            eventData.eligibleForClick = false;
            var movement = eventData.position - eventData.pressPosition;
            _turningPage = movement.x < 0f && Mathf.Abs(movement.x) > Mathf.Abs(movement.y) &&
                           _pageSurface != null && _pageSurface.CanStartDrag(eventData);
            if (_turningPage)
            {
                _pageSurface.OnBeginDrag(eventData);
                return;
            }

            _verticalDrag = Mathf.Abs(movement.y) >= Mathf.Abs(movement.x);
            if (_verticalDrag)
            {
                base.OnBeginDrag(eventData);
            }
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (_turningPage)
            {
                _pageSurface.OnDrag(eventData);
            }
            else if (_verticalDrag)
            {
                base.OnDrag(eventData);
            }
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            if (!_dragged && eventData.button == PointerEventData.InputButton.Left && IsInteractable() &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, eventData.position, eventData.pressEventCamera))
            {
                // Preserve taps on the track without moving it at the beginning of a swipe.
                base.OnBeginDrag(eventData);
                base.OnDrag(eventData);
            }

            base.OnPointerUp(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_turningPage)
            {
                _pageSurface.OnEndDrag(eventData);
            }

            _turningPage = false;
            _verticalDrag = false;
        }
    }
}
