using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    internal sealed class AdminUi
    {
        public static readonly Color Ink = new Color32(70, 47, 34, 255);
        public static readonly Color Paper = new Color32(241, 225, 202, 255);
        public static readonly Color CardColor = new Color32(255, 246, 229, 255);
        public static readonly Color Accent = new Color32(138, 90, 59, 255);
        public static readonly Color Muted = new Color32(125, 100, 79, 255);
        private static readonly Color FieldColor = new Color32(235, 215, 190, 255);
        private static readonly Color ButtonColor = new Color32(227, 200, 169, 255);
        private readonly TMP_FontAsset _font;
        private readonly Sprite _arrow;

        public AdminUi(TMP_FontAsset font, Sprite arrow = null)
        {
            _font = font != null ? font : TMP_Settings.defaultFontAsset;
            _arrow = arrow;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = 5;
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Stretch(RectTransform rect, float padding = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * padding;
            rect.offsetMax = -Vector2.one * padding;
        }

        public static void Height(RectTransform rect, float height, float width = -1)
        {
            var layout = rect.GetComponent<LayoutElement>() ?? rect.gameObject.AddComponent<LayoutElement>();
            layout.layoutPriority = 2;
            layout.minHeight = layout.preferredHeight = height;
            layout.flexibleHeight = 0;
            layout.minWidth = layout.preferredWidth = Mathf.Max(0, width);
            layout.flexibleWidth = width > 0 ? 0 : 1;
        }

        public static void Width(RectTransform rect, float width, float flexible = 0)
        {
            var layout = rect.GetComponent<LayoutElement>() ?? rect.gameObject.AddComponent<LayoutElement>();
            layout.layoutPriority = 2;
            layout.minWidth = layout.preferredWidth = width;
            layout.flexibleWidth = flexible;
        }

        public static Image Image(RectTransform rect, Color color, Sprite sprite = null)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        public TMP_Text Text(Transform parent, string value, float size = 34f, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var text = Rect(parent, "Text").gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _font;
            text.fontSize = size;
            text.color = Ink;
            text.text = value;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.richText = false;
            text.margin = Vector4.zero;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        public TMP_Text Label(Transform parent, string value, float size = 34, float height = 44)
        {
            var text = Text(parent, value, size);
            Height(text.rectTransform, height);
            text.alignment = TextAlignmentOptions.TopLeft;
            var layout = text.rectTransform.GetComponent<LayoutElement>();
            layout.preferredHeight = -1;
            layout.layoutPriority = 0;
            return text;
        }

        public TMP_Text SingleLine(Transform parent, string value, float size = 33, float height = 60, float width = -1,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var text = Text(parent, value, size, alignment);
            Height(text.rectTransform, height, width);
            FitLine(text, size);
            return text;
        }

        private static void FitLine(TMP_Text text, float size)
        {
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableAutoSizing = true;
            text.fontSizeMin = size * 0.82f;
            text.fontSizeMax = size;
        }

        public TMP_Text Heading(Transform parent, string value, float size = 39, float height = 52)
        {
            var text = SingleLine(parent, value, size, height);
            text.fontStyle = FontStyles.Bold;
            return text;
        }

        public RectTransform Column(Transform parent, string name, float padding = 12, float spacing = 8)
        {
            var rect = Rect(parent, name);
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset((int)padding, (int)padding, (int)padding, (int)padding);
            layout.spacing = spacing;
            layout.childControlHeight = layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            return rect;
        }

        public RectTransform Card(Transform parent, string name)
        {
            var rect = Column(parent, name, 20, 10);
            Image(rect, CardColor);
            return rect;
        }

        public RectTransform Row(Transform parent, float height = 64)
        {
            var rect = Rect(parent, "Row");
            Height(rect, height);
            var group = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = 10;
            group.childControlHeight = group.childControlWidth = true;
            group.childForceExpandHeight = true;
            group.childForceExpandWidth = false;
            group.childAlignment = TextAnchor.MiddleLeft;
            return rect;
        }

        public RectTransform Field(Transform parent, string caption, float labelWidth = 280, float height = 64)
        {
            var row = Row(parent, height);
            SingleLine(row, caption, 33, height, labelWidth);
            return row;
        }

        public Button Button(Transform parent, string caption, UnityAction action, float height = 64, bool primary = false, float width = -1)
        {
            var rect = Rect(parent, "Button");
            Height(rect, height, width);
            var image = Image(rect, primary ? Accent : ButtonColor);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
            var text = Text(rect, caption, 33, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, 6);
            text.color = primary ? CardColor : Ink;
            FitLine(text, 33);
            return button;
        }

        public static void SetPrimary(Button button, bool primary)
        {
            button.targetGraphic.color = primary ? Accent : ButtonColor;
            button.GetComponentInChildren<TMP_Text>().color = primary ? CardColor : Ink;
        }

        public TMP_InputField Input(Transform parent, string value, string placeholder, float height = 64, int limit = 500, bool multiline = false, bool password = false)
        {
            var rect = Rect(parent, "Input");
            Height(rect, height);
            rect.gameObject.SetActive(false);
            var image = Image(rect, FieldColor);
            image.raycastTarget = true;
            var viewport = Rect(rect, "Viewport");
            Stretch(viewport, 10);
            if (multiline) viewport.offsetMax = new Vector2(-40, -10);
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = Text(viewport, value, 34, multiline ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Left);
            Stretch(text.rectTransform);
            var hint = Text(viewport, placeholder, 34, text.alignment);
            Stretch(hint.rectTransform);
            hint.color = Muted;
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = image;
            input.textViewport = viewport;
            input.textComponent = text;
            input.placeholder = hint;
            input.lineType = multiline ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
            input.characterLimit = limit;
            input.richText = false;
            input.shouldHideMobileInput = false;
            input.onFocusSelectAll = false;
            if (password) input.contentType = TMP_InputField.ContentType.Password;
            if (multiline)
            {
                var scrollbar = CreateScrollbar(rect, "TextScrollbar", 10);
                scrollbar.direction = Scrollbar.Direction.TopToBottom;
                input.verticalScrollbar = scrollbar;
            }
            input.text = value ?? "";
            rect.gameObject.SetActive(true);
            return input;
        }

        public TMP_Dropdown Dropdown(Transform parent, IList<string> options, int selected, UnityAction<int> changed)
        {
            var rect = Rect(parent, "Dropdown");
            Height(rect, 64);
            var image = Image(rect, FieldColor);
            image.raycastTarget = true;
            var caption = Text(rect, "", 33);
            Stretch(caption.rectTransform, 10);
            caption.rectTransform.offsetMax = new Vector2(-46, -10);
            FitLine(caption, 33);
            var arrow = Rect(rect, "Arrow");
            arrow.anchorMin = arrow.anchorMax = new Vector2(1f, 0.5f);
            arrow.sizeDelta = new Vector2(24, 24);
            arrow.anchoredPosition = new Vector2(-25, 0);
            if (_arrow != null)
            {
                Image(arrow, Muted, _arrow).preserveAspect = true;
                arrow.localRotation = Quaternion.Euler(0, 0, 180);
            }
            else
            {
                var indicator = Text(arrow, "v", 26, TextAlignmentOptions.Center);
                Stretch(indicator.rectTransform);
            }
            var template = Rect(rect, "Template");
            template.anchorMin = new Vector2(0, 0);
            template.anchorMax = new Vector2(1, 0);
            template.pivot = new Vector2(0.5f, 1);
            template.sizeDelta = new Vector2(0, Mathf.Min(420, options.Count * 58));
            var background = Image(template, FieldColor);
            background.raycastTarget = true;
            var scroll = template.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55f;
            var viewport = Rect(template, "Viewport");
            Stretch(viewport);
            if (options.Count * 58 > 420) viewport.offsetMax = new Vector2(-30, 0);
            Image(viewport, Color.white).raycastTarget = true;
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var content = Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(0, 58);
            var item = Rect(content, "Item");
            item.anchorMin = new Vector2(0, 0);
            item.anchorMax = new Vector2(1, 1);
            item.sizeDelta = Vector2.zero;
            var itemImage = Image(item, CardColor);
            itemImage.raycastTarget = true;
            var toggle = item.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = itemImage;
            var marker = Rect(item, "Selection");
            marker.anchorMin = Vector2.zero;
            marker.anchorMax = new Vector2(0, 1);
            marker.pivot = new Vector2(0, 0.5f);
            marker.sizeDelta = new Vector2(5, 0);
            marker.anchoredPosition = Vector2.zero;
            toggle.graphic = Image(marker, Accent);
            var label = Text(item, "", 32);
            Stretch(label.rectTransform, 8);
            label.rectTransform.offsetMin = new Vector2(14, 8);
            FitLine(label, 32);
            scroll.viewport = viewport;
            scroll.content = content;
            if (options.Count * 58 > 420)
            {
                scroll.verticalScrollbar = CreateScrollbar(template, "OptionsScrollbar", 4);
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            }
            template.gameObject.SetActive(false);
            var dropdown = rect.gameObject.AddComponent<TMP_Dropdown>();
            dropdown.targetGraphic = image;
            dropdown.template = template;
            dropdown.captionText = caption;
            dropdown.itemText = label;
            dropdown.alphaFadeSpeed = 0.08f;
            dropdown.AddOptions(new List<string>(options));
            dropdown.SetValueWithoutNotify(Mathf.Clamp(selected, 0, options.Count - 1));
            dropdown.RefreshShownValue();
            dropdown.onValueChanged.AddListener(changed);
            return dropdown;
        }

        public RectTransform Scroll(Transform parent)
        {
            var root = Rect(parent, "Scroll");
            var element = root.gameObject.AddComponent<LayoutElement>();
            element.flexibleHeight = 1f;
            element.minHeight = element.preferredHeight = 0f;
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55f;
            var viewport = Rect(root, "Viewport");
            Stretch(viewport);
            viewport.offsetMax = new Vector2(-22, 0);
            Image(viewport, Color.clear).raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Column(viewport, "Content", 0, 12);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.verticalScrollbar = CreateScrollbar(root, "PageScrollbar", 2);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        private static Scrollbar CreateScrollbar(Transform parent, string name, float inset)
        {
            var scrollbarRect = Rect(parent, name);
            scrollbarRect.anchorMin = new Vector2(1, 0);
            scrollbarRect.anchorMax = Vector2.one;
            scrollbarRect.pivot = new Vector2(1, 0.5f);
            scrollbarRect.offsetMin = new Vector2(-inset - 18, inset);
            scrollbarRect.offsetMax = new Vector2(-inset, -inset);
            Image(scrollbarRect, FieldColor).raycastTarget = true;
            var slidingArea = Rect(scrollbarRect, "SlidingArea");
            Stretch(slidingArea, 2);
            var handle = Rect(slidingArea, "Handle");
            Stretch(handle);
            var thumb = Image(handle, Accent);
            thumb.raycastTarget = true;
            var scrollbar = scrollbarRect.gameObject.AddComponent<Scrollbar>();
            scrollbar.targetGraphic = thumb;
            scrollbar.handleRect = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            return scrollbar;
        }
    }
}
