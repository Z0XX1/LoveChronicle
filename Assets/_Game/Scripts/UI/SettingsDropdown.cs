using TMPro;
using UnityEngine;

namespace LoveChronicle.UI
{
    public sealed class SettingsDropdown : TMP_Dropdown
    {
        private const float AnimationSeconds = 0.22f;

        private RectTransform _arrow;
        private RectTransform _list;
        private RectTransform _reveal;
        private CanvasGroup _listGroup;
        private float _listHeight;
        private float _listProgress;
        private float _closedAngle;
        private float _turnProgress;
        private bool _expanded;

        public void ConfigureArrow(RectTransform arrow, float closedAngle)
        {
            _arrow = arrow;
            _closedAngle = closedAngle;
            alphaFadeSpeed = AnimationSeconds;
            ApplyArrowRotation();
        }

        protected override GameObject CreateDropdownList(GameObject template)
        {
            var list = base.CreateDropdownList(template);
            _list = (RectTransform)list.transform;
            return list;
        }

        protected override GameObject CreateBlocker(Canvas rootCanvas)
        {
            var blocker = base.CreateBlocker(rootCanvas);
            // TMP has finished sizing and positioning the popup before it creates its blocker.
            _listHeight = _list.rect.height;
            _listGroup = _list.GetComponent<CanvasGroup>();
            _listGroup.alpha = 1f;
            _reveal = (RectTransform)_list.Find("Reveal");
            var body = (RectTransform)_reveal.Find("Body");
            body.anchorMin = Vector2.up;
            body.anchorMax = Vector2.one;
            body.pivot = new Vector2(0.5f, 1f);
            body.anchoredPosition = Vector2.zero;
            body.sizeDelta = new Vector2(0f, _listHeight);
            _reveal.anchorMin = Vector2.up;
            _reveal.anchorMax = Vector2.one;
            _reveal.pivot = new Vector2(0.5f, 1f);
            _reveal.anchoredPosition = Vector2.zero;
            _listProgress = 0f;
            _expanded = true;
            ApplyListHeight();
            return blocker;
        }

        protected override void DestroyBlocker(GameObject blocker)
        {
            _expanded = false;
            if (_list != null)
            {
                _listGroup.interactable = false;
            }
            base.DestroyBlocker(blocker);
        }

        protected override void DestroyDropdownList(GameObject dropdownList)
        {
            if (_list != null && _list.gameObject == dropdownList)
            {
                _list = null;
                _reveal = null;
                _listGroup = null;
            }
            base.DestroyDropdownList(dropdownList);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _expanded = false;
            _turnProgress = 0f;
            _listProgress = 0f;
            ApplyArrowRotation();
        }

        private void LateUpdate()
        {
            if (_arrow == null || captionText == null)
            {
                return;
            }

            var target = _expanded ? 1f : 0f;
            if (_turnProgress != target)
            {
                _turnProgress = Mathf.MoveTowards(_turnProgress, target, Time.unscaledDeltaTime / AnimationSeconds);
                ApplyArrowRotation();
            }

            if (_list != null && _reveal != null)
            {
                // TMP's fade duration still controls when it disposes of the popup; keep the artwork opaque.
                _listGroup.alpha = 1f;
                if (_listProgress != target)
                {
                    _listProgress = Mathf.MoveTowards(_listProgress, target, Time.unscaledDeltaTime / AnimationSeconds);
                    ApplyListHeight();
                }
            }
        }

        private void ApplyListHeight()
        {
            var height = _listHeight * Mathf.SmoothStep(0f, 1f, _listProgress);
            _reveal.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        private void ApplyArrowRotation()
        {
            if (_arrow != null)
            {
                var angle = _closedAngle - 180f * Mathf.SmoothStep(0f, 1f, _turnProgress);
                _arrow.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

    }
}
