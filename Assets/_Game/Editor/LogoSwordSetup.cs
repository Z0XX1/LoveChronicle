using System;
using System.Linq;
using LoveChronicle.UI;
using LoveChronicle.Weather;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LoveChronicle.Editor
{
    public static class LogoSwordSetup
    {
        private const string SwordAssetPath = "Assets/ArtSource/UI/logo/swordOlogo.png";
        private const string WinterLogoPath = "Assets/ArtSource/UI/logo/swordOlogowinter.png";
        private const string SummerLogoPath = "Assets/ArtSource/UI/logo/logoFINALEwithoutsummernosword.png";
        private const float OriginalLogoWidth = 498f;
        private const float OriginalLogoHeight = 195f;
        private const float SwordFrameWidth = 21f;
        private const float SwordFrameHeight = 65f;
        private const float SwordPixelScaleInLogo = 3f;
        private const float SwordCenterXInLogo = 205.5f;

        [MenuItem("Tools/LoveChronicle/Настроить анимацию меча")]
        public static void ConfigureLogoSword()
        {
            ConfigureTexture();
            var frames = LoadFrames();
            if (frames.Length != 10)
            {
                Debug.LogError("LoveChronicle: expected 10 logo sword frames, but found " + frames.Length + ".");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            var logo = FindSceneObject(scene, "Logo");
            if (logo == null || logo.GetComponent<RectTransform>() == null)
            {
                Debug.LogError("LoveChronicle: UI object Logo was not found in the active scene.");
                return;
            }

            var previousSword = logo.transform.Find("LogoSword");
            var previousAnimator = previousSword != null ? previousSword.GetComponent<LogoSwordAnimator>() : null;
            var previousSettings = previousAnimator != null ? new SerializedObject(previousAnimator) : null;
            var interval = previousSettings != null ? previousSettings.FindProperty("animationIntervalSeconds").floatValue : 10f;
            var fps = previousSettings != null ? previousSettings.FindProperty("framesPerSecond").floatValue : 12f;
            if (previousSword != null)
            {
                Undo.DestroyObjectImmediate(previousSword.gameObject);
            }

            var swordObject = new GameObject(
                "LogoSword",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(LogoSwordAnimator));
            Undo.RegisterCreatedObjectUndo(swordObject, "Create animated logo sword");
            swordObject.layer = LayerMask.NameToLayer("UI");
            swordObject.transform.SetParent(logo.transform, false);
            swordObject.transform.SetAsLastSibling();

            var logoRect = logo.GetComponent<RectTransform>();
            var contentScale = Mathf.Min(
                logoRect.rect.width / OriginalLogoWidth,
                logoRect.rect.height / OriginalLogoHeight);

            var swordRect = swordObject.GetComponent<RectTransform>();
            swordRect.anchorMin = new Vector2(0.5f, 0.5f);
            swordRect.anchorMax = new Vector2(0.5f, 0.5f);
            swordRect.pivot = new Vector2(0.5f, 0.5f);
            swordRect.anchoredPosition = new Vector2(
                (SwordCenterXInLogo - OriginalLogoWidth * 0.5f) * contentScale,
                0f);
            swordRect.sizeDelta = new Vector2(
                SwordFrameWidth * SwordPixelScaleInLogo * contentScale,
                SwordFrameHeight * SwordPixelScaleInLogo * contentScale);
            swordRect.localScale = Vector3.one;

            var swordImage = swordObject.GetComponent<Image>();
            swordImage.sprite = frames[0];
            swordImage.type = Image.Type.Simple;
            swordImage.preserveAspect = true;
            swordImage.raycastTarget = false;
            swordImage.maskable = false;

            var animator = swordObject.GetComponent<LogoSwordAnimator>();
            var serializedAnimator = new SerializedObject(animator);
            serializedAnimator.FindProperty("swordImage").objectReferenceValue = swordImage;
            serializedAnimator.FindProperty("animationIntervalSeconds").floatValue = interval;
            serializedAnimator.FindProperty("framesPerSecond").floatValue = fps;
            var logoImage = logo.GetComponent<Image>();
            var summerLogo = AssetDatabase.LoadAssetAtPath<Sprite>(SummerLogoPath);
            var winterFrames = AssetDatabase.LoadAllAssetsAtPath(WinterLogoPath).OfType<Sprite>()
                .OrderBy(sprite => FrameIndex(sprite.name)).ToArray();
            serializedAnimator.FindProperty("logoImage").objectReferenceValue = logoImage;
            serializedAnimator.FindProperty("summerLogo").objectReferenceValue = summerLogo;
            var winterFramesProperty = serializedAnimator.FindProperty("winterFrames");
            winterFramesProperty.arraySize = winterFrames.Length;
            for (var index = 0; index < winterFrames.Length; index++)
            {
                winterFramesProperty.GetArrayElementAtIndex(index).objectReferenceValue = winterFrames[index];
            }

            var framesProperty = serializedAnimator.FindProperty("frames");
            framesProperty.arraySize = frames.Length;
            for (var index = 0; index < frames.Length; index++)
            {
                framesProperty.GetArrayElementAtIndex(index).objectReferenceValue = frames[index];
            }

            serializedAnimator.ApplyModifiedPropertiesWithoutUndo();
            swordImage.enabled = !(winterFrames.Length > 0 && logoImage != null && logoImage.sprite == winterFrames[winterFrames.Length - 1]);
            var weather = FindSceneObject(scene, "MainPage")?.GetComponent<WeatherController>();
            if (weather != null)
            {
                var serializedWeather = new SerializedObject(weather);
                serializedWeather.FindProperty("seasonalLogo").objectReferenceValue = animator;
                serializedWeather.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(animator);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log("LoveChronicle animated logo sword configured: 10 frames, 12 FPS, one shine every 10 seconds.");
        }

        private static void ConfigureTexture()
        {
            var importer = AssetImporter.GetAtPath(SwordAssetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("Sword texture importer was not found at " + SwordAssetPath);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var android = importer.GetPlatformTextureSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = 2048;
            android.format = TextureImporterFormat.RGBA32;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
        }

        private static Sprite[] LoadFrames()
        {
            return AssetDatabase.LoadAllAssetsAtPath(SwordAssetPath)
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

        private static GameObject FindSceneObject(Scene scene, string objectName)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var match = FindInHierarchy(root.transform, objectName);
                if (match != null)
                {
                    return match.gameObject;
                }
            }

            return null;
        }

        private static Transform FindInHierarchy(Transform current, string objectName)
        {
            if (string.Equals(current.name, objectName, StringComparison.Ordinal))
            {
                return current;
            }

            for (var index = 0; index < current.childCount; index++)
            {
                var match = FindInHierarchy(current.GetChild(index), objectName);
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }
    }
}
