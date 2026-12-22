using System.Collections;
using LoveChronicle.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    public sealed class PigDialogueView : MonoBehaviour
    {
        [Header("Scene artwork")]
        [SerializeField] private Image background;
        [SerializeField] private Image pig;
        [SerializeField] private Image dialogueWindow;
        [SerializeField] private Image[] answerOptions;
        [SerializeField] private Button exitButton;
        [SerializeField] private Sprite[] emotionSprites;
        [SerializeField] private Rect doorHitbox = new Rect(0.397f, 0.055f, 0.135f, 0.765f);
        [SerializeField] private TMP_FontAsset dialogueFont;
        [SerializeField, Min(0f)] private float publishedPigFrameOverlapPixels = 0.5f;

        [Header("Animation")]
        [SerializeField, Min(1f)] private float charactersPerSecond = 44f;
        [SerializeField, Min(0f)] private float windowOpenSeconds = 0.32f;
        [SerializeField, Min(0f)] private float blurSeconds = 0.65f;
        [SerializeField, Min(0f)] private float pigRevealSeconds = 0.35f;
        [SerializeField, Min(0f)] private float answerOpenSeconds = 0.18f;
        [SerializeField, Min(0f)] private float answerStaggerSeconds = 0.08f;
        [SerializeField, Min(0f)] private float knockShakeSeconds = 0.18f;
        [SerializeField, Min(0f)] private float knockShakeDistance = 6f;

        private static readonly int BlurRadius = Shader.PropertyToID("_BlurRadius");
        private static readonly int BakedBlur = Shader.PropertyToID("_BakedBlur");
        private static readonly int BlurBlend = Shader.PropertyToID("_BlurBlend");
        private Material _blurMaterial;
        private RenderTexture _blurTexture;
        private float _targetBlur;
        private Button _door;
        private Button _advance;
        private Button[] _answers;
        private TMP_Text[] _answerLabels;
        private CanvasGroup[] _answerGroups;
        private TMP_Text _message;
        private CanvasGroup _windowGroup;
        private CanvasGroup _pigGroup;
        private Vector3 _windowScale;
        private Vector2 _windowPosition;
        private Vector2 _pigSizeDelta;
        private Vector2 _pigPosition;
        private Sprite _originalPigSprite;
        private Vector2 _backgroundPosition;
        private Coroutine _shake;
        private int _knocks;
        private bool _advanceRequested;
        private int _selectedAnswer;
        private bool _alignPigToFrame;
        private Vector2 _lastPigParentSize;
        private int _currentEmotion;

        public int SelectedAnswer => _selectedAnswer;

        public void Initialize()
        {
            _originalPigSprite = pig.sprite;
            _pigSizeDelta = pig.rectTransform.sizeDelta;
            _pigPosition = pig.rectTransform.anchoredPosition;
            _windowScale = dialogueWindow.rectTransform.localScale;
            _windowPosition = dialogueWindow.rectTransform.anchoredPosition;

            // The storefront uses the same authored material once the dialogue starts.
            if (background.material.HasProperty(BlurRadius))
            {
                _blurMaterial = new Material(background.material);
                _targetBlur = _blurMaterial.GetFloat(BlurRadius);
            }
            background.material = null;

            _windowGroup = dialogueWindow.gameObject.AddComponent<CanvasGroup>();
            _pigGroup = pig.gameObject.AddComponent<CanvasGroup>();
            _pigGroup.blocksRaycasts = false;
            _message = CreateLabel(dialogueWindow, "DialogueText", new Vector2(0.08f, 0.13f),
                new Vector2(0.92f, 0.76f), 62f, 24f, new Color32(251, 230, 209, 255), TextAlignmentOptions.TopLeft);
            _advance = MakeButton(dialogueWindow, () => _advanceRequested = true);
            _advance.interactable = false;

            _answers = new Button[answerOptions.Length];
            _answerLabels = new TMP_Text[answerOptions.Length];
            _answerGroups = new CanvasGroup[answerOptions.Length];
            for (var index = 0; index < answerOptions.Length; index++)
            {
                var image = answerOptions[index];
                _answerGroups[index] = image.gameObject.AddComponent<CanvasGroup>();
                _answerLabels[index] = CreateLabel(image, "AnswerText", new Vector2(0.17f, 0.16f),
                    new Vector2(0.94f, 0.84f), 43f, 18f, new Color32(111, 72, 71, 255), TextAlignmentOptions.Center);
                _answers[index] = MakeButton(image, null);
                image.gameObject.SetActive(false);
            }

            var doorRect = CreateRect(background.rectTransform, "DoorHitbox", doorHitbox.min, doorHitbox.max);
            var doorImage = doorRect.gameObject.AddComponent<Image>();
            doorImage.color = Color.clear;
            _door = MakeButton(doorImage, Knock);

            dialogueWindow.gameObject.SetActive(false);
            pig.gameObject.SetActive(false);
            exitButton.gameObject.SetActive(false);
            _door.gameObject.SetActive(false);
        }

        public IEnumerator WaitForKnocks()
        {
            _door.gameObject.SetActive(true);
            while (_knocks < 3 || _shake != null)
            {
                yield return null;
            }

            _door.gameObject.SetActive(false);
        }

        private void Knock()
        {
            if (_knocks >= 3)
            {
                return;
            }

            _knocks++;
            GameAudioController.Play(_knocks switch
            {
                1 => GameSound.KnockFirst,
                2 => GameSound.KnockSecond,
                _ => GameSound.KnockThird
            });
            _door.interactable = _knocks < 3;
            if (knockShakeSeconds <= 0f)
            {
                return;
            }

            if (_shake != null)
            {
                StopCoroutine(_shake);
                background.rectTransform.anchoredPosition = _backgroundPosition;
            }

            _backgroundPosition = background.rectTransform.anchoredPosition;
            _shake = StartCoroutine(ShakeBackground());
        }

        private IEnumerator ShakeBackground()
        {
            var rect = background.rectTransform;
            var elapsed = 0f;
            while (elapsed < knockShakeSeconds)
            {
                var progress = elapsed / knockShakeSeconds;
                var strength = Mathf.Sin(progress * Mathf.PI) * knockShakeDistance;
                var horizontalOffset = Mathf.Sin(progress * Mathf.PI * 7f) * strength;
                rect.anchoredPosition = _backgroundPosition + Vector2.right * horizontalOffset;
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            rect.anchoredPosition = _backgroundPosition;
            _shake = null;
        }

        public IEnumerator OpenWindow()
        {
            _message.text = string.Empty;
            dialogueWindow.gameObject.SetActive(true);
            exitButton.gameObject.SetActive(true);
            if (_blurMaterial != null)
            {
                PrepareBackgroundBlur();
                _blurMaterial.SetFloat(BlurBlend, 0f);
                background.material = _blurMaterial;
            }

            var rect = dialogueWindow.rectTransform;
            var duration = Mathf.Max(windowOpenSeconds, blurSeconds);
            var elapsed = 0f;
            do
            {
                var windowProgress = EaseOut(Progress(elapsed, windowOpenSeconds));
                rect.localScale = Vector3.Scale(_windowScale,
                    Vector3.Lerp(new Vector3(0.35f, 0.12f, 1f), Vector3.one, windowProgress));
                rect.anchoredPosition = _windowPosition + Vector2.down * (35f * (1f - windowProgress));
                _windowGroup.alpha = Mathf.Clamp01(windowProgress * 2f);
                if (_blurMaterial != null)
                {
                    var blurProgress = Mathf.SmoothStep(0f, 1f, Progress(elapsed, blurSeconds));
                    _blurMaterial.SetFloat(BlurBlend, blurProgress);
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            } while (elapsed < duration);

            rect.localScale = _windowScale;
            rect.anchoredPosition = _windowPosition;
            _windowGroup.alpha = 1f;
            if (_blurMaterial != null)
            {
                _blurMaterial.SetFloat(BlurBlend, 1f);
                // Once the crossfade is complete only the precomputed image needs sampling.
                _blurMaterial.DisableKeyword("BAKED_BACKGROUND_BLUR");
                _blurMaterial.EnableKeyword("STATIC_BAKED_BACKGROUND");
            }
        }

        private void PrepareBackgroundBlur()
        {
            if (_blurTexture != null && _blurTexture.IsCreated())
            {
                return;
            }

            // The shop is static. Evaluate the blur once at the size of its source texture.
            var source = background.sprite.texture;
            if (_blurTexture == null)
            {
                _blurTexture = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = "Storefront Blur",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false,
                    autoGenerateMips = false
                };
            }
            _blurTexture.Create();
            var wasStatic = _blurMaterial.IsKeywordEnabled("STATIC_BAKED_BACKGROUND");
            _blurMaterial.SetFloat(BlurRadius, _targetBlur);
            _blurMaterial.SetFloat("_RenderToTexture", 1f);
            _blurMaterial.DisableKeyword("BAKED_BACKGROUND_BLUR");
            _blurMaterial.DisableKeyword("STATIC_BAKED_BACKGROUND");
            var previous = RenderTexture.active;
            var previousSrgbWrite = GL.sRGBWrite;
            GL.sRGBWrite = false;
            RenderTexture.active = _blurTexture;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = previous;
            Graphics.Blit(source, _blurTexture, _blurMaterial, 0);
            GL.sRGBWrite = previousSrgbWrite;
            RenderTexture.active = previous;
            _blurMaterial.SetFloat("_RenderToTexture", 0f);
            _blurMaterial.SetTexture(BakedBlur, _blurTexture);
            _blurMaterial.EnableKeyword(wasStatic ? "STATIC_BAKED_BACKGROUND" : "BAKED_BACKGROUND_BLUR");
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && _blurTexture != null && !_blurTexture.IsCreated())
            {
                PrepareBackgroundBlur();
            }
        }

        public IEnumerator RevealPig(int emotion)
        {
            SetEmotion(emotion);
            _pigGroup.alpha = 0f;
            pig.gameObject.SetActive(true);
            GameAudioController.StartDialogueMusic();
            GameAudioController.Play(GameSound.DialogueEnter);
            var elapsed = 0f;
            while (elapsed < pigRevealSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                _pigGroup.alpha = Mathf.SmoothStep(0f, 1f, Progress(elapsed, pigRevealSeconds));
                yield return null;
            }

            _pigGroup.alpha = 1f;
        }

        public void AlignPublishedPigToFrame()
        {
            _alignPigToFrame = true;
        }

        public void SetEmotion(int emotion)
        {
            // Emotion numbers follow the artwork from left to right (starting at one).
            var sprite = emotionSprites[emotion - 1];
            if (sprite == null)
            {
                return;
            }

            // Keep the pig's body the same height even when an emotion extends sideways.
            var rect = pig.rectTransform;
            _currentEmotion = emotion;
            rect.sizeDelta = _pigSizeDelta;
            var originalAspect = _originalPigSprite.rect.width / _originalPigSprite.rect.height;
            var displayHeight = Mathf.Min(rect.rect.height, rect.rect.width / originalAspect);
            if (_alignPigToFrame)
            {
                // Calculate the same placement for all emotions and on all landscape aspect ratios.
                var parent = (RectTransform)rect.parent;
                var baseCenterX = parent.rect.xMin + parent.rect.width * (rect.anchorMin.x + rect.anchorMax.x) * 0.5f + _pigPosition.x;
                pig.sprite = sprite;
                PlacePigOnFrame(pig, dialogueWindow, parent, baseCenterX, displayHeight, emotion, publishedPigFrameOverlapPixels);
                _lastPigParentSize = parent.rect.size;
                return;
            }
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, displayHeight * sprite.rect.width / sprite.rect.height);
            // The waving pose extends to the left of the body. Compensate for its asymmetric sprite bounds.
            var centerOffsetPixels = emotion == 12 ? 6f : emotion == 11 ? -0.5f : 0f;
            rect.anchoredPosition = _pigPosition - Vector2.right * (centerOffsetPixels * displayHeight / sprite.rect.height);
            pig.sprite = sprite;
        }

        private void LateUpdate()
        {
            if (_alignPigToFrame && _currentEmotion > 0 && pig.gameObject.activeSelf &&
                ((RectTransform)pig.rectTransform.parent).rect.size != _lastPigParentSize)
                SetEmotion(_currentEmotion);
        }

        internal static void PlacePigOnFrame(Image pigImage, Image frame, RectTransform parent, float centerX,
            float height, int emotion, float overlapPixels = 0.5f)
        {
            var sprite = pigImage.sprite;
            if (sprite == null || frame.sprite == null || height <= 0f) return;
            var frameRect = frame.rectTransform;
            var frameBounds = frameRect.rect;
            var frameHeight = Mathf.Min(frameBounds.height, frameBounds.width * frame.sprite.rect.height / frame.sprite.rect.width);
            var frameCenter = parent.InverseTransformPoint(frameRect.TransformPoint(frameBounds.center));
            // The top horizontal rail begins four artwork pixels below the awning.
            var frameTop = frameCenter.y + frameHeight * 0.5f - 4f * frameHeight / frame.sprite.rect.height;
            var pixelSize = height / sprite.rect.height;
            var centerOffset = emotion == 12 ? 6f : emotion == 11 ? -0.5f : 0f;
            var rect = pigImage.rectTransform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, sprite.rect.width * pixelSize);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            var center = new Vector3(centerX - centerOffset * pixelSize,
                frameTop + height * 0.5f - pixelSize * overlapPixels, 0f);
            rect.position = parent.TransformPoint(center);
        }

        public IEnumerator Say(string line, bool waitForAdvance = true)
        {
            _advanceRequested = false;
            _advance.interactable = true;
            yield return DialogueTypewriter.Reveal(_message, line, charactersPerSecond, () => _advanceRequested);
            _advanceRequested = false;

            if (waitForAdvance)
            {
                while (!_advanceRequested)
                {
                    yield return null;
                }
            }

            _advanceRequested = false;
            _advance.interactable = false;
        }

        public IEnumerator Choose(params string[] choices)
        {
            _selectedAnswer = -1;
            // Answer slots are arranged from bottom to top in the scene.
            for (var index = 0; index < choices.Length; index++)
            {
                var choice = index;
                var button = _answers[index];
                var group = _answerGroups[index];
                var rect = answerOptions[index].rectTransform;
                var scale = rect.localScale;
                var position = rect.anchoredPosition;
                _answerLabels[index].text = choices[index];
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() =>
                {
                    if (_selectedAnswer < 0)
                    {
                        _selectedAnswer = choice;
                        GameAudioController.Play(GameSound.DialogueChoice);
                    }
                });
                button.interactable = false;
                group.alpha = 0f;
                rect.localScale = scale * 0.75f;
                rect.anchoredPosition = position + Vector2.right * 24f;
                button.gameObject.SetActive(true);

                var elapsed = 0f;
                while (elapsed < answerOpenSeconds)
                {
                    elapsed += Time.unscaledDeltaTime;
                    var progress = EaseOut(Progress(elapsed, answerOpenSeconds));
                    rect.localScale = Vector3.Lerp(scale * 0.75f, scale, progress);
                    rect.anchoredPosition = position + Vector2.right * (24f * (1f - progress));
                    group.alpha = progress;
                    yield return null;
                }

                rect.localScale = scale;
                rect.anchoredPosition = position;
                group.alpha = 1f;
                if (index < choices.Length - 1)
                {
                    yield return new WaitForSecondsRealtime(answerStaggerSeconds);
                }
            }

            foreach (var button in _answers)
            {
                button.interactable = button.gameObject.activeSelf;
            }

            while (_selectedAnswer < 0)
            {
                yield return null;
            }

            foreach (var button in _answers)
            {
                button.interactable = false;
                button.gameObject.SetActive(false);
            }
        }

        public void ShowIdle()
        {
            exitButton.gameObject.SetActive(true);
        }

        public void DisableInput()
        {
            GameAudioController.StopDialogueLetters();
            _door.interactable = false;
            _advance.interactable = false;
            exitButton.interactable = false;
            foreach (var button in _answers)
            {
                button.interactable = false;
            }
        }

        private static Button MakeButton(Image image, UnityAction action)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (action != null)
            {
                button.onClick.AddListener(action);
            }

            return button;
        }

        private TMP_Text CreateLabel(Image frame, string name, Vector2 min, Vector2 max,
            float fontSize, float minimumSize, Color color, TextAlignmentOptions alignment)
        {
            // Match the visible area of the aspect-preserving frame instead of its larger layout rect.
            var content = CreateRect(frame.rectTransform, "FrameContent", Vector2.zero, Vector2.one);
            var fitter = content.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = frame.sprite.rect.width / frame.sprite.rect.height;

            var rect = CreateRect(content, name, min, max);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = dialogueFont != null ? dialogueFont : TMP_Settings.defaultFontAsset;
            label.fontSize = fontSize;
            label.enableAutoSizing = true;
            label.fontSizeMin = minimumSize;
            label.fontSizeMax = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.richText = false;
            return label;
        }

        private static RectTransform CreateRect(RectTransform parent, string name, Vector2 min, Vector2 max)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.layer = parent.gameObject.layer;
            var rect = item.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static float Progress(float elapsed, float duration) => duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
        private static float EaseOut(float progress) => 1f - Mathf.Pow(1f - progress, 3f);

        private void OnDestroy()
        {
            if (_blurTexture != null)
            {
                _blurTexture.Release();
                Destroy(_blurTexture);
            }
            if (_blurMaterial != null)
            {
                Destroy(_blurMaterial);
            }
        }
    }
}
