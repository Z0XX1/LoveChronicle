using LoveChronicle.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LoveChronicle.Diary
{
    public sealed class DiaryInputField : TMP_InputField
    {
        public const float IdleScrollbarSize = 0.22f;

        private PageDragSurface _pageSurface;
        private bool _scrolling;
        private bool _turningPage;
        private bool _dragOccurred;
        private Scrollbar _entryScrollbar;
        private RectTransform _caretTransform;

        public void ConfigureScrollbar(Scrollbar scrollbar)
        {
            if (_entryScrollbar != null)
            {
                _entryScrollbar.onValueChanged.RemoveListener(ScrollTo);
            }

            _entryScrollbar = scrollbar;
            if (_entryScrollbar != null && isActiveAndEnabled)
            {
                _entryScrollbar.onValueChanged.AddListener(ScrollTo);
            }
        }

        public void ConfigureGestures(PageDragSurface pageSurface) => _pageSurface = pageSurface;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (textComponent != null && textComponent.transform.parent != null)
            {
                var caret = textComponent.transform.parent.GetComponentInChildren<TMP_SelectionCaret>(true);
                _caretTransform = caret != null ? caret.rectTransform : null;
            }
            if (_entryScrollbar != null)
            {
                _entryScrollbar.onValueChanged.AddListener(ScrollTo);
            }
        }

        protected override void OnDisable()
        {
            if (_entryScrollbar != null)
            {
                _entryScrollbar.onValueChanged.RemoveListener(ScrollTo);
            }
            base.OnDisable();
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            _scrolling = false;
            _turningPage = false;
            _dragOccurred = false;
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            if (readOnly || _dragOccurred || _scrolling || _turningPage)
            {
                return;
            }

            base.OnPointerDown(eventData);
            base.OnPointerUp(eventData);
            base.OnPointerClick(eventData);
        }

        public override void OnSubmit(BaseEventData eventData)
        {
            if (!readOnly)
            {
                base.OnSubmit(eventData);
            }
        }

        public override void OnBeginDrag(PointerEventData eventData)
        {
            _dragOccurred = true;
            eventData.eligibleForClick = false;
            ClearSelectionForScroll();
            var movement = eventData.position - eventData.pressPosition;
            _turningPage = Mathf.Abs(movement.x) > Mathf.Abs(movement.y) && movement.x < 0f &&
                           _pageSurface != null && _pageSurface.CanStartDrag(eventData);
            _scrolling = !_turningPage;
            if (_turningPage)
            {
                DeactivateInputField(true);
                _pageSurface.OnBeginDrag(eventData);
            }
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (_turningPage)
            {
                _pageSurface.OnDrag(eventData);
                return;
            }

            if (!_scrolling || _entryScrollbar == null)
            {
                return;
            }

            var scrollableHeight = textComponent.preferredHeight - textViewport.rect.height;
            if (scrollableHeight <= 0f)
            {
                return;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(textViewport, eventData.position, eventData.pressEventCamera, out var current) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(textViewport, eventData.position - eventData.delta, eventData.pressEventCamera, out var previous))
            {
                _entryScrollbar.value = Mathf.Clamp01(_entryScrollbar.value + (current.y - previous.y) / scrollableHeight);
            }
        }

        public override void OnEndDrag(PointerEventData eventData)
        {
            if (_turningPage)
            {
                _pageSurface.OnEndDrag(eventData);
            }

            _turningPage = false;
            _scrolling = false;
        }

        public override void OnScroll(PointerEventData eventData)
        {
            ClearSelectionForScroll();
            if (_entryScrollbar != null && _entryScrollbar.interactable)
            {
                var lines = Mathf.Max(1, textComponent.textInfo.lineCount);
                _entryScrollbar.value = Mathf.Clamp01(_entryScrollbar.value - eventData.scrollDelta.y * scrollSensitivity / lines);
            }
        }

        private void ClearSelectionForScroll()
        {
            if (selectionStringAnchorPosition != selectionStringFocusPosition)
            {
                stringPosition = selectionStringFocusPosition;
                ForceLabelUpdate();
            }
        }

        public void ResetScroll()
        {
            stringPosition = 0;
            textComponent.rectTransform.anchoredPosition = Vector2.zero;
            ForceLabelUpdate();
            if (_entryScrollbar != null)
            {
                _entryScrollbar.SetValueWithoutNotify(0f);
            }
            textComponent.rectTransform.anchoredPosition = Vector2.zero;
        }

        public void ScrollTo(float value)
        {
            if (textComponent == null || textViewport == null)
            {
                return;
            }

            var height = Mathf.Max(0f, textComponent.preferredHeight - textViewport.rect.height);
            var rect = textComponent.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, height * Mathf.Clamp01(value));
            SynchronizeCaretPosition();
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (_entryScrollbar == null || textComponent == null || textViewport == null)
            {
                return;
            }

            var viewportHeight = textViewport.rect.height;
            var textHeight = textComponent.preferredHeight;
            bool hasOverflow = textHeight > viewportHeight + 1f;
            // TMP's built-in scrollbar updates synchronously in its text-rebuilt callback.
            // Keep this scrollbar in LateUpdate so no UI rects change inside a graphic rebuild.
            _entryScrollbar.interactable = hasOverflow;
            _entryScrollbar.size = hasOverflow ? Mathf.Clamp(viewportHeight / textHeight, 0.055f, 1f) : IdleScrollbarSize;
            if (!hasOverflow)
            {
                _entryScrollbar.SetValueWithoutNotify(0f);
                textComponent.rectTransform.anchoredPosition = Vector2.zero;
            }
            else
            {
                var rect = textComponent.rectTransform;
                var overflow = textHeight - viewportHeight;
                var position = Mathf.Clamp(rect.anchoredPosition.y, 0f, overflow);
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, position);
                _entryScrollbar.SetValueWithoutNotify(position / overflow);
            }
            SynchronizeCaretPosition();
        }

        private void SynchronizeCaretPosition()
        {
            if (_caretTransform != null && _caretTransform.anchoredPosition != textComponent.rectTransform.anchoredPosition)
            {
                _caretTransform.anchoredPosition = textComponent.rectTransform.anchoredPosition;
                if (!CanvasUpdateRegistry.IsRebuildingGraphics())
                {
                    CanvasUpdateRegistry.RegisterCanvasElementForGraphicRebuild(this);
                }
            }
        }
    }
}
