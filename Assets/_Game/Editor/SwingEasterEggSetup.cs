using System;
using System.Linq;
using LoveChronicle.Calendar;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LoveChronicle.Editor
{
    public static class SwingEasterEggSetup
    {
        private const string SwingAssetPath = "Assets/ArtSource/swing.png";
        private const float BackgroundToReferenceScale = 1080f / 390f;

        [MenuItem("Tools/LoveChronicle/Настроить пасхалку качелей")]
        public static void ConfigureSwingEasterEgg()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError("LoveChronicle: open the Main scene before configuring the swing.");
                return;
            }

            ConfigureTexture();
            var frames = LoadFrames();
            if (frames.Length != 24)
            {
                Debug.LogError("LoveChronicle: expected 24 swing frames, but found " + frames.Length + ".");
                return;
            }

            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("LoveChronicle: Canvas was not found in the active scene.");
                return;
            }

            var swingRoot = canvas.transform.Find("Swing");
            if (swingRoot == null)
            {
                var rootObject = new GameObject("Swing");
                Undo.RegisterCreatedObjectUndo(rootObject, "Create swing easter egg root");
                swingRoot = rootObject.transform;
                swingRoot.SetParent(canvas.transform, false);
                var background = canvas.transform.Find("Background");
                if (background != null)
                {
                    swingRoot.SetSiblingIndex(background.GetSiblingIndex() + 1);
                }
            }

            // This reproduces the exact position of the baked swing in the original
            // 390x843 background: centre (228, 455), scaled to the 1080x2340 canvas.
            Undo.RecordObject(swingRoot, "Position swing easter egg");
            swingRoot.localPosition = new Vector3(
                (228f - 195f) * BackgroundToReferenceScale,
                -(455f - 421.5f) * BackgroundToReferenceScale,
                0f);
            swingRoot.localRotation = Quaternion.identity;
            swingRoot.localScale = Vector3.one;
            swingRoot.gameObject.layer = LayerMask.NameToLayer("UI");

            DestroyGeneratedChild(swingRoot, "SwingVisual");
            DestroyGeneratedChild(swingRoot, "SwingHitbox");

            var visual = CreateUiChild("SwingVisual", swingRoot);
            var visualRect = visual.GetComponent<RectTransform>();
            visualRect.sizeDelta = new Vector2(
                28f * 3f * BackgroundToReferenceScale,
                52f * 3f * BackgroundToReferenceScale);
            var visualImage = visual.AddComponent<Image>();
            visualImage.sprite = frames[0];
            visualImage.preserveAspect = true;
            visualImage.raycastTarget = false;

            var hitbox = CreateUiChild("SwingHitbox", swingRoot);
            var hitboxRect = hitbox.GetComponent<RectTransform>();
            hitboxRect.sizeDelta = new Vector2(280f, 480f);
            var hitboxImage = hitbox.AddComponent<Image>();
            hitboxImage.color = new Color(1f, 1f, 1f, 0f);
            hitboxImage.raycastTarget = true;
            var hitboxButton = hitbox.AddComponent<Button>();
            hitboxButton.targetGraphic = hitboxImage;
            hitboxButton.transition = Selectable.Transition.None;
            hitboxButton.navigation = new Navigation { mode = Navigation.Mode.None };

            var controller = swingRoot.GetComponent<SwingEasterEggController>();
            if (controller == null)
            {
                controller = Undo.AddComponent<SwingEasterEggController>(swingRoot.gameObject);
            }

            var serializedController = new SerializedObject(controller);
            serializedController.FindProperty("secretId").stringValue = "secretSwing";
            serializedController.FindProperty("requiredClicks").intValue = 3;
            serializedController.FindProperty("maximumClickIntervalSeconds").floatValue = 3f;
            serializedController.FindProperty("framesPerSecond").floatValue = 12f;
            serializedController.FindProperty("swingImage").objectReferenceValue = visualImage;
            serializedController.FindProperty("clickArea").objectReferenceValue = hitboxButton;
            serializedController.FindProperty("progressController").objectReferenceValue =
                UnityEngine.Object.FindFirstObjectByType<CalendarController>();

            var framesProperty = serializedController.FindProperty("frames");
            framesProperty.arraySize = frames.Length;
            for (var index = 0; index < frames.Length; index++)
            {
                framesProperty.GetArrayElementAtIndex(index).objectReferenceValue = frames[index];
            }

            serializedController.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log("LoveChronicle swing easter egg configured: 3 clicks, 3-second interval, 24 looping frames.");
        }

        private static void ConfigureTexture()
        {
            var importer = AssetImporter.GetAtPath(SwingAssetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("Swing texture importer was not found at " + SwingAssetPath);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 2048;
            android.format = TextureImporterFormat.RGBA32;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
        }

        private static Sprite[] LoadFrames()
        {
            return AssetDatabase.LoadAllAssetsAtPath(SwingAssetPath)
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

        private static GameObject CreateUiChild(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            Undo.RegisterCreatedObjectUndo(child, "Create " + name);
            child.layer = LayerMask.NameToLayer("UI");
            child.transform.SetParent(parent, false);

            var rect = child.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one;
            return child;
        }

        private static void DestroyGeneratedChild(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null)
            {
                Undo.DestroyObjectImmediate(child.gameObject);
            }
        }
    }
}
