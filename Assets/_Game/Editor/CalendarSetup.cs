using System;
using System.IO;
using LoveChronicle.Calendar;
using LoveChronicle.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LoveChronicle.Editor
{
    public static class CalendarSetup
    {
        private const string MainScenePath = "Assets/_Game/Scenes/Main.unity";
        private const string WindowPath = "Assets/ArtSource/UI/calendarywindowUIFINALE.png";
        private const string ButtonNormalPath = "Assets/ArtSource/UI/Buttons/buttonmainFINALEstatic.png";
        private const string ButtonPressedPath = "Assets/ArtSource/UI/Buttons/buttonmainFINALEpressed.png";
        private const string FontPath = GameFontSetup.SourceFontPath;
        private const string AutomaticRunKey = "LoveChronicle.CalendarSetup.AutomaticRunV1";

        private static readonly Color TextBrown = new Color32(91, 63, 47, 255);
        private static readonly Color NumberShadow = new Color(0.7924528f, 0.59572405f, 0.4672481f, 0.49019608f);
        private static readonly Color StatusCream = new Color32(255, 232, 190, 255);
        private static readonly Color OutlineBrown = new Color32(56, 35, 29, 230);

        [InitializeOnLoadMethod]
        private static void ScheduleAutomaticSetup()
        {
            EditorApplication.delayCall += TryRunAutomaticSetup;
        }

        [MenuItem("Tools/LoveChronicle/Настроить механику календаря")]
        public static void RunFromMenu()
        {
            RunSetup(true, true);
        }

        private static void TryRunAutomaticSetup()
        {
            if (SessionState.GetBool(AutomaticRunKey, false) ||
                EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                return;
            }

            SessionState.SetBool(AutomaticRunKey, true);
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(WindowPath) == null ||
                AssetDatabase.LoadAssetAtPath<Texture2D>(ButtonNormalPath) == null ||
                AssetDatabase.LoadAssetAtPath<Font>(FontPath) == null)
            {
                return;
            }

            RunSetup(false, false);
        }

        private static void RunSetup(bool showDialog, bool rebuildExisting)
        {
            try
            {
                ConfigureUiSprite(WindowPath);
                ConfigureUiSprite(ButtonNormalPath);
                ConfigureUiSprite(ButtonPressedPath);

                var fontAsset = LoadOrCreateFontAsset();
                var scene = OpenMainScene();
                var safeAreaRoot = FindSceneObject(scene, "SafeAreaRoot");
                if (safeAreaRoot == null)
                {
                    throw new InvalidOperationException("SafeAreaRoot не найден в Main Scene.");
                }

                var existingRoot = FindDirectChild(safeAreaRoot.transform, "CalendarRoot");
                if (existingRoot != null && !rebuildExisting)
                {
                    return;
                }

                if (existingRoot != null)
                {
                    Undo.DestroyObjectImmediate(existingRoot.gameObject);
                }

                var controller = BuildCalendarUi(safeAreaRoot.transform, fontAsset);
                ConfigureEventSystem(scene, controller.GetComponentInChildren<Button>(true).gameObject);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, MainScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log("LoveChronicle calendar setup completed: offline-first UI, daily check-in and 30-minute synchronization are configured.");
                if (showDialog)
                {
                    EditorUtility.DisplayDialog(
                        "LoveChronicle",
                        "Календарь настроен. Локальная отметка работает без сервера; API по умолчанию ожидается на http://127.0.0.1:5078.",
                        "OK");
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (showDialog)
                {
                    EditorUtility.DisplayDialog("LoveChronicle — ошибка", exception.Message, "OK");
                }
            }
        }

        private static Scene OpenMainScene()
        {
            var activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid() && activeScene.path == MainScenePath)
            {
                return activeScene;
            }

            return EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }

        private static CalendarController BuildCalendarUi(Transform safeAreaRoot, TMP_FontAsset fontAsset)
        {
            var calendarRoot = CreateUiObject("CalendarRoot", safeAreaRoot);
            var rootRect = calendarRoot.GetComponent<RectTransform>();
            Stretch(rootRect);

            var windowSprite = LoadSprite(WindowPath);
            var normalSprite = LoadSprite(ButtonNormalPath);
            var pressedSprite = LoadSprite(ButtonPressedPath);

            var window = CreateUiObject("CalendarWindow", calendarRoot.transform, typeof(CanvasRenderer), typeof(Image));
            var windowRect = window.GetComponent<RectTransform>();
            AnchorTop(windowRect, new Vector2(-48f, -520f), new Vector2(864f, 516f));
            var windowImage = window.GetComponent<Image>();
            windowImage.sprite = windowSprite;
            windowImage.type = Image.Type.Simple;
            windowImage.preserveAspect = true;
            windowImage.raycastTarget = false;

            var title = CreateText(
                "CalendarTitle",
                window.transform,
                fontAsset,
                "ОСТАЛОСЬ",
                68f,
                TextBrown,
                new Vector2(0f, 86f),
                new Vector2(720f, 96f),
                false);

            var slotViewport = CreateUiObject("SlotViewport", window.transform, typeof(RectMask2D));
            var slotViewportRect = slotViewport.GetComponent<RectTransform>();
            slotViewportRect.anchorMin = new Vector2(0.5f, 0.5f);
            slotViewportRect.anchorMax = new Vector2(0.5f, 0.5f);
            slotViewportRect.pivot = new Vector2(0.5f, 0.5f);
            slotViewportRect.anchoredPosition = new Vector2(0f, -14.25f);
            slotViewportRect.sizeDelta = new Vector2(720f, 222f);
            slotViewport.GetComponent<RectMask2D>().softness = new Vector2Int(0, 26);

            var daysShadow = CreateText(
                "RemainingDaysSHADOW",
                slotViewport.transform,
                fontAsset,
                "365",
                154f,
                NumberShadow,
                new Vector2(0f, -32.25f),
                new Vector2(720f, 184f),
                false);

            var days = CreateText(
                "RemainingDays",
                slotViewport.transform,
                fontAsset,
                "365",
                154f,
                TextBrown,
                new Vector2(0f, -19.75f),
                new Vector2(720f, 184f),
                false);
            daysShadow.overflowMode = TextOverflowModes.Overflow;
            days.overflowMode = TextOverflowModes.Overflow;
            daysShadow.rectTransform.localScale = Vector3.one * 1.3f;
            days.rectTransform.localScale = Vector3.one * 1.3f;

            var buttonObject = CreateUiObject("DailyCheckInButton", calendarRoot.transform, typeof(CanvasRenderer), typeof(Image), typeof(Button));
            var buttonRect = buttonObject.GetComponent<RectTransform>();
            AnchorTop(buttonRect, new Vector2(-48f, -1080f), new Vector2(256f, 128f));
            var buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.sprite = normalSprite;
            buttonImage.type = Image.Type.Simple;
            buttonImage.preserveAspect = true;
            buttonImage.raycastTarget = true;

            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;
            button.transition = Selectable.Transition.SpriteSwap;
            var spriteState = button.spriteState;
            spriteState.highlightedSprite = normalSprite;
            spriteState.selectedSprite = normalSprite;
            spriteState.pressedSprite = pressedSprite;
            spriteState.disabledSprite = normalSprite;
            button.spriteState = spriteState;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.72f, 0.72f, 0.72f, 0.9f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0f;
            button.colors = colors;
            buttonObject.AddComponent<PressableButtonAnimator>();

            var dailyStatus = CreateText(
                "DailyStatus",
                calendarRoot.transform,
                fontAsset,
                "НАЖМИ «ТЫК», ЧТОБЫ ОТМЕТИТЬ СЕГОДНЯ",
                34f,
                StatusCream,
                new Vector2(-48f, -1240f),
                new Vector2(930f, 58f),
                true);
            AnchorTop(dailyStatus.rectTransform, new Vector2(-48f, -1240f), new Vector2(930f, 58f));

            var syncStatus = CreateText(
                "SyncStatus",
                calendarRoot.transform,
                fontAsset,
                "ПОДКЛЮЧЕНИЕ К СЕРВЕРУ…",
                25f,
                StatusCream,
                new Vector2(-48f, -1305f),
                new Vector2(930f, 48f),
                true);
            AnchorTop(syncStatus.rectTransform, new Vector2(-48f, -1305f), new Vector2(930f, 48f));

            var controller = calendarRoot.AddComponent<CalendarController>();
            var serializedController = new SerializedObject(controller);
            serializedController.FindProperty("apiBaseUrl").stringValue = "http://127.0.0.1:5078";
            serializedController.FindProperty("profileId").stringValue = "wife";
            serializedController.FindProperty("initialRemainingDays").intValue = 365;
            serializedController.FindProperty("syncIntervalSeconds").floatValue = 1800f;
            serializedController.FindProperty("requestTimeoutSeconds").intValue = 12;
            serializedController.FindProperty("titleText").objectReferenceValue = title;
            serializedController.FindProperty("remainingDaysText").objectReferenceValue = days;
            serializedController.FindProperty("remainingDaysShadowText").objectReferenceValue = daysShadow;
            serializedController.FindProperty("dailyStatusText").objectReferenceValue = dailyStatus;
            serializedController.FindProperty("syncStatusText").objectReferenceValue = syncStatus;
            serializedController.FindProperty("checkInButton").objectReferenceValue = button;
            serializedController.FindProperty("slotDigitChangeSeconds").floatValue = 0.09f;
            serializedController.FindProperty("slotDigitStopSeconds").floatValue = 1.18f;
            serializedController.FindProperty("slotBounceSeconds").floatValue = 0.36f;
            serializedController.FindProperty("slotCelebrationDelaySeconds").floatValue = 0.5f;
            serializedController.FindProperty("slotCelebrationSeconds").floatValue = 2.2f;
            serializedController.FindProperty("slotParticleCount").intValue = 72;
            serializedController.FindProperty("slotParticleColor").colorValue = new Color32(255, 198, 65, 255);
            serializedController.ApplyModifiedPropertiesWithoutUndo();

            return controller;
        }

        private static TMP_Text CreateText(
            string name,
            Transform parent,
            TMP_FontAsset fontAsset,
            string value,
            float fontSize,
            Color color,
            Vector2 position,
            Vector2 size,
            bool addOutline)
        {
            var textObject = CreateUiObject(name, parent, typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            var text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = fontAsset;
            text.text = value;
            text.fontSize = fontSize;
            text.enableAutoSizing = false;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;

            if (addOutline)
            {
                var outline = textObject.AddComponent<Outline>();
                outline.effectColor = OutlineBrown;
                outline.effectDistance = new Vector2(2f, -2f);
                outline.useGraphicAlpha = true;
            }

            return text;
        }

        private static void ConfigureEventSystem(Scene scene, GameObject firstSelected)
        {
            var eventSystemObject = FindSceneObject(scene, "EventSystem");
            if (eventSystemObject == null)
            {
                eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(eventSystemObject, scene);
                Undo.RegisterCreatedObjectUndo(eventSystemObject, "Create calendar EventSystem");
            }

            var eventSystem = GetOrAddComponent<EventSystem>(eventSystemObject);
            eventSystem.firstSelectedGameObject = firstSelected;

            var legacyModule = eventSystemObject.GetComponent<StandaloneInputModule>();
            if (legacyModule != null)
            {
                Undo.DestroyObjectImmediate(legacyModule);
            }

            var inputModule = GetOrAddComponent<InputSystemUIInputModule>(eventSystemObject);
            inputModule.AssignDefaultActions();
        }

        private static TMP_FontAsset LoadOrCreateFontAsset()
        {
            return GameFontSetup.LoadOrCreateFontAsset();
        }

        private static void ConfigureUiSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                throw new FileNotFoundException("UI PNG не найден.", path);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            if (path == ButtonNormalPath || path == ButtonPressedPath)
            {
                importer.isReadable = true;
            }

            var androidSettings = importer.GetPlatformTextureSettings("Android");
            androidSettings.name = "Android";
            androidSettings.overridden = true;
            androidSettings.maxTextureSize = 2048;
            androidSettings.format = TextureImporterFormat.RGBA32;
            androidSettings.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(androidSettings);
            importer.SaveAndReimport();
        }

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
            {
                return sprite;
            }

            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (var asset in assets)
            {
                var candidate = asset as Sprite;
                if (candidate != null)
                {
                    return candidate;
                }
            }

            throw new InvalidOperationException("Sprite sub-asset не найден: " + path);
        }

        private static GameObject CreateUiObject(string name, Transform parent, params Type[] extraComponents)
        {
            var components = new Type[extraComponents.Length + 1];
            components[0] = typeof(RectTransform);
            Array.Copy(extraComponents, 0, components, 1, extraComponents.Length);
            var gameObject = new GameObject(name, components);
            gameObject.transform.SetParent(parent, false);
            gameObject.layer = LayerMask.NameToLayer("UI");
            Undo.RegisterCreatedObjectUndo(gameObject, "Create " + name);
            return gameObject;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        private static void AnchorTop(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static GameObject FindSceneObject(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var transforms = root.GetComponentsInChildren<Transform>(true);
                foreach (var item in transforms)
                {
                    if (item.name == name)
                    {
                        return item.gameObject;
                    }
                }
            }

            return null;
        }

        private static Transform FindDirectChild(Transform parent, string name)
        {
            for (var index = 0; index < parent.childCount; index++)
            {
                var child = parent.GetChild(index);
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }

        private static T GetOrAddComponent<T>(GameObject target) where T : Component
        {
            var component = target.GetComponent<T>();
            return component != null ? component : Undo.AddComponent<T>(target);
        }
    }
}
