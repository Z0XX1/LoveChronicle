using System.Collections;
using System.Linq;
using LoveChronicle.Diary;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    [RequireComponent(typeof(Button))]
    public sealed class AchievementMenuController : MonoBehaviour
    {
        [SerializeField] private Sprite windowSprite;
        [SerializeField] private Sprite plaqueSprite;
        [SerializeField] private Sprite closeSprite;
        [SerializeField] private Sprite closePressedSprite;
        [SerializeField] private Texture2D titleAlphabet;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private float fadeSeconds = 0.3f;

        private static readonly Color HeadingInk = new Color32(214, 184, 147, 255);
        private static readonly Color EntryInk = new Color32(117, 86, 64, 255);
        private static readonly Color LockedInk = new Color32(153, 123, 99, 255);
        private Button _button;
        private CanvasGroup _overlay;
        private RectTransform _safeArea, _panel, _content;
        private ScrollRect _scroll;
        private Coroutine _fade;
        private bool _open;
        private AchievementNotification _notification;
        private AchievementIcons _icons;

        private void Awake() => _button = GetComponent<Button>();

        private void OnEnable()
        {
            _button.onClick.AddListener(Open);
            AchievementProgress.Changed += Refresh;
        }

        private void Start()
        {
            _icons = AchievementIcons.Load();
            _notification = AchievementNotification.Create(plaqueSprite, font, new Vector2(1080, 2340));
        }

        private void OnDisable()
        {
            _button.onClick.RemoveListener(Open);
            AchievementProgress.Changed -= Refresh;
            if (_fade != null) StopCoroutine(_fade);
            _fade = null;
            _open = false;
            if (_overlay != null) _overlay.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_overlay != null) Destroy(_overlay.gameObject);
            if (_notification != null) Destroy(_notification.gameObject);
        }

        private void Update()
        {
            if (!_open) return;
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close();
            FitPanel();
        }

        public void Open()
        {
            if (_open) return;
            if (_overlay == null) BuildMenu();
            if (_overlay == null) return;
            _open = true;
            _overlay.transform.SetAsLastSibling();
            _overlay.gameObject.SetActive(true);
            _overlay.blocksRaycasts = true;
            _overlay.interactable = true;
            FitPanel();
            Refresh();
            AnimateTo(1f);
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            _overlay.interactable = false;
            AnimateTo(0f);
        }

        private void AnimateTo(float alpha)
        {
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(Fade(alpha));
        }

        private IEnumerator Fade(float alpha)
        {
            var initial = _overlay.alpha;
            for (var elapsed = 0f; elapsed < fadeSeconds; elapsed += Time.unscaledDeltaTime)
            {
                _overlay.alpha = Mathf.SmoothStep(initial, alpha, elapsed / fadeSeconds);
                yield return null;
            }
            _overlay.alpha = alpha;
            if (alpha == 0f) _overlay.gameObject.SetActive(false);
            _fade = null;
        }

        private void FitPanel()
        {
            var available = _safeArea.rect.size - new Vector2(64, 64);
            var size = _panel.sizeDelta;
            _panel.localScale = Vector3.one * Mathf.Clamp01(Mathf.Min(available.x / size.x, available.y / size.y));
        }

        private void BuildMenu()
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null || windowSprite == null || plaqueSprite == null) return;
            var root = AdminUi.Rect(canvas.rootCanvas.transform, "AchievementsOverlay");
            AdminUi.Stretch(root);
            _overlay = root.gameObject.AddComponent<CanvasGroup>();
            _overlay.alpha = 0;
            AdminUi.Image(root, new Color(0, 0, 0, 0.6f)).raycastTarget = true;
            _safeArea = AdminUi.Rect(root, "SafeArea");
            AdminUi.Stretch(_safeArea);
            _safeArea.gameObject.AddComponent<SafeAreaFitter>();
            _panel = AdminUi.Rect(_safeArea, "AchievementsWindow");
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = windowSprite.rect.size * 7f;
            AdminUi.Image(_panel, Color.white, windowSprite).raycastTarget = true;

            var close = AdminUi.Rect(_panel, "Close");
            close.anchorMin = close.anchorMax = new Vector2(0.967f, 0.978f);
            close.sizeDelta = new Vector2(112, 112);
            var closeImage = AdminUi.Image(close, Color.white, closeSprite);
            closeImage.raycastTarget = true;
            closeImage.preserveAspect = true;
            var closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            closeButton.transition = Selectable.Transition.SpriteSwap;
            closeButton.spriteState = new SpriteState { highlightedSprite = closeSprite, pressedSprite = closePressedSprite, selectedSprite = closeSprite };
            closeButton.onClick.AddListener(Close);
            close.gameObject.AddComponent<PressableButtonAnimator>();

            var list = AdminUi.Rect(_panel, "AchievementList");
            list.anchorMin = new Vector2(0.06f, 0.055f);
            list.anchorMax = new Vector2(0.94f, 0.84f);
            list.offsetMin = list.offsetMax = Vector2.zero;
            _scroll = list.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 140;
            var viewport = AdminUi.Rect(list, "Viewport");
            AdminUi.Stretch(viewport);
            AdminUi.Image(viewport, Color.clear).raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            _content = AdminUi.Rect(viewport, "Content");
            _content.anchorMin = new Vector2(0, 1);
            _content.anchorMax = new Vector2(1, 1);
            _content.pivot = new Vector2(0.5f, 1);
            _content.sizeDelta = Vector2.zero;
            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _scroll.viewport = viewport;
            _scroll.content = _content;
        }

        private void Refresh()
        {
            if (_content == null || !_open) return;
            _scroll.StopMovement();
            for (var i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
            var count = 0;
            foreach (var achievement in AchievementProgress.All)
                if (AchievementProgress.IsUnlocked(achievement)) count++;
            var total = AchievementProgress.All.Count;
            if (count > 0)
                AddProgressHeading($"ПРОГРЕСС {Mathf.FloorToInt(100f * count / total)}%");
            AddHeading($"ОТКРЫТО {count}");
            AddEntries(true);
            AddHeading($"ЗАКРЫТО {total - count}");
            AddEntries(false);
            _content.anchoredPosition = Vector2.zero;
        }

        private void AddEntries(bool unlocked)
        {
            foreach (var achievement in AchievementProgress.All.OrderBy(item => item.rarity))
                if (AchievementProgress.IsUnlocked(achievement) == unlocked) AddPlaque(achievement, unlocked);
        }

        private void AddProgressHeading(string title)
        {
            var row = AdminUi.Rect(_content, "Progress");
            AdminUi.Height(row, 64);
            var label = row.gameObject.AddComponent<DiaryTitleGraphic>();
            label.Configure(titleAlphabet, 7f, HeadingInk, centerVisibleGlyphs: true);
            label.SetTitle(title);
        }

        private void AddHeading(string title)
        {
            var row = AdminUi.Rect(_content, "Category");
            AdminUi.Height(row, 64, AchievementPlaqueLayout.Size(plaqueSprite).x);
            var labelRect = AdminUi.Rect(row, "Label");
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(0, 0.5f);
            labelRect.pivot = new Vector2(0, 0.5f);
            labelRect.anchoredPosition = new Vector2(14, 0);
            var label = labelRect.gameObject.AddComponent<DiaryTitleGraphic>();
            label.Configure(titleAlphabet, 7f, HeadingInk, centerVisibleGlyphs: true);
            label.SetTitle(title);
            labelRect.sizeDelta = new Vector2(label.PreferredWidth, 56);
            var line = AdminUi.Rect(row, "Line");
            // Both count headings use the same reserved text column and line endpoints.
            line.anchorMin = new Vector2(0.42f, 0.5f);
            line.anchorMax = new Vector2(0.94f, 0.5f);
            line.offsetMin = new Vector2(0, -3.5f);
            line.offsetMax = new Vector2(0, 3.5f);
            AdminUi.Image(line, HeadingInk);
        }

        private void AddPlaque(AchievementDefinition achievement, bool unlocked)
        {
            var row = AdminUi.Rect(_content, achievement.Id);
            var size = AchievementPlaqueLayout.Size(plaqueSprite);
            AdminUi.Height(row, size.y, size.x);
            AchievementPlaqueLayout.CreateBackground(row, plaqueSprite, unlocked ? Color.white : new Color(0.88f, 0.84f, 0.78f, 1));
            var icon = _icons != null ? _icons.GetIcon(achievement, unlocked) : null;
            var iconImage = AchievementPlaqueLayout.CreateIcon(row);
            AchievementPlaqueLayout.SetIcon(iconImage, icon);
            iconImage.color = unlocked ? Color.white : LockedInk;
            var title = AdminUi.Rect(row, "Title").gameObject.AddComponent<TextMeshProUGUI>();
            AchievementPlaqueLayout.ConfigureText(title, font);
            title.color = unlocked ? EntryInk : LockedInk;
            title.text = unlocked ? achievement.Title : "???";
            if (!unlocked)
            {
                AchievementPlaqueLayout.SetTextArea(title, icon != null);
                return;
            }

            var description = AdminUi.Rect(row, "Description").gameObject.AddComponent<TextMeshProUGUI>();
            AchievementPlaqueLayout.ConfigureDetails(title, description, font, icon != null);
            description.text = achievement.Text;
            description.color = EntryInk;
        }
    }

    internal static class AchievementPlaqueLayout
    {
        private const float PixelScale = 6.4f;
        private const float IconColumnWidth = 142f;

        public static Vector2 Size(Sprite sprite) => new Vector2(sprite.rect.width * PixelScale, 213f);

        public static Image CreateBackground(RectTransform rect, Sprite sprite, Color color)
        {
            var image = AdminUi.Image(rect, color, sprite);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / PixelScale;
            return image;
        }

        public static void ConfigureText(TMP_Text text, TMP_FontAsset font)
        {
            SetTextArea(text, false);
            text.font = font;
            text.fontSize = 40;
            text.enableAutoSizing = true;
            text.fontSizeMin = 26;
            text.fontSizeMax = 40;
            text.alignment = TextAlignmentOptions.MidlineGeoAligned;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
        }

        public static void SetTextArea(TMP_Text text, bool hasIcon)
        {
            AdminUi.Stretch(text.rectTransform);
            // Account for the light interior, asymmetric frame and icon column.
            text.rectTransform.offsetMin = new Vector2(8 * PixelScale + (hasIcon ? IconColumnWidth : 0), 6 * PixelScale);
            text.rectTransform.offsetMax = -new Vector2(7, 5) * PixelScale;
        }

        public static void ConfigureDetails(TMP_Text title, TMP_Text description, TMP_FontAsset font, bool hasIcon)
        {
            ConfigureText(title, font);
            ConfigureText(description, font);
            title.fontSize = title.fontSizeMax = 38;
            title.fontSizeMin = 24;
            description.fontSize = description.fontSizeMax = 30;
            description.fontSizeMin = 23;
            title.alignment = description.alignment = TextAlignmentOptions.MidlineLeft;
            title.richText = description.richText = false;
            SetTextArea(title, hasIcon);
            SetTextArea(description, hasIcon);
            title.rectTransform.anchorMin = new Vector2(0, 0.49f);
            title.rectTransform.offsetMin = new Vector2(title.rectTransform.offsetMin.x, 0);
            description.rectTransform.anchorMax = new Vector2(1, 0.49f);
            description.rectTransform.offsetMax = new Vector2(description.rectTransform.offsetMax.x, -4);
        }

        public static Image CreateIcon(Transform parent)
        {
            var rect = AdminUi.Rect(parent, "Icon");
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(8 * PixelScale + IconColumnWidth * 0.5f - 8f, PixelScale * 0.5f);
            var image = AdminUi.Image(rect, Color.white);
            image.preserveAspect = true;
            return image;
        }

        public static void SetIcon(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.gameObject.SetActive(sprite != null);
            if (sprite != null)
            {
                var scale = sprite.rect.width == 34f && sprite.rect.height == 34f ? 4f :
                    Mathf.Min(3.2f, 116f / Mathf.Max(sprite.rect.width, sprite.rect.height));
                image.rectTransform.sizeDelta = sprite.rect.size * scale;
            }
        }
    }
}
