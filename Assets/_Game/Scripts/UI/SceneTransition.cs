using System.Collections;
using LoveChronicle.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    public sealed class SceneTransition : MonoBehaviour
    {
        private const float WarningFadeSeconds = 1f;
        private const float WarningHoldSeconds = 1.5f;
        private const float BlackScreenHoldSeconds = 0.75f;
        private const float PostRotationHoldSeconds = 1f;
        private const float WarningPixelScale = 10f;
        private const float WarningSpriteGap = 6f;

        private static SceneTransition _active;
        private CanvasGroup _curtain;

        public static bool IsRunning => _active != null;

#if UNITY_EDITOR
        public static event System.Action<ScreenOrientation> EditorOrientationRequested;
#endif

        public static void Load(string sceneName, ScreenOrientation orientation, float fadeSeconds,
            Sprite rotationIcon, Sprite rotationMessage)
        {
            if (_active != null)
            {
                return;
            }

            if (!LoveChronicle.Loading.GameUpdateLoader.CanLoadScene(sceneName))
            {
                Debug.LogError($"Scene '{sceneName}' is missing from the build settings.");
                return;
            }

            var transition = CreateTransition();
            transition.StartCoroutine(transition.Run(sceneName, orientation, Mathf.Max(0f, fadeSeconds), rotationIcon, rotationMessage));
        }

        public static void ShowDialogueCooldown(string outcome, float fadeSeconds)
        {
            if (IsRunning)
            {
                return;
            }

            var transition = CreateTransition();
            var messages = outcome == WelcomeDialogueProgress.Offended
                ? new[] { "Свинка обиделась на тебя...", "Возвращайся позже" }
                : new[] { "Ты чо, ваще глупыш?", "Свинка ж сказала тебе зайти только через минуток 5", "Ну ка возвращайся обратно, хехе" };
            transition.StartCoroutine(transition.RunDialogueNotice(messages, Mathf.Max(0f, fadeSeconds)));
        }

        public static void ShowNoDialogue(float fadeSeconds)
        {
            if (IsRunning) return;
            var messages = new[]
            {
                "Свинка ещё спит, приходи позже",
                "Свинка думает, как бы начать диалог?",
                "Свинка занята, она принимает солнечные ванны"
            };
            var transition = CreateTransition();
            transition.StartCoroutine(transition.RunDialogueNotice(new[] { messages[Random.Range(0, messages.Length)] }, Mathf.Max(0f, fadeSeconds)));
        }

        private static SceneTransition CreateTransition()
        {
            var root = new GameObject("SceneTransition", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var curtainObject = new GameObject("BlackCurtain", typeof(RectTransform), typeof(Image));
            var curtainRect = curtainObject.GetComponent<RectTransform>();
            curtainRect.SetParent(root.transform, false);
            curtainRect.anchorMin = Vector2.zero;
            curtainRect.anchorMax = Vector2.one;
            curtainRect.offsetMin = Vector2.zero;
            curtainRect.offsetMax = Vector2.zero;
            curtainObject.GetComponent<Image>().color = Color.black;

            _active = root.AddComponent<SceneTransition>();
            _active._curtain = root.GetComponent<CanvasGroup>();
            _active._curtain.alpha = 0f;
            _active._curtain.blocksRaycasts = true;
            DontDestroyOnLoad(root);
            return _active;
        }

        private IEnumerator RunDialogueNotice(string[] messages, float fadeSeconds)
        {
            yield return FadeTo(_curtain, 1f, fadeSeconds);

            var messageObject = new GameObject("DialogueCooldownMessage", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = messageObject.GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.anchorMin = new Vector2(0.08f, 0.35f);
            rect.anchorMax = new Vector2(0.92f, 0.65f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            var text = messageObject.GetComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 52f;
            text.enableAutoSizing = true;
            text.fontSizeMin = 36f;
            text.fontSizeMax = 52f;
            text.raycastTarget = false;
            text.richText = false;

            foreach (var message in messages)
            {
                yield return DialogueTypewriter.Reveal(text, message, 34f);
                yield return new WaitForSecondsRealtime(1.6f);
            }

            messageObject.SetActive(false);
            yield return FadeTo(_curtain, 0f, fadeSeconds);
            Destroy(gameObject);
        }

        public static void SetOrientation(ScreenOrientation orientation)
        {
#if UNITY_EDITOR
            EditorOrientationRequested?.Invoke(orientation);
#elif UNITY_ANDROID || UNITY_IOS
            if (Screen.orientation != orientation)
            {
                Screen.orientation = orientation;
            }
#endif
        }

        private IEnumerator Run(string sceneName, ScreenOrientation orientation, float fadeSeconds,
            Sprite rotationIcon, Sprite rotationMessage)
        {
            var landscape = orientation == ScreenOrientation.LandscapeLeft || orientation == ScreenOrientation.LandscapeRight;
            var changesOrientation = (Screen.width > Screen.height) != landscape || (rotationIcon != null && rotationMessage != null);
            yield return FadeTo(_curtain, 1f, fadeSeconds, fadeBackgroundAudio: true);
            Canvas.ForceUpdateCanvases();
            yield return null;

            var warning = GameInterfaceSettings.RotationHintEnabled && rotationIcon != null && rotationMessage != null
                ? CreateRotationWarning(rotationIcon, rotationMessage)
                : null;
            var sceneLoad = LoveChronicle.Loading.GameUpdateLoader.LoadSceneAsync(sceneName);
            sceneLoad.allowSceneActivation = false;

            if (warning != null)
            {
                yield return FadeTo(warning, 1f, WarningFadeSeconds);
                yield return new WaitForSecondsRealtime(WarningHoldSeconds);
            }

            while (sceneLoad.progress < 0.9f)
            {
                yield return null;
            }

            if (warning != null)
            {
                yield return FadeTo(warning, 0f, WarningFadeSeconds);
                Destroy(warning.gameObject);
                yield return new WaitForSecondsRealtime(BlackScreenHoldSeconds);
            }

            SetOrientation(orientation);
#if UNITY_EDITOR || UNITY_ANDROID || UNITY_IOS
            var orientationDeadline = Time.realtimeSinceStartup + 3f;
            yield return WaitForOrientation(orientation, orientationDeadline);
#endif
            sceneLoad.allowSceneActivation = true;
            yield return sceneLoad;

#if UNITY_EDITOR || UNITY_ANDROID || UNITY_IOS
            yield return WaitForOrientation(orientation, orientationDeadline);
#endif

            // Keep the curtain opaque until the new scene and its canvas have been rendered.
            Canvas.ForceUpdateCanvases();
            yield return null;
            if (changesOrientation) yield return new WaitForSecondsRealtime(PostRotationHoldSeconds);
            yield return FadeTo(_curtain, 0f, fadeSeconds, fadeBackgroundAudio: true);
            Destroy(gameObject);
        }

#if UNITY_EDITOR || UNITY_ANDROID || UNITY_IOS
        private static IEnumerator WaitForOrientation(ScreenOrientation orientation, float deadline)
        {
            if (Application.isBatchMode)
            {
                yield break;
            }

            var landscape = orientation == ScreenOrientation.LandscapeLeft || orientation == ScreenOrientation.LandscapeRight;
            yield return null;
            while ((landscape ? Screen.width <= Screen.height : Screen.height <= Screen.width) &&
                   Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
        }
#endif

        private CanvasGroup CreateRotationWarning(Sprite icon, Sprite message)
        {
            if (icon == null || message == null)
            {
                Debug.LogWarning("LoveChronicle: rotation warning sprites are missing.");
                return null;
            }

            var warningObject = new GameObject("RotationWarning", typeof(RectTransform), typeof(CanvasGroup));
            var rect = warningObject.GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(Mathf.Max(icon.rect.width, message.rect.width),
                icon.rect.height + WarningSpriteGap + message.rect.height) * WarningPixelScale;

            CreateWarningSprite(rect, "RotatePhone", icon, message.rect.height + WarningSpriteGap);
            CreateWarningSprite(rect, "Message", message, 0f);

            var group = warningObject.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            return group;
        }

        private static void CreateWarningSprite(RectTransform parent, string name, Sprite sprite, float bottom)
        {
            var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = imageObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, bottom * WarningPixelScale);
            rect.sizeDelta = sprite.rect.size * WarningPixelScale;

            var image = imageObject.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        private static IEnumerator FadeTo(CanvasGroup group, float targetAlpha, float duration, bool fadeBackgroundAudio = false)
        {
            var startAlpha = group.alpha;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.SmoothStep(startAlpha, targetAlpha, elapsed / duration);
                if (fadeBackgroundAudio) GameAudioController.SetSceneVolume(1f - group.alpha);
                yield return null;
            }

            group.alpha = targetAlpha;
            if (fadeBackgroundAudio) GameAudioController.SetSceneVolume(1f - targetAlpha);
        }

        private void OnDestroy()
        {
            if (_active == this)
            {
                _active = null;
                GameAudioController.SetSceneVolume(1f);
            }
        }
    }
}
