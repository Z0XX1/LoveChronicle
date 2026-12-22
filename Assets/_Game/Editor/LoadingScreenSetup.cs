using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using LoveChronicle.Loading;
using LoveChronicle.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace LoveChronicle.Editor
{
    [InitializeOnLoad]
    public static class LoadingScreenSetup
    {
        public const string LoadingScenePath = "Assets/_Game/Scenes/Loading.unity";

        private const string MainScenePath = "Assets/_Game/Scenes/Main.unity";
        private const string LoadBarPath = "Assets/ArtSource/Interactive/loadbar.png";
        private const string EndLoadSoundPath = "Assets/_Game/Sounds/LoadScene/endload.wav";
        private static readonly string[] LoadingTapSoundPaths =
        {
            "Assets/_Game/Sounds/LoadScene/LoadingTap/drop_003.wav",
            "Assets/_Game/Sounds/LoadScene/LoadingTap/drop_003.wav",
            "Assets/_Game/Sounds/LoadScene/LoadingTap/drop_003.wav",
            "Assets/_Game/Sounds/LoadScene/LoadingTap/drop_004.wav"
        };
        private const int FrameCount = 13;
        private const int FrameWidth = 41;
        private const int FrameHeight = 14;

        static LoadingScreenSetup()
        {
            EditorApplication.delayCall += TryConfigureAutomatically;
        }

        [MenuItem("Tools/LoveChronicle/Настроить экран загрузки")]
        public static void ConfigureLoadingScreen()
        {
            ConfigureLoadBarTexture();
            var frames = LoadFrames();
            if (frames.Length != FrameCount)
            {
                throw new InvalidOperationException(
                    "Ожидалось " + FrameCount + " кадров loadbar, найдено " + frames.Length + ".");
            }

            var fontAsset = LoadOrCreateFontAsset();
            var tapSounds = LoadTapSounds();
            var endLoadSound = AssetDatabase.LoadAssetAtPath<AudioClip>(EndLoadSoundPath)
                ?? throw new FileNotFoundException("Не найден звук завершения загрузки.", EndLoadSoundPath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildLoadingScene(scene, frames, fontAsset, tapSounds, endLoadSound);
            Directory.CreateDirectory(Path.GetDirectoryName(LoadingScenePath));
            EditorSceneManager.SaveScene(scene, LoadingScenePath);

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath) == null)
            {
                throw new FileNotFoundException("Основная сцена Main не найдена.", MainScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(LoadingScenePath, true),
                new EditorBuildSettingsScene(MainScenePath, true)
            };

            AssetDatabase.SaveAssets();
            Debug.Log(
                "LoveChronicle loading screen configured: 13 loadbar frames, Pix Cyrillic ASH Edition, " +
                "first-launch interaction and regular percentage sequence.");
        }

        [MenuItem("Tools/LoveChronicle/Сбросить мини-игру загрузки")]
        public static void ResetFirstLaunchMiniGame()
        {
            PlayerPrefs.DeleteKey("LoveChronicle.Loading.FirstLaunchCompleted.v1");
            PlayerPrefs.DeleteKey(LoadingScreenController.FirstLaunchCompletedKey);
            PlayerPrefs.Save();
            Debug.Log("LoveChronicle: первое прохождение экрана загрузки сброшено.");
        }

        public static void RenderFirstLaunchPreview()
        {
            var scene = EditorSceneManager.OpenScene(LoadingScenePath, OpenSceneMode.Single);
            var camera = scene.GetRootGameObjects()
                .Select(root => root.GetComponent<Camera>())
                .FirstOrDefault(component => component != null);
            var canvas = scene.GetRootGameObjects()
                .Select(root => root.GetComponent<Canvas>())
                .FirstOrDefault(component => component != null);
            if (camera == null || canvas == null)
            {
                throw new InvalidOperationException("Loading preview requires both Camera and Canvas.");
            }

            const int previewWidth = 540;
            const int previewHeight = 1170;
            var previousRenderMode = canvas.renderMode;
            var previousWorldCamera = canvas.worldCamera;
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var renderTexture = new RenderTexture(previewWidth, previewHeight, 24, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(previewWidth, previewHeight, TextureFormat.RGBA32, false);

            try
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                camera.targetTexture = renderTexture;
                foreach (var text in canvas.GetComponentsInChildren<TMP_Text>(true))
                {
                    text.ForceMeshUpdate();
                }

                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = renderTexture;
                texture.ReadPixels(new Rect(0f, 0f, previewWidth, previewHeight), 0, 0);
                texture.Apply(false, false);

                var projectRoot = Directory.GetParent(Application.dataPath)?.FullName
                    ?? throw new InvalidOperationException("Project root was not found.");
                var outputPath = Path.Combine(projectRoot, "Logs", "LoadingScreenPreview.png");
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                File.WriteAllBytes(outputPath, texture.EncodeToPNG());
                Debug.Log("LoveChronicle loading screen preview saved to " + outputPath);
            }
            finally
            {
                RenderTexture.active = previousActive;
                camera.targetTexture = previousTarget;
                canvas.renderMode = previousRenderMode;
                canvas.worldCamera = previousWorldCamera;
                UnityEngine.Object.DestroyImmediate(texture);
                renderTexture.Release();
                UnityEngine.Object.DestroyImmediate(renderTexture);
            }
        }

        public static void ConfigureAndRenderPreview()
        {
            ConfigureLoadingScreen();
            ValidateConfiguredScene();
            RenderFirstLaunchPreview();
        }

        public static void ValidateConfiguredScene()
        {
            var scene = EditorSceneManager.OpenScene(LoadingScenePath, OpenSceneMode.Single);
            var controller = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<LoadingScreenController>(true))
                .FirstOrDefault();
            if (controller == null)
            {
                throw new InvalidOperationException("LoadingScreenController was not found in Loading.unity.");
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var controllerType = typeof(LoadingScreenController);
            var frames = (Sprite[])controllerType.GetField("loadBarFrames", flags)?.GetValue(controller);
            var tapSounds = (AudioClip[])controllerType.GetField("loadingTapSounds", flags)?.GetValue(controller);
            var endLoadSound = (AudioClip)controllerType.GetField("endLoadSound", flags)?.GetValue(controller);
            var loadBarImage = (Image)controllerType.GetField("loadBarImage", flags)?.GetValue(controller);
            var requiredTaps = (int)(controllerType.GetField("requiredLoadBarTaps", flags)?.GetValue(controller) ?? 0);
            if (frames == null || frames.Length != FrameCount || loadBarImage == null || requiredTaps != 4 ||
                tapSounds == null || tapSounds.Length != 4 || tapSounds.Any(clip => clip == null))
            {
                throw new InvalidOperationException(
                    "Loading scene references, four tap sounds or the four-tap configuration are invalid.");
            }

            if (endLoadSound == null)
            {
                throw new InvalidOperationException("The endload completion sound is not assigned.");
            }

            var stallMethod = controllerType.GetMethod("InteractiveStallFrame", flags)
                ?? throw new MissingMethodException(controllerType.FullName, "InteractiveStallFrame");
            var tapMethod = controllerType.GetMethod("OnLoadBarTapped", flags)
                ?? throw new MissingMethodException(controllerType.FullName, "OnLoadBarTapped");
            var acceptingField = controllerType.GetField("_acceptingTaps", flags)
                ?? throw new MissingFieldException(controllerType.FullName, "_acceptingTaps");
            var tapCountField = controllerType.GetField("_tapCount", flags)
                ?? throw new MissingFieldException(controllerType.FullName, "_tapCount");
            var currentFrameField = controllerType.GetField("_currentFrame", flags)
                ?? throw new MissingFieldException(controllerType.FullName, "_currentFrame");

            var stallFrame = (int)stallMethod.Invoke(controller, null);
            if (stallFrame != 8)
            {
                throw new InvalidOperationException("The interactive loadbar must stop on frame 8, got " + stallFrame + ".");
            }

            acceptingField.SetValue(controller, true);
            tapCountField.SetValue(controller, 0);
            currentFrameField.SetValue(controller, stallFrame);
            loadBarImage.sprite = frames[stallFrame];

            for (var tap = 1; tap <= requiredTaps; tap++)
            {
                tapMethod.Invoke(controller, null);
                var actualFrame = (int)currentFrameField.GetValue(controller);
                var expectedFrame = stallFrame + tap;
                if (actualFrame != expectedFrame || loadBarImage.sprite != frames[expectedFrame])
                {
                    throw new InvalidOperationException(
                        "Tap " + tap + " should select loadbar_" + expectedFrame + ".");
                }
            }

            acceptingField.SetValue(controller, false);
            tapCountField.SetValue(controller, 0);
            currentFrameField.SetValue(controller, 0);
            loadBarImage.sprite = frames[0];
            EditorSceneManager.SaveScene(scene, LoadingScenePath);

            var buildScenes = EditorBuildSettings.scenes.Where(item => item.enabled).ToArray();
            if (buildScenes.Length < 2 ||
                buildScenes[0].path != LoadingScenePath ||
                buildScenes[1].path != MainScenePath)
            {
                throw new InvalidOperationException("Build Settings must start with Loading followed by Main.");
            }

            Debug.Log("LoveChronicle loading validation passed: stall frame 8, taps 9 -> 10 -> 11 -> 12.");
        }

        private static void TryConfigureAutomatically()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess() ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingScenePath) != null)
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += TryConfigureAutomatically;
                return;
            }

            if (SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogWarning(
                    "LoveChronicle loading screen was not configured automatically because the active scene has unsaved changes.");
                return;
            }

            try
            {
                ConfigureLoadingScreen();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void BuildLoadingScene(
            Scene scene,
            Sprite[] frames,
            TMP_FontAsset fontAsset,
            AudioClip[] tapSounds,
            AudioClip endLoadSound)
        {
            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.orthographic = true;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            var presentation = new GameObject(
                "LoadingPresentation",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster),
                typeof(CanvasGroup),
                typeof(LoadingScreenController));
            presentation.layer = LayerMask.NameToLayer("UI");

            var presentationRect = presentation.GetComponent<RectTransform>();
            presentationRect.localScale = Vector3.one;
            presentationRect.anchoredPosition = Vector2.zero;

            var canvas = presentation.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 1000;

            var scaler = presentation.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 2340f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;

            var canvasGroup = presentation.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

            var blackBackground = CreateImage("BlackBackground", presentation.transform);
            StretchAcrossParent(blackBackground.rectTransform);
            blackBackground.color = Color.black;
            blackBackground.raycastTarget = false;

            var safeAreaObject = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaFitter));
            safeAreaObject.layer = LayerMask.NameToLayer("UI");
            safeAreaObject.transform.SetParent(presentation.transform, false);
            var safeArea = safeAreaObject.GetComponent<RectTransform>();
            StretchAcrossParent(safeArea);

            var loadBar = CreateImage("LoadBar", safeArea);
            ConfigureCenteredRect(loadBar.rectTransform, Vector2.zero, new Vector2(574f, 196f));
            loadBar.sprite = frames[0];
            loadBar.color = Color.white;
            loadBar.type = Image.Type.Simple;
            loadBar.preserveAspect = true;
            loadBar.raycastTarget = false;

            var hitbox = CreateImage("LoadBarHitbox", safeArea);
            ConfigureCenteredRect(hitbox.rectTransform, Vector2.zero, new Vector2(720f, 330f));
            hitbox.color = new Color(1f, 1f, 1f, 0f);
            hitbox.raycastTarget = true;
            var loadBarButton = hitbox.gameObject.AddComponent<Button>();
            loadBarButton.targetGraphic = hitbox;
            loadBarButton.transition = Selectable.Transition.None;
            loadBarButton.interactable = false;

            var percentage = CreateText("LoadingPercentage", safeArea, fontAsset);
            ConfigureCenteredRect(percentage.rectTransform, new Vector2(0f, -165f), new Vector2(480f, 90f));
            percentage.text = "0%";
            percentage.fontSize = 46f;
            percentage.enableAutoSizing = false;
            percentage.alignment = TextAlignmentOptions.Center;
            percentage.textWrappingMode = TextWrappingModes.NoWrap;
            percentage.gameObject.SetActive(false);

            var message = CreateText("LoadingMessage", safeArea, fontAsset);
            ConfigureCenteredRect(message.rectTransform, new Vector2(0f, -150f), new Vector2(980f, 300f));
            message.text = "ПОДКЛЮЧЕНИЕ К СЕРВЕРУ...";
            message.fontSize = 46f;
            message.enableAutoSizing = true;
            message.fontSizeMin = 28f;
            message.fontSizeMax = 46f;
            message.lineSpacing = 28f;
            message.alignment = TextAlignmentOptions.Center;
            message.textWrappingMode = TextWrappingModes.Normal;
            message.overflowMode = TextOverflowModes.Overflow;

            var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
            var inputModule = eventSystemObject.AddComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();
            eventSystemObject.GetComponent<EventSystem>().firstSelectedGameObject = hitbox.gameObject;

            var controller = presentation.GetComponent<LoadingScreenController>();
            var serializedController = new SerializedObject(controller);
            serializedController.FindProperty("loadBarImage").objectReferenceValue = loadBar;
            serializedController.FindProperty("loadBarButton").objectReferenceValue = loadBarButton;
            serializedController.FindProperty("messageText").objectReferenceValue = message;
            serializedController.FindProperty("percentageText").objectReferenceValue = percentage;
            serializedController.FindProperty("presentationCanvasGroup").objectReferenceValue = canvasGroup;
            serializedController.FindProperty("blackBackgroundImage").objectReferenceValue = blackBackground;
            serializedController.FindProperty("mainSceneName").stringValue = "Main";
            serializedController.FindProperty("apiBaseUrl").stringValue = "http://127.0.0.1:5078";
            serializedController.FindProperty("enforceDeviceAuthorization").boolValue = false;
            serializedController.FindProperty("previewRegularLaunchInEditor").boolValue = false;

            var framesProperty = serializedController.FindProperty("loadBarFrames");
            framesProperty.arraySize = frames.Length;
            for (var index = 0; index < frames.Length; index++)
            {
                framesProperty.GetArrayElementAtIndex(index).objectReferenceValue = frames[index];
            }

            var tapSoundsProperty = serializedController.FindProperty("loadingTapSounds");
            tapSoundsProperty.arraySize = tapSounds.Length;
            for (var index = 0; index < tapSounds.Length; index++)
            {
                tapSoundsProperty.GetArrayElementAtIndex(index).objectReferenceValue = tapSounds[index];
            }

            serializedController.FindProperty("loadingTapVolume").floatValue = 0.5f;
            serializedController.FindProperty("endLoadSound").objectReferenceValue = endLoadSound;
            serializedController.FindProperty("endLoadVolume").floatValue = 0.5f;
            serializedController.FindProperty("completedPercentageColor").colorValue = new Color(0.25f, 1f, 0.42f, 1f);
            serializedController.FindProperty("completionCelebrationSeconds").floatValue = 1.1f;
            serializedController.FindProperty("completionStarCount").intValue = 8;
            serializedController.FindProperty("loadingUiFadeInSeconds").floatValue = 0.5f;
            serializedController.FindProperty("loadingLabelFrameSeconds").floatValue = 0.16f;
            serializedController.FindProperty("firstLaunchDrainDelaySeconds").floatValue = 1f;
            serializedController.FindProperty("firstLaunchDrainStepSeconds").floatValue = 0.75f;
            serializedController.FindProperty("lastSegmentBlinkSeconds").floatValue = 0.35f;
            serializedController.FindProperty("loadingContentFadeSeconds").floatValue = 0.75f;
            serializedController.FindProperty("transitionPauseSeconds").floatValue = 0f;
            serializedController.FindProperty("sceneFadeSeconds").floatValue = 2f;

            serializedController.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static AudioClip[] LoadTapSounds()
        {
            var clips = LoadingTapSoundPaths
                .Select(path => AssetDatabase.LoadAssetAtPath<AudioClip>(path))
                .ToArray();
            if (clips.Any(clip => clip == null))
            {
                throw new FileNotFoundException("Не найдены все четыре звука LoadingTap.");
            }

            return clips;
        }

        private static void ConfigureLoadBarTexture()
        {
            var importer = AssetImporter.GetAtPath(LoadBarPath) as TextureImporter;
            if (importer == null)
            {
                throw new FileNotFoundException("loadbar.png не найден.", LoadBarPath);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);

            var android = importer.GetPlatformTextureSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = 2048;
            android.format = TextureImporterFormat.RGBA32;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            var existingFrames = dataProvider.GetSpriteRects()
                .Where(rect => rect != null)
                .GroupBy(rect => rect.name)
                .ToDictionary(group => group.Key, group => group.First().spriteID);
            var spriteRects = new SpriteRect[FrameCount];
            var namePairs = new List<SpriteNameFileIdPair>(FrameCount);

            for (var index = 0; index < FrameCount; index++)
            {
                var name = "loadbar_" + index;
                var spriteId = existingFrames.TryGetValue(name, out var existingId)
                    ? existingId
                    : GUID.Generate();
                spriteRects[index] = new SpriteRect
                {
                    name = name,
                    rect = new Rect(index * FrameWidth, 0f, FrameWidth, FrameHeight),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    border = Vector4.zero,
                    spriteID = spriteId
                };
                namePairs.Add(new SpriteNameFileIdPair(name, spriteId));
            }

            dataProvider.SetSpriteRects(spriteRects);
            var nameProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            nameProvider?.SetNameFileIdPairs(namePairs);
            dataProvider.Apply();
            AssetDatabase.ImportAsset(LoadBarPath, ImportAssetOptions.ForceUpdate);
        }

        private static Sprite[] LoadFrames()
        {
            return AssetDatabase.LoadAllAssetsAtPath(LoadBarPath)
                .OfType<Sprite>()
                .OrderBy(sprite => FrameIndex(sprite.name))
                .ToArray();
        }

        private static int FrameIndex(string spriteName)
        {
            var separator = spriteName.LastIndexOf('_');
            return separator >= 0 && int.TryParse(spriteName[(separator + 1)..], out var index)
                ? index
                : int.MaxValue;
        }

        private static TMP_FontAsset LoadOrCreateFontAsset()
        {
            return GameFontSetup.LoadOrCreateFontAsset();
        }

        private static Image CreateImage(string name, Transform parent)
        {
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gameObject.layer = LayerMask.NameToLayer("UI");
            gameObject.transform.SetParent(parent, false);
            return gameObject.GetComponent<Image>();
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, TMP_FontAsset fontAsset)
        {
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            gameObject.layer = LayerMask.NameToLayer("UI");
            gameObject.transform.SetParent(parent, false);
            var text = gameObject.GetComponent<TextMeshProUGUI>();
            text.font = fontAsset;
            text.color = Color.white;
            text.raycastTarget = false;
            text.margin = Vector4.zero;
            return text;
        }

        private static void ConfigureCenteredRect(RectTransform rect, Vector2 anchoredPosition, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static void StretchAcrossParent(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.localScale = Vector3.one;
        }
    }
}
