using System;
using System.Collections;
using System.Collections.Generic;
using LoveChronicle.Audio;
using LoveChronicle.Diary;
using LoveChronicle.Identity;
using LoveChronicle.Weather;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class SettingsMenuController : MonoBehaviour
    {
        [Header("Settings artwork")]
        [SerializeField] private Sprite windowSprite;
        [SerializeField] private Sprite lineSprite;
        [SerializeField] private Sprite toggleOnSprite;
        [SerializeField] private Sprite toggleOffSprite;
        [SerializeField] private Sprite closeSprite;
        [SerializeField] private Sprite closePressedSprite;
        [SerializeField] private Sprite dropdownArrow;
        [SerializeField] private Texture2D titleAlphabet;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private WeatherController weatherController;
        [SerializeField] private bool windowIncludesTitle = true;
        [SerializeField] private Vector2 panelSize = new Vector2(840f, 1552f);
        [SerializeField, Min(0f)] private float fadeSeconds = 0.3f;

        private static readonly Color Ink = new Color32(117, 86, 64, 255);
        private static readonly Color TitleInk = new Color32(214, 184, 147, 255);
        private static readonly Color Paper = new Color32(250, 229, 193, 255);
        private static readonly Color Gold = new Color32(217, 178, 126, 255);
        private static readonly Color EnabledColor = new Color32(128, 154, 81, 255);
        private static readonly Color DisabledColor = new Color32(181, 144, 110, 255);
        private static readonly Color DropdownPaper = new Color32(235, 207, 166, 255);

        private static readonly WeatherKind?[] WeatherOptions =
        {
            null, WeatherKind.Sunny, WeatherKind.PartlyCloudy, WeatherKind.Cloudy, WeatherKind.Fog,
            WeatherKind.Drizzle, WeatherKind.Rain, WeatherKind.HeavyRain, WeatherKind.Snow,
            WeatherKind.HeavySnow, WeatherKind.Thunderstorm
        };

        private static readonly WeatherTimeOfDay[] TimeOptions =
        {
            WeatherTimeOfDay.Any, WeatherTimeOfDay.Day, WeatherTimeOfDay.Night
        };

        private static readonly WeatherSeasonMode[] SeasonOptions =
        {
            WeatherSeasonMode.Automatic, WeatherSeasonMode.Summer, WeatherSeasonMode.Winter
        };

        private Button _openButton;
        private RectTransform _overlay;
        private CanvasGroup _overlayGroup;
        private RectTransform _safeArea;
        private RectTransform _panel;
        private Vector2 _lastSafeAreaSize;
        private Coroutine _fadeRoutine;
        private bool _openRequested;
        private Image _musicToggle;
        private Image _soundsToggle;
        private TMP_Text _musicToggleLabel;
        private TMP_Text _soundsToggleLabel;
        private Image _rotationHintToggle;
        private TMP_Text _rotationHintToggleLabel;
        private Image _snowPhysicsToggle;
        private TMP_Text _snowPhysicsToggleLabel;
        private TMP_Dropdown _weatherDropdown;
        private TMP_Dropdown _timeDropdown;
        private TMP_Dropdown _seasonDropdown;
        private RectTransform _adminButton;

        private void Awake()
        {
            _openButton = GetComponent<Button>();
        }

        private void OnEnable()
        {
            _openButton.onClick.AddListener(Open);
            GameAudioSettings.Changed += OnAudioSettingsChanged;
            RemoteGameProgress.Changed += RefreshEnvironment;
        }

        private void OnDisable()
        {
            _openButton.onClick.RemoveListener(Open);
            GameAudioSettings.Changed -= OnAudioSettingsChanged;
            RemoteGameProgress.Changed -= RefreshEnvironment;
            _openRequested = false;
            StopFade();
            HideOverlay();
        }

        private void OnDestroy()
        {
            if (_overlay != null)
            {
                Destroy(_overlay.gameObject);
            }
        }

        public void Open()
        {
            if (_overlay == null)
            {
                CreateMenu();
            }

            if (_overlay != null && !_openRequested)
            {
                _openRequested = true;
                _overlay.SetAsLastSibling();
                _overlay.gameObject.SetActive(true);
                _overlayGroup.blocksRaycasts = true;
                UpdatePanelPlacement();
                RefreshToggles();
                RefreshEnvironment();
                RefreshAdminAccess();
                BeginFade(1f);
            }
        }

        public void Close()
        {
            if (_overlay != null && _openRequested)
            {
                _openRequested = false;
                HideDropdown(_weatherDropdown);
                HideDropdown(_timeDropdown);
                HideDropdown(_seasonDropdown);
                BeginFade(0f);
            }
        }

        private static void HideDropdown(TMP_Dropdown dropdown)
        {
            if (dropdown != null && dropdown.IsExpanded)
            {
                dropdown.Hide();
            }
        }

        private void BeginFade(float targetAlpha)
        {
            StopFade();
            _overlayGroup.interactable = false;
            if (fadeSeconds <= 0f)
            {
                FinishFade(targetAlpha);
                return;
            }

            _fadeRoutine = StartCoroutine(FadeTo(targetAlpha));
        }

        private IEnumerator FadeTo(float targetAlpha)
        {
            var startAlpha = _overlayGroup.alpha;
            var elapsed = 0f;
            while (elapsed < fadeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                _overlayGroup.alpha = Mathf.SmoothStep(startAlpha, targetAlpha, elapsed / fadeSeconds);
                yield return null;
            }

            _fadeRoutine = null;
            FinishFade(targetAlpha);
        }

        private void FinishFade(float targetAlpha)
        {
            _overlayGroup.alpha = targetAlpha;
            if (targetAlpha > 0f)
            {
                _overlayGroup.interactable = true;
            }
            else
            {
                HideOverlay();
            }
        }

        private void StopFade()
        {
            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
                _fadeRoutine = null;
            }
        }

        private void HideOverlay()
        {
            if (_overlay == null)
            {
                return;
            }

            _overlayGroup.alpha = 0f;
            _overlayGroup.blocksRaycasts = false;
            _overlayGroup.interactable = false;
            _overlay.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_overlay != null && _overlay.gameObject.activeSelf && _safeArea.rect.size != _lastSafeAreaSize)
            {
                UpdatePanelPlacement();
            }
        }

        private void UpdatePanelPlacement()
        {
            _lastSafeAreaSize = _safeArea.rect.size;
            var size = _panel.sizeDelta;
            if (_lastSafeAreaSize.x <= 0f || _lastSafeAreaSize.y <= 0f)
            {
                return;
            }

            var available = _lastSafeAreaSize - new Vector2(80f, 80f);
            var scale = Mathf.Clamp01(Mathf.Min(available.x / size.x, available.y / size.y));
            _panel.localScale = Vector3.one * scale;
            // Keep the upper edge above the calendar, including on taller phones.
            var top = Mathf.Clamp((_lastSafeAreaSize.y - size.y * scale) * 0.5f, 40f, 360f);
            _panel.anchoredPosition = new Vector2(0f, -top);
        }

        private void CreateMenu()
        {
            var parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas == null)
            {
                return;
            }

            _overlay = CreateRect("SettingsOverlay", parentCanvas.rootCanvas.transform, Vector2.zero, Vector2.one);
            _overlayGroup = _overlay.gameObject.AddComponent<CanvasGroup>();
            _overlayGroup.alpha = 0f;
            _overlayGroup.interactable = false;
            _overlayGroup.blocksRaycasts = false;
            var backdrop = CreateImage(_overlay, new Color(0f, 0f, 0f, 0.6f));
            backdrop.raycastTarget = true;

            _safeArea = CreateRect("SafeArea", _overlay, Vector2.zero, Vector2.one);
            _safeArea.gameObject.AddComponent<SafeAreaFitter>();
            var size = panelSize;
            if (windowSprite != null)
            {
                size.y = size.x * windowSprite.rect.height / windowSprite.rect.width;
            }

            var topCenter = new Vector2(0.5f, 1f);
            var panel = _panel = CreateRect("SettingsWindow", _safeArea, topCenter, topCenter, size);
            panel.pivot = topCenter;
            var window = CreateImage(panel, windowSprite != null ? Color.white : Ink, windowSprite);
            window.raycastTarget = true;
            if (windowSprite == null)
            {
                var frame = CreateRect("Frame", panel, Vector2.zero, Vector2.one, new Vector2(-16f, -16f));
                CreateImage(frame, Gold);
                var paper = CreateRect("Paper", panel, Vector2.zero, Vector2.one, new Vector2(-44f, -44f));
                CreateImage(paper, Paper);
            }

            if (windowSprite == null || !windowIncludesTitle)
            {
                var title = CreateRect("Title", panel, new Vector2(0.12f, 0.835f), new Vector2(0.88f, 0.925f));
                if (titleAlphabet != null)
                {
                    var titleGraphic = title.gameObject.AddComponent<DiaryTitleGraphic>();
                    titleGraphic.Configure(titleAlphabet, 12f, TitleInk);
                    titleGraphic.SetTitle("НАСТРОЙКИ");
                }
                else
                {
                    CreateText(title, "НАСТРОЙКИ", 72f, TitleInk);
                }
            }

            var closeAnchor = new Vector2(0.955f, 0.975f);
            var close = CreateRect("CloseButton", panel, closeAnchor, closeAnchor, new Vector2(112f, 112f));
            close.anchoredPosition = new Vector2(0f, 6f);
            var closeImage = CreateImage(close, closeSprite != null ? Color.white : Gold, closeSprite);
            closeImage.preserveAspect = true;
            var closeButton = CreateButton(closeImage, Close);
            if (closeSprite != null && closePressedSprite != null)
            {
                closeButton.transition = Selectable.Transition.SpriteSwap;
                closeButton.spriteState = new SpriteState
                {
                    highlightedSprite = closeSprite,
                    pressedSprite = closePressedSprite,
                    selectedSprite = closeSprite,
                    disabledSprite = closeSprite
                };
            }

            if (closeSprite == null)
            {
                CreateText(CreateRect("Label", close, Vector2.zero, Vector2.one), "X", 42f, Ink);
            }

            CreateCategory(panel, "АУДИО", 0.80f);
            CreateAudioRow(panel, AudioChannel.Music, "Музыка", 0.725f, out _musicToggle, out _musicToggleLabel);
            CreateAudioRow(panel, AudioChannel.SoundEffects, "Звуки", 0.65f, out _soundsToggle, out _soundsToggleLabel);
            CreateEnvironment(panel);
            CreateMiscellaneous(panel);
        }

        private void CreateMiscellaneous(RectTransform panel)
        {
            CreateCategory(panel, "РАЗНОЕ", 0.16f);
            const float y = 0.09f;
            var labelRect = CreateRect("RotationHintLabel", panel, new Vector2(0.11f, y), new Vector2(0.65f, y), new Vector2(0f, 96f));
            var label = CreateText(labelRect, "Подсказка о повороте", 44f, Ink);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 34f;
            label.fontSizeMax = 44f;

            CreateToggle(panel, "RotationHint", y, () =>
            {
                GameInterfaceSettings.RotationHintEnabled = !GameInterfaceSettings.RotationHintEnabled;
                RefreshRotationHint();
            }, out _rotationHintToggle, out _rotationHintToggleLabel);

            RefreshAdminAccess();
        }

        private void RefreshAdminAccess()
        {
            if (_panel == null) return;
            if (!DeviceIdentity.CanOpenAdmin)
            {
                if (_adminButton != null) _adminButton.gameObject.SetActive(false);
                return;
            }
            const float buttonHeight = 48f;
            var lowest = 0.09f * _panel.rect.height;
            for (var i = 0; i < _panel.childCount; i++)
            {
                if (_panel.GetChild(i) is RectTransform row && row != _adminButton && row.anchorMin.y == row.anchorMax.y && row.anchorMin.y > 0f)
                    lowest = Mathf.Min(lowest, row.anchorMin.y * _panel.rect.height + row.anchoredPosition.y - row.rect.height * row.pivot.y);
            }
            var y = (lowest - buttonHeight * 0.5f - 6f) / _panel.rect.height;
            if (_adminButton == null)
            {
                _adminButton = CreateRect("AdminMenuButton", _panel, new Vector2(0.11f, y), new Vector2(0.89f, y), new Vector2(0f, buttonHeight));
                CreateButton(CreateImage(_adminButton, Gold), () =>
                {
                    if (DeviceIdentity.CanOpenAdmin) SceneTransition.Load("Admin", ScreenOrientation.Portrait, 0.5f, null, null);
                });
                CreateText(CreateRect("Label", _adminButton, Vector2.zero, Vector2.one), "Админ-меню", 33f, Ink);
            }
            _adminButton.anchorMin = new Vector2(0.11f, y);
            _adminButton.anchorMax = new Vector2(0.89f, y);
            _adminButton.SetAsLastSibling();
            _adminButton.gameObject.SetActive(true);
        }

        private void CreateEnvironment(RectTransform panel)
        {
            if (weatherController == null)
            {
                weatherController = FindFirstObjectByType<WeatherController>();
            }

            if (weatherController == null)
            {
                return;
            }

            CreateCategory(panel, "ОКРУЖЕНИЕ", 0.548f);
            const float snowPhysicsY = 0.477f;
            var snowLabelRect = CreateRect("SnowPhysicsLabel", panel, new Vector2(0.11f, snowPhysicsY), new Vector2(0.65f, snowPhysicsY), new Vector2(0f, 96f));
            var snowLabel = CreateText(snowLabelRect, "Физика снега", 44f, Ink);
            snowLabel.alignment = TextAlignmentOptions.MidlineLeft;
            snowLabel.textWrappingMode = TextWrappingModes.NoWrap;
            CreateToggle(panel, "SnowPhysics", snowPhysicsY, () =>
            {
                weatherController.SetSnowPhysicsEnabled(!weatherController.SnowPhysicsEnabled);
                RefreshSnowPhysics();
            }, out _snowPhysicsToggle, out _snowPhysicsToggleLabel);

            var weatherLabels = new List<string>(WeatherOptions.Length);
            foreach (var option in WeatherOptions)
            {
                weatherLabels.Add(option switch
                {
                    null => "По умолчанию",
                    WeatherKind.Sunny => "Ясно",
                    _ => WeatherConditions.GetLabel(option.Value)
                });
            }

            _weatherDropdown = CreateDropdown(panel, "Погода", 0.395f, weatherLabels,
                index => weatherController.SetWeatherMode(WeatherOptions[index]));
            _timeDropdown = CreateDropdown(panel, "Время суток", 0.317f,
                new List<string> { "По умолчанию", "День", "Ночь" },
                index => weatherController.SetTimeOfDayMode(TimeOptions[index]));
            _seasonDropdown = CreateDropdown(panel, "Сезон", 0.239f,
                new List<string> { "По умолчанию", "Лето", "Зима" },
                index => weatherController.SetSeasonMode(SeasonOptions[index]));
        }

        private void RefreshEnvironment()
        {
            if (_weatherDropdown == null || weatherController == null)
            {
                return;
            }

            var remote = RemoteGameProgress.Environment;
            var weather = weatherController.IsWeatherForced ? remote.weather == 10 ? null : (WeatherKind?)remote.weather : weatherController.ManualWeather;
            var time = weatherController.IsTimeForced ? (WeatherTimeOfDay)remote.timeOfDay : weatherController.TimeOfDayMode;
            var season = weatherController.IsSeasonForced ? (WeatherSeasonMode)remote.season : weatherController.SeasonMode;
            _weatherDropdown.SetValueWithoutNotify(Mathf.Max(0, Array.IndexOf(WeatherOptions, weather)));
            _timeDropdown.SetValueWithoutNotify(Mathf.Max(0, Array.IndexOf(TimeOptions, time)));
            _seasonDropdown.SetValueWithoutNotify(Mathf.Max(0, Array.IndexOf(SeasonOptions, season)));
            _weatherDropdown.interactable = !weatherController.IsWeatherForced;
            _timeDropdown.interactable = !weatherController.IsTimeForced;
            _seasonDropdown.interactable = !weatherController.IsSeasonForced;
        }

        private TMP_Dropdown CreateDropdown(RectTransform panel, string name, float y, List<string> options, UnityAction<int> changed)
        {
            var labelRect = CreateRect(name + "Label", panel, new Vector2(0.11f, y), new Vector2(0.44f, y), new Vector2(0f, 88f));
            var label = CreateText(labelRect, name, 44f, Ink);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 36f;
            label.fontSizeMax = 44f;

            var field = CreateRect(name + "Dropdown", panel, new Vector2(0.46f, y), new Vector2(0.89f, y), new Vector2(0f, 82f));
            var border = CreateImage(field, Ink);
            border.raycastTarget = true;
            var fill = CreateRect("Paper", field, Vector2.zero, Vector2.one, new Vector2(-8f, -8f));
            CreateImage(fill, DropdownPaper);

            var captionRect = CreateRect("Caption", field, Vector2.zero, Vector2.one);
            captionRect.offsetMin = new Vector2(16f, 0f);
            captionRect.offsetMax = new Vector2(-62f, 0f);
            var caption = CreateText(captionRect, string.Empty, 36f, Ink);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 28f;
            caption.fontSizeMax = 36f;

            var arrow = CreateRect("Arrow", field, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(32f, 32f));
            arrow.anchoredPosition = new Vector2(-40f, 0f);
            if (dropdownArrow != null)
            {
                CreateImage(arrow, Color.white, dropdownArrow).preserveAspect = true;
            }
            else
            {
                CreateText(arrow, "V", 30f, Ink);
            }

            var dropdown = field.gameObject.AddComponent<SettingsDropdown>();
            dropdown.targetGraphic = border;
            dropdown.transition = Selectable.Transition.None;
            border.CrossFadeColor(Color.white, 0f, true, true);
            dropdown.navigation = new Navigation { mode = Navigation.Mode.None };
            dropdown.captionText = caption;
            dropdown.template = CreateDropdownTemplate(field, options.Count, out var itemText);
            dropdown.itemText = itemText;
            dropdown.AddOptions(options);
            dropdown.onValueChanged.AddListener(changed);
            dropdown.ConfigureArrow(arrow, dropdownArrow != null ? 180f : 0f);
            return dropdown;
        }

        private RectTransform CreateDropdownTemplate(RectTransform field, int optionCount, out TMP_Text itemText)
        {
            const float itemHeight = 76f;
            const float borderWidth = 4f;
            var height = Mathf.Min(optionCount, 6) * itemHeight + borderWidth * 2f;
            var template = CreateRect("Template", field, Vector2.zero, Vector2.right, new Vector2(0f, height));
            template.pivot = new Vector2(0.5f, 1f);
            template.anchoredPosition = new Vector2(0f, -4f);
            var reveal = CreateRect("Reveal", template, Vector2.zero, Vector2.one);
            reveal.gameObject.AddComponent<RectMask2D>();
            var body = CreateRect("Body", reveal, Vector2.zero, Vector2.one);
            CreateImage(body, Ink).raycastTarget = true;

            var viewport = CreateRect("Viewport", body, Vector2.zero, Vector2.one);
            viewport.offsetMin = new Vector2(borderWidth, 0f);
            viewport.offsetMax = new Vector2(optionCount > 6 ? -24f : -borderWidth, 0f);
            CreateImage(viewport, Ink).raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = CreateRect("Content", viewport, Vector2.up, Vector2.one, new Vector2(0f, itemHeight + borderWidth * 2f));
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;

            var item = CreateRect("Item", content, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, itemHeight));
            var itemBackground = CreateImage(item, Paper);
            itemBackground.raycastTarget = true;
            var selection = CreateRect("Selected", item, Vector2.zero, Vector2.one);
            var selectedImage = CreateImage(selection, DropdownPaper);
            var textRect = CreateRect("Label", item, Vector2.zero, Vector2.one);
            textRect.offsetMin = new Vector2(14f, 0f);
            textRect.offsetMax = new Vector2(-12f, 0f);
            itemText = CreateText(textRect, string.Empty, 36f, Ink);
            itemText.alignment = TextAlignmentOptions.MidlineLeft;
            itemText.textWrappingMode = TextWrappingModes.NoWrap;
            itemText.enableAutoSizing = true;
            itemText.fontSizeMin = 28f;
            itemText.fontSizeMax = 36f;

            var toggle = item.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = itemBackground;
            toggle.graphic = selectedImage;
            toggle.transition = Selectable.Transition.None;
            toggle.toggleTransition = Toggle.ToggleTransition.None;
            itemBackground.CrossFadeColor(Color.white, 0f, true, true);

            var scroll = template.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = optionCount > 6;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = itemHeight;
            if (optionCount > 6)
            {
                var track = CreateRect("Scrollbar", body, Vector2.right, Vector2.one, new Vector2(16f, -8f));
                track.pivot = new Vector2(1f, 0.5f);
                track.anchoredPosition = new Vector2(-4f, 0f);
                var trackImage = CreateImage(track, TitleInk);
                trackImage.raycastTarget = true;
                var handle = CreateRect("Handle", track, Vector2.zero, Vector2.one);
                var handleImage = CreateImage(handle, Ink);
                handleImage.raycastTarget = true;
                var scrollbar = track.gameObject.AddComponent<Scrollbar>();
                scrollbar.targetGraphic = handleImage;
                scrollbar.transition = Selectable.Transition.None;
                trackImage.CrossFadeColor(Color.white, 0f, true, true);
                handleImage.CrossFadeColor(Color.white, 0f, true, true);
                scrollbar.handleRect = handle;
                scrollbar.direction = Scrollbar.Direction.BottomToTop;
                scroll.verticalScrollbar = scrollbar;
            }

            template.gameObject.SetActive(false);
            return template;
        }

        private void CreateCategory(RectTransform panel, string category, float y)
        {
            var header = CreateRect("Category", panel, new Vector2(0.11f, y), new Vector2(0.89f, y), new Vector2(0f, 64f));
            var layout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 18f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var label = CreateText(CreateRect("Label", header, Vector2.zero, Vector2.one), category, 52f, Ink);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;

            var line = CreateRect("Separator", header, Vector2.zero, Vector2.one);
            CreateImage(line, lineSprite != null ? Color.white : Ink, lineSprite);
            var lineLayout = line.gameObject.AddComponent<LayoutElement>();
            lineLayout.minWidth = 0f;
            lineLayout.preferredWidth = 0f;
            lineLayout.flexibleWidth = 1f;
            lineLayout.minHeight = 8f;
            lineLayout.preferredHeight = 8f;
        }

        private void CreateAudioRow(RectTransform panel, AudioChannel channel, string name, float y,
            out Image toggleImage, out TMP_Text toggleLabel)
        {
            var labelRect = CreateRect(channel + "Label", panel, new Vector2(0.11f, y), new Vector2(0.65f, y), new Vector2(0f, 96f));
            var label = CreateText(labelRect, name, 44f, Ink);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;

            CreateToggle(panel, channel.ToString(), y,
                () => GameAudioSettings.SetEnabled(channel, !GameAudioSettings.IsEnabled(channel)), out toggleImage, out toggleLabel);
        }

        private void CreateToggle(RectTransform panel, string name, float y, UnityAction clicked,
            out Image toggleImage, out TMP_Text toggleLabel)
        {
            var toggleAnchor = new Vector2(0.89f, y);
            var hitbox = CreateRect(name + "ToggleButton", panel, toggleAnchor, toggleAnchor, new Vector2(192f, 104f));
            hitbox.pivot = new Vector2(1f, 0.5f);
            hitbox.anchoredPosition = Vector2.zero;
            CreateButton(CreateImage(hitbox, Color.clear), clicked, animatePress: false);

            var toggleSize = new Vector2(174f, 66f);
            var toggleRect = CreateRect("Switch", hitbox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), toggleSize);
            toggleImage = CreateImage(toggleRect, DisabledColor);
            toggleImage.preserveAspect = true;
            toggleLabel = CreateText(CreateRect("Label", toggleRect, Vector2.zero, Vector2.one), string.Empty, 36f, Color.white);
        }

        private void OnAudioSettingsChanged(AudioChannel channel)
        {
            if (_overlay != null)
            {
                RefreshToggles();
            }
        }

        private void RefreshToggles()
        {
            RefreshSwitch(GameAudioSettings.IsEnabled(AudioChannel.Music), _musicToggle, _musicToggleLabel);
            RefreshSwitch(GameAudioSettings.IsEnabled(AudioChannel.SoundEffects), _soundsToggle, _soundsToggleLabel);
            RefreshSnowPhysics();
            RefreshRotationHint();
        }

        private void RefreshSnowPhysics()
        {
            if (_snowPhysicsToggle != null && weatherController != null)
            {
                RefreshSwitch(weatherController.SnowPhysicsEnabled, _snowPhysicsToggle, _snowPhysicsToggleLabel);
            }
        }

        private void RefreshRotationHint()
        {
            if (_rotationHintToggle != null)
            {
                RefreshSwitch(GameInterfaceSettings.RotationHintEnabled, _rotationHintToggle, _rotationHintToggleLabel);
            }
        }

        private void RefreshSwitch(bool enabled, Image image, TMP_Text label)
        {
            var sprite = enabled ? toggleOnSprite : toggleOffSprite;
            image.sprite = sprite;
            image.color = sprite != null ? Color.white : enabled ? EnabledColor : DisabledColor;
            label.gameObject.SetActive(sprite == null);
            label.text = enabled ? "ВКЛ" : "ВЫКЛ";
        }

        private TMP_Text CreateText(RectTransform rect, string value, float size, Color color)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font != null ? font : TMP_Settings.defaultFontAsset;
            text.text = value;
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = size;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static Image CreateImage(RectTransform rect, Color color, Sprite sprite = null)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Button CreateButton(Image image, UnityAction onClick, bool animatePress = true)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            // Adding a Button under a disabled CanvasGroup initially applies Unity's disabled tint.
            image.CrossFadeColor(Color.white, 0f, true, true);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(onClick);
            if (animatePress)
            {
                image.gameObject.AddComponent<PressableButtonAnimator>();
            }
            else
            {
                button.onClick.AddListener(() => GameAudioController.Play(GameSound.Toggle));
            }
            return button;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 size = default)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }
    }
}
