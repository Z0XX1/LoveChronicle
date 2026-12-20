using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.Weather
{
    internal sealed class WeatherDebugMenu
    {
        private static readonly Color Paper = new Color32(248, 225, 188, 255);
        private static readonly Color Ink = new Color32(91, 61, 43, 255);
        private static readonly Color ButtonPaper = new Color32(231, 195, 148, 255);
        private static readonly Color SelectedPaper = new Color32(178, 122, 74, 255);

        private readonly WeatherController _controller;
        private readonly TMP_FontAsset _font;
        private readonly RectTransform _root;
        private readonly RectTransform _menu;
        private readonly TMP_Text _status;
        private readonly Dictionary<WeatherKind, Image> _buttons = new Dictionary<WeatherKind, Image>();
        private readonly Dictionary<WeatherSeasonMode, Image> _seasonButtons = new Dictionary<WeatherSeasonMode, Image>();
        private readonly Image _autoButton;

        public WeatherDebugMenu(WeatherController controller, RectTransform parent, TMP_FontAsset font)
        {
            _controller = controller;
            _font = font != null ? font : TMP_Settings.defaultFontAsset;
            _root = CreateRect("WeatherDebug", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var bottomRight = new Vector2(1f, 0f);
            var toggle = CreateRect("DEBUG", _root, bottomRight, bottomRight,
                new Vector2(-22f, 82f), new Vector2(170f, 100f), bottomRight);
            CreateButton(toggle, "DEBUG", () => SetOpen(!_menu.gameObject.activeSelf), 30f);

            _menu = CreateRect("WeatherMenu", _root, bottomRight, bottomRight,
                new Vector2(-22f, 198f), new Vector2(740f, 1410f), bottomRight);
            var border = _menu.gameObject.AddComponent<Image>();
            border.color = Ink;
            var panel = CreateRect("Panel", _menu, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -12f));
            panel.gameObject.AddComponent<Image>().color = Paper;

            var header = CreateRect("Header", panel, new Vector2(0.045f, 0.89f), new Vector2(0.77f, 0.985f), Vector2.zero, Vector2.zero);
            CreateText(header, "ПОГОДА | ЧЕЛЯБИНСК", 34f);
            var close = CreateRect("Close", panel, new Vector2(0.81f, 0.9f), new Vector2(0.965f, 0.98f), Vector2.zero, Vector2.zero);
            CreateButton(close, "X", () => SetOpen(false), 34f);

            var status = CreateRect("Status", panel, new Vector2(0.04f, 0.775f), new Vector2(0.96f, 0.885f), Vector2.zero, Vector2.zero);
            _status = CreateText(status, string.Empty, 29f);

            var auto = CreateRect("Automatic", panel, new Vector2(0.045f, 0.665f), new Vector2(0.955f, 0.765f), Vector2.zero, Vector2.zero);
            _autoButton = CreateButton(auto, "АВТО (Open-Meteo)", controller.UseAutomaticWeather, 34f);

            var kinds = (WeatherKind[])Enum.GetValues(typeof(WeatherKind));
            for (var i = 0; i < kinds.Length; i++)
            {
                var kind = kinds[i];
                var column = i % 2;
                var row = i / 2;
                var minX = 0.045f + 0.465f * column;
                var maxY = 0.645f - 0.084f * row;
                var option = CreateRect(kind.ToString(), panel, new Vector2(minX, maxY - 0.074f),
                    new Vector2(minX + 0.445f, maxY), Vector2.zero, Vector2.zero);
                _buttons.Add(kind, CreateButton(option, WeatherConditions.GetLabel(kind),
                    () => controller.SetManualWeather(kind), 33f));
            }

            var modes = new[] { WeatherSeasonMode.Automatic, WeatherSeasonMode.Winter, WeatherSeasonMode.Summer };
            var labels = new[] { "АВТО СЕЗОН", "ЗИМА", "ЛЕТО" };
            for (var i = 0; i < modes.Length; i++)
            {
                var mode = modes[i];
                var minX = 0.045f + 0.31f * i;
                var option = CreateRect(mode + "Season", panel, new Vector2(minX, 0.025f),
                    new Vector2(minX + 0.29f, 0.115f), Vector2.zero, Vector2.zero);
                _seasonButtons.Add(mode, CreateButton(option, labels[i], () => controller.SetSeasonMode(mode), 31f));
            }

            SetOpen(false);
            Refresh();
        }

        private void SetOpen(bool open)
        {
            _menu.gameObject.SetActive(open);
            if (open)
            {
                _root.SetAsLastSibling();
                Refresh();
            }
        }

        public void Refresh()
        {
            if (!_menu.gameObject.activeSelf)
            {
                return;
            }

            _status.text = _controller.StatusText;
            _autoButton.color = _controller.IsManual ? ButtonPaper : SelectedPaper;
            foreach (var pair in _buttons)
            {
                pair.Value.color = _controller.IsManual && pair.Key == _controller.CurrentKind ? SelectedPaper : ButtonPaper;
            }
            foreach (var pair in _seasonButtons)
            {
                pair.Value.color = pair.Key == _controller.SeasonMode ? SelectedPaper : ButtonPaper;
            }
        }

        private Image CreateButton(RectTransform rect, string label, Action clicked, float fontSize)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = ButtonPaper;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => clicked());
            rect.gameObject.AddComponent<LoveChronicle.UI.PressableButtonAnimator>();
            var text = CreateRect("Label", rect, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -8f));
            CreateText(text, label, fontSize);
            return image;
        }

        private TMP_Text CreateText(RectTransform rect, string value, float fontSize)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _font;
            text.text = value;
            text.fontSize = fontSize;
            text.enableAutoSizing = true;
            text.fontSizeMin = fontSize * 0.7f;
            text.fontSizeMax = fontSize;
            text.color = Ink;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.margin = Vector4.zero;
            return text;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 min, Vector2 max,
            Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }
    }
}
