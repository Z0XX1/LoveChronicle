using System.IO;
using System.Linq;
using LoveChronicle.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LoveChronicle.Editor
{
    [InitializeOnLoad]
    public static class Stage1Setup
    {
        private const string ScenePath = "Assets/_Game/Scenes/Main.unity";
        private const string LoadingScenePath = "Assets/_Game/Scenes/Loading.unity";
        private const string BackgroundPath = "Assets/ArtSource/UI/BG/summerbg.png";
        private const string LogoPath = "Assets/ArtSource/UI/logo/logoFINALEwithoutsummernosword.png";
        private const string AutomaticRunKey = "LoveChronicle.Stage1Setup.AutomaticRunV5";
        private const float BackgroundAspectRatio = 354f / 768f;
        private const float LogoWidth = 860f;
        private const float LogoAspectRatio = 498f / 195f;
        private const float LogoTopOffset = 100f;

        static Stage1Setup()
        {
            EditorApplication.delayCall += TryRunAutomaticSetup;
        }

        [MenuItem("Tools/LoveChronicle/Выполнить настройку этапа 1")]
        public static void RunFromMenu()
        {
            RunSetup(false);
        }

        public static void ExecuteFromCommandLine()
        {
            RunSetup(true);
        }

        private static void TryRunAutomaticSetup()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess() || IsSetupComplete())
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += TryRunAutomaticSetup;
                return;
            }

            if (SessionState.GetBool(AutomaticRunKey, false))
            {
                return;
            }

            SessionState.SetBool(AutomaticRunKey, true);
            RunSetup(true);
        }

        private static void RunSetup(bool silent)
        {
            if (IsSetupComplete())
            {
                if (!silent)
                {
                    Debug.Log("LoveChronicle: первоначальная настройка уже выполнена. Сцена Main существует.");
                }

                return;
            }

            ConfigureBackgroundImporter();
            ConfigureLogoImporter();
            ConfigurePlayerSettings();

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }

            var scene = LoadOrCreateMainScene();
            ConfigureMainScene(scene);
            LogoSwordSetup.ConfigureLogoSword();
            EditorSceneManager.SaveScene(scene, ScenePath);

            var startupScenes = AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingScenePath) != null
                ? new[]
                {
                    new EditorBuildSettingsScene(LoadingScenePath, true),
                    new EditorBuildSettingsScene(ScenePath, true)
                }
                : new[]
                {
                    new EditorBuildSettingsScene(ScenePath, true)
                };
            EditorBuildSettings.scenes = startupScenes.Concat(EditorBuildSettings.scenes.Where(existing =>
                startupScenes.All(startup => startup.path != existing.path))).ToArray();

            AssetDatabase.SaveAssets();
            Debug.Log("LoveChronicle setup completed: Android Portrait, static background and top-centered logo are configured.");

            if (!silent)
            {
                EditorUtility.DisplayDialog(
                    "LoveChronicle — этап 1",
                    "Настройка завершена. Открыта сцена Main со статичным фоном и логотипом.",
                    "OK");
            }
        }

        private static void ConfigureBackgroundImporter()
        {
            ConfigureSpriteImporter(BackgroundPath, "Не найден PNG-фон.");
        }

        private static void ConfigureLogoImporter()
        {
            ConfigureSpriteImporter(LogoPath, "Не найден PNG-логотип.");
        }

        private static void ConfigureSpriteImporter(string assetPath, string missingAssetMessage)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new FileNotFoundException(missingAssetMessage, assetPath);
            }

            var changed = false;
            changed |= SetIfDifferent(importer.textureType, TextureImporterType.Sprite, value => importer.textureType = value);
            changed |= SetIfDifferent(importer.filterMode, FilterMode.Point, value => importer.filterMode = value);
            changed |= SetIfDifferent(importer.mipmapEnabled, false, value => importer.mipmapEnabled = value);
            changed |= SetIfDifferent(importer.textureCompression, TextureImporterCompression.Uncompressed, value => importer.textureCompression = value);

            var androidSettings = importer.GetPlatformTextureSettings("Android");
            if (!androidSettings.overridden ||
                androidSettings.textureCompression != TextureImporterCompression.Uncompressed ||
                androidSettings.format != TextureImporterFormat.RGBA32)
            {
                androidSettings.overridden = true;
                androidSettings.textureCompression = TextureImporterCompression.Uncompressed;
                androidSettings.format = TextureImporterFormat.RGBA32;
                importer.SetPlatformTextureSettings(androidSettings);
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static bool SetIfDifferent<T>(T current, T desired, System.Action<T> setter)
        {
            if (Equals(current, desired))
            {
                return false;
            }

            setter(desired);
            return true;
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        }

        private static bool IsSetupComplete()
        {
            // The initial scene is already saved, regardless of which scene the editor currently has open.
            return AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null || File.Exists(ScenePath);
        }

        private static Scene LoadOrCreateMainScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            return EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static void ConfigureMainScene(Scene scene)
        {
            var cameraObject = FindRoot(scene, "Main Camera") ?? new GameObject("Main Camera", typeof(Camera));
            cameraObject.tag = "MainCamera";
            var camera = GetOrAddComponent<Camera>(cameraObject);
            GetOrAddComponent<AudioListener>(cameraObject);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.orthographic = true;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.transform.SetSiblingIndex(0);

            var canvasObject = FindRoot(scene, "Canvas") ?? new GameObject(
                "Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            var canvas = GetOrAddComponent<Canvas>(canvasObject);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = GetOrAddComponent<CanvasScaler>(canvasObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 2340f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            GetOrAddComponent<GraphicRaycaster>(canvasObject);
            canvasObject.transform.SetSiblingIndex(1);

            var backgroundTransform = FindDirectChild(canvasObject.transform, "Background") as RectTransform;
            if (backgroundTransform == null)
            {
                backgroundTransform = new GameObject(
                    "Background",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image),
                    typeof(AspectRatioFitter)).GetComponent<RectTransform>();
                backgroundTransform.SetParent(canvasObject.transform, false);
            }

            backgroundTransform.anchorMin = new Vector2(0.5f, 0.5f);
            backgroundTransform.anchorMax = new Vector2(0.5f, 0.5f);
            backgroundTransform.pivot = new Vector2(0.5f, 0.5f);
            backgroundTransform.anchoredPosition = Vector2.zero;
            backgroundTransform.sizeDelta = new Vector2(354f, 768f);
            backgroundTransform.SetSiblingIndex(0);

            var backgroundImage = GetOrAddComponent<Image>(backgroundTransform.gameObject);
            backgroundImage.sprite = LoadBackgroundSprite();
            backgroundImage.type = Image.Type.Simple;
            backgroundImage.color = Color.white;
            backgroundImage.raycastTarget = false;
            backgroundImage.maskable = false;

            var aspectFitter = GetOrAddComponent<AspectRatioFitter>(backgroundTransform.gameObject);
            aspectFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspectFitter.aspectRatio = BackgroundAspectRatio;

            var safeAreaTransform = FindDirectChild(canvasObject.transform, "SafeAreaRoot") as RectTransform;
            if (safeAreaTransform == null)
            {
                safeAreaTransform = new GameObject(
                    "SafeAreaRoot",
                    typeof(RectTransform),
                    typeof(SafeAreaFitter)).GetComponent<RectTransform>();
                safeAreaTransform.SetParent(canvasObject.transform, false);
            }

            safeAreaTransform.anchorMin = Vector2.zero;
            safeAreaTransform.anchorMax = Vector2.one;
            safeAreaTransform.offsetMin = Vector2.zero;
            safeAreaTransform.offsetMax = Vector2.zero;
            safeAreaTransform.SetSiblingIndex(1);
            GetOrAddComponent<SafeAreaFitter>(safeAreaTransform.gameObject);

            var logoTransform = FindDirectChild(safeAreaTransform, "Logo") as RectTransform;
            if (logoTransform == null)
            {
                logoTransform = new GameObject(
                    "Logo",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image)).GetComponent<RectTransform>();
                logoTransform.SetParent(safeAreaTransform, false);
            }

            logoTransform.anchorMin = new Vector2(0.5f, 1f);
            logoTransform.anchorMax = new Vector2(0.5f, 1f);
            logoTransform.pivot = new Vector2(0.5f, 1f);
            logoTransform.anchoredPosition = new Vector2(0f, -LogoTopOffset);
            logoTransform.sizeDelta = new Vector2(LogoWidth, LogoWidth / LogoAspectRatio);
            logoTransform.SetSiblingIndex(0);

            var logoImage = GetOrAddComponent<Image>(logoTransform.gameObject);
            logoImage.sprite = LoadLargestSprite(LogoPath, "PNG-логотип импортирован без Sprite sub-asset.");
            logoImage.type = Image.Type.Simple;
            logoImage.preserveAspect = true;
            logoImage.color = Color.white;
            logoImage.raycastTarget = false;
            logoImage.maskable = false;

            var eventSystemObject = FindRoot(scene, "EventSystem") ?? new GameObject(
                "EventSystem",
                typeof(EventSystem));
            GetOrAddComponent<EventSystem>(eventSystemObject);
            var legacyInputModule = eventSystemObject.GetComponent<StandaloneInputModule>();
            if (legacyInputModule != null)
            {
                Object.DestroyImmediate(legacyInputModule);
            }
            eventSystemObject.transform.SetSiblingIndex(2);

            Canvas.ForceUpdateCanvases();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Sprite LoadBackgroundSprite()
        {
            return LoadLargestSprite(BackgroundPath, "PNG-фон импортирован без Sprite sub-asset.");
        }

        private static Sprite LoadLargestSprite(string assetPath, string missingSpriteMessage)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderByDescending(sprite => sprite.rect.width * sprite.rect.height)
                .ToArray();

            if (sprites.Length == 0)
            {
                throw new FileNotFoundException(missingSpriteMessage, assetPath);
            }

            return sprites[0];
        }

        private static GameObject FindRoot(Scene scene, string objectName)
        {
            return scene.GetRootGameObjects().FirstOrDefault(root => root.name == objectName);
        }

        private static Transform FindDirectChild(Transform parent, string childName)
        {
            for (var index = 0; index < parent.childCount; index++)
            {
                var child = parent.GetChild(index);
                if (child.name == childName)
                {
                    return child;
                }
            }

            return null;
        }

        private static T GetOrAddComponent<T>(GameObject gameObject) where T : Component
        {
            var component = gameObject.GetComponent<T>();
            return component != null ? component : gameObject.AddComponent<T>();
        }
    }
}
