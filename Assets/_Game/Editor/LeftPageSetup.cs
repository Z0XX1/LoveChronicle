using System;
using System.IO;
using System.Linq;
using LoveChronicle.Calendar;
using LoveChronicle.Diary;
using LoveChronicle.UI;
using LoveChronicle.Weather;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LoveChronicle.Editor
{
    public static class LeftPageSetup
    {
        private const string MainScenePath = "Assets/_Game/Scenes/Main.unity";
        private const string HandleSpritePath = "Assets/ArtSource/Interactive/losayotestanim.png";
        private const string BookBackgroundPath = "Assets/ArtSource/UI/BG/bookbgwinterdefault.png";
        private const string ScrollArrowPath = "Assets/ArtSource/UI/arrowscroll.png";
        private const string TitleAlphabetPath = "Assets/ArtSource/Fonts/myfont.png";
        private const string RequestFileName = "LoveChronicle.SetupLeftPage.request";

        [InitializeOnLoadMethod]
        private static void ScheduleRequestedSetup()
        {
            EditorApplication.delayCall += TryRunRequestedSetup;
        }

        [MenuItem("Tools/LoveChronicle/Настроить перелистывание влево")]
        public static void RunFromMenu()
        {
            ConfigureLeftPage();
        }

        private static void TryRunRequestedSetup()
        {
            var requestPath = GetRequestPath();
            if (!File.Exists(requestPath))
            {
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryRunRequestedSetup;
                return;
            }

            try
            {
                ConfigureLeftPage();
                File.Delete(requestPath);
                Debug.Log("LoveChronicle: перелистывание на левую страницу настроено.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void ConfigureLeftPage()
        {
            ConfigureUiSprite(HandleSpritePath);
            ConfigureUiSprite(BookBackgroundPath);
            ConfigureUiSprite(ScrollArrowPath);
            var handleFrames = AssetDatabase.LoadAllAssetsAtPath(HandleSpritePath)
                .OfType<Sprite>()
                .OrderBy(sprite => sprite.rect.x)
                .ToArray();
            if (handleFrames.Length == 0)
            {
                throw new InvalidOperationException("Не найдены кадры losayotestanim.");
            }

            var bookSprite = LoadSprite(BookBackgroundPath);

            var scene = SceneManager.GetSceneByPath(MainScenePath);
            var openedForSetup = !scene.IsValid() || !scene.isLoaded;
            if (openedForSetup)
            {
                scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Additive);
            }

            try
            {
                var safeAreaRoot = FindSceneObject(scene, "SafeAreaRoot")
                    ?? throw new InvalidOperationException("SafeAreaRoot не найден в Main.unity.");
                var canvas = safeAreaRoot.GetComponentInParent<Canvas>()
                    ?? throw new InvalidOperationException("Canvas не найден в Main.unity.");
                var canvasTransform = canvas.transform;

                UnwrapLegacyMainPage(safeAreaRoot.transform);
                DestroyDirectChild(safeAreaRoot.transform, "LeftMechanicPage");
                DestroyDirectChild(canvasTransform, "LeftMechanicPage");

                var mainPage = FindDirectChild(canvasTransform, "MainPage");
                if (mainPage == null)
                {
                    var mainPageObject = new GameObject("MainPage", typeof(RectTransform));
                    mainPageObject.layer = LayerMask.NameToLayer("UI");
                    mainPageObject.transform.SetParent(canvasTransform, false);
                    mainPage = mainPageObject.transform;

                    var mainPageRect = mainPageObject.GetComponent<RectTransform>();
                    mainPageRect.anchorMin = Vector2.zero;
                    mainPageRect.anchorMax = Vector2.one;
                    mainPageRect.pivot = new Vector2(0.5f, 0.5f);
                    mainPageRect.offsetMin = Vector2.zero;
                    mainPageRect.offsetMax = Vector2.zero;
                }

                MoveMainContentToPage(canvasTransform, mainPage, safeAreaRoot.transform);
                mainPage.SetSiblingIndex(0);
                DestroyDirectChild(mainPage, "losyao");

                var pageObject = new GameObject(
                    "LeftMechanicPage",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image),
                    typeof(PageDragSurface));
                pageObject.layer = LayerMask.NameToLayer("UI");
                pageObject.transform.SetParent(canvasTransform, false);
                pageObject.transform.SetAsLastSibling();

                var pageRect = pageObject.GetComponent<RectTransform>();
                pageRect.anchorMin = new Vector2(-1f, 0f);
                pageRect.anchorMax = new Vector2(0f, 1f);
                pageRect.pivot = new Vector2(1f, 0.5f);
                pageRect.anchoredPosition = Vector2.zero;
                pageRect.sizeDelta = Vector2.zero;

                var pageImage = pageObject.GetComponent<Image>();
                pageImage.color = new Color32(34, 32, 53, 255);
                pageImage.raycastTarget = true;
                var bookBackground = AddBookBackground(pageRect, bookSprite);
                var weather = mainPage.GetComponent<WeatherController>();
                if (weather != null)
                {
                    var serializedWeather = new SerializedObject(weather);
                    serializedWeather.FindProperty("bookBackground").objectReferenceValue = bookBackground;
                    serializedWeather.ApplyModifiedPropertiesWithoutUndo();
                }

                var handleObject = new GameObject(
                    "LosyaoDragHandle",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image),
                    typeof(LeftPageSlider));
                handleObject.layer = LayerMask.NameToLayer("UI");
                handleObject.transform.SetParent(pageObject.transform, false);

                var handleRect = handleObject.GetComponent<RectTransform>();
                handleRect.anchorMin = new Vector2(1f, 0.5f);
                handleRect.anchorMax = new Vector2(1f, 0.5f);
                handleRect.pivot = new Vector2(0f, 0.5f);
                handleRect.anchoredPosition = Vector2.zero;
                handleRect.sizeDelta = new Vector2(200f, 240f);

                var hitboxImage = handleObject.GetComponent<Image>();
                hitboxImage.color = new Color(1f, 1f, 1f, 0.001f);
                hitboxImage.raycastTarget = true;

                var visualObject = new GameObject(
                    "losyao",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image),
                    typeof(PeriodicSpriteAnimator));
                visualObject.layer = LayerMask.NameToLayer("UI");
                visualObject.transform.SetParent(mainPage, false);

                var visualRect = visualObject.GetComponent<RectTransform>();
                visualRect.anchorMin = new Vector2(0f, 0.5f);
                visualRect.anchorMax = new Vector2(0f, 0.5f);
                visualRect.pivot = new Vector2(0.5f, 0.5f);
                var restFrame = handleFrames[handleFrames.Length - 1];
                var visualSize = restFrame.rect.size * 8f;
                visualRect.anchoredPosition = new Vector2(visualSize.x / 2f, 0f);
                visualRect.sizeDelta = visualSize;

                var visualImage = visualObject.GetComponent<Image>();
                visualImage.sprite = restFrame;
                visualImage.type = Image.Type.Simple;
                visualImage.preserveAspect = true;
                visualImage.raycastTarget = false;

                var animator = visualObject.GetComponent<PeriodicSpriteAnimator>();
                var serializedAnimator = new SerializedObject(animator);
                serializedAnimator.FindProperty("targetImage").objectReferenceValue = visualImage;
                var serializedFrames = serializedAnimator.FindProperty("frames");
                serializedFrames.arraySize = handleFrames.Length;
                for (var index = 0; index < handleFrames.Length; index++)
                {
                    serializedFrames.GetArrayElementAtIndex(index).objectReferenceValue = handleFrames[index];
                }

                serializedAnimator.ApplyModifiedPropertiesWithoutUndo();

                var slider = handleObject.GetComponent<LeftPageSlider>();
                var serializedSlider = new SerializedObject(slider);
                serializedSlider.FindProperty("page").objectReferenceValue = pageRect;
                serializedSlider.FindProperty("mainPage").objectReferenceValue = mainPage.GetComponent<RectTransform>();
                serializedSlider.FindProperty("handle").objectReferenceValue = handleRect;
                serializedSlider.FindProperty("handleVisual").objectReferenceValue = visualRect;
                serializedSlider.FindProperty("manualPullFraction").floatValue = 0.6f;
                serializedSlider.FindProperty("openThreshold").floatValue = 0.42f;
                serializedSlider.FindProperty("flickVelocity").floatValue = 650f;
                serializedSlider.FindProperty("settleDuration").floatValue = 0.34f;
                serializedSlider.ApplyModifiedPropertiesWithoutUndo();

                var dragSurface = pageObject.GetComponent<PageDragSurface>();
                var serializedDragSurface = new SerializedObject(dragSurface);
                serializedDragSurface.FindProperty("slider").objectReferenceValue = slider;
                serializedDragSurface.FindProperty("minimumStartXNormalized").floatValue = 0.65f;
                serializedDragSurface.ApplyModifiedPropertiesWithoutUndo();

                var diary = pageObject.AddComponent<DiaryController>();
                var serializedDiary = new SerializedObject(diary);
                serializedDiary.FindProperty("font").objectReferenceValue = GameFontSetup.LoadOrCreateFontAsset();
                serializedDiary.FindProperty("entryFont").objectReferenceValue = GameFontSetup.LoadOrCreateEntryFontAsset();
                serializedDiary.FindProperty("calendar").objectReferenceValue = mainPage.GetComponentInChildren<CalendarController>(true);
                serializedDiary.FindProperty("pageSurface").objectReferenceValue = dragSurface;
                serializedDiary.FindProperty("scrollArrow").objectReferenceValue = LoadSprite(ScrollArrowPath);
                serializedDiary.FindProperty("titleAlphabet").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(TitleAlphabetPath);
                serializedDiary.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, MainScenePath);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (openedForSetup && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void ConfigureUiSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter
                ?? throw new FileNotFoundException("Не найден спрайт losyao.", path);
            if (importer.textureType == TextureImporterType.Sprite &&
                importer.spriteImportMode == SpriteImportMode.Multiple &&
                !importer.mipmapEnabled &&
                importer.filterMode == FilterMode.Point &&
                importer.wrapMode == TextureWrapMode.Clamp &&
                importer.textureCompression == TextureImporterCompression.Uncompressed)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static Image AddBookBackground(RectTransform page, Sprite sprite)
        {
            var viewportObject = new GameObject("BookBackgroundViewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObject.layer = page.gameObject.layer;
            var viewport = viewportObject.GetComponent<RectTransform>();
            viewport.SetParent(page, false);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;

            var backgroundObject = new GameObject("BookBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            backgroundObject.layer = page.gameObject.layer;
            var background = backgroundObject.GetComponent<RectTransform>();
            background.SetParent(viewport, false);
            background.anchorMin = Vector2.zero;
            background.anchorMax = Vector2.one;
            background.offsetMin = Vector2.zero;
            background.offsetMax = Vector2.zero;

            var image = backgroundObject.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.preserveAspect = false;
            return image;
        }

        private static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
            {
                return sprite;
            }

            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Sprite candidate)
                {
                    return candidate;
                }
            }

            throw new InvalidOperationException("Не удалось загрузить спрайт " + path + ".");
        }

        private static GameObject FindSceneObject(Scene scene, string objectName)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var item in root.GetComponentsInChildren<Transform>(true))
                {
                    if (item.name == objectName)
                    {
                        return item.gameObject;
                    }
                }
            }

            return null;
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

        private static void MoveMainContentToPage(
            Transform canvasTransform,
            Transform mainPage,
            Transform safeAreaRoot)
        {
            var mainContentNames = new[] { "Background", "Swing" };
            foreach (var contentName in mainContentNames)
            {
                var child = FindDirectChild(canvasTransform, contentName);
                if (child != null)
                {
                    child.SetParent(mainPage, false);
                }
            }

            if (safeAreaRoot.parent == canvasTransform)
            {
                safeAreaRoot.SetParent(mainPage, false);
            }
        }

        private static void UnwrapLegacyMainPage(Transform safeAreaRoot)
        {
            var legacyMainPage = FindDirectChild(safeAreaRoot, "MainPage");
            if (legacyMainPage == null)
            {
                return;
            }

            while (legacyMainPage.childCount > 0)
            {
                legacyMainPage.GetChild(0).SetParent(safeAreaRoot, false);
            }

            UnityEngine.Object.DestroyImmediate(legacyMainPage.gameObject);
        }

        private static void DestroyDirectChild(Transform parent, string childName)
        {
            var child = FindDirectChild(parent, childName);
            if (child != null)
            {
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        private static string GetRequestPath()
        {
            var projectRoot = Directory.GetParent(Application.dataPath)?.FullName
                ?? throw new InvalidOperationException("Не найден корень проекта.");
            return Path.Combine(projectRoot, "Library", RequestFileName);
        }
    }
}
