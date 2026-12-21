using System;
using System.IO;
using LoveChronicle.Calendar;
using LoveChronicle.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LoveChronicle.Editor
{
    public static class MainMenuButtonsSetup
    {
        private const string MainScenePath = "Assets/_Game/Scenes/Main.unity";
        private const string RequestFileName = "LoveChronicle.SetupMainMenu.request";
        private const float ButtonSize = 128f;
        private const float RowTop = -1880f;

        private static readonly ButtonDefinition[] Buttons =
        {
            new ButtonDefinition(
                "SecretButton",
                -360f,
                "Assets/ArtSource/UI/Buttons/buttonsecretFINALEbreaked.png",
                "Assets/ArtSource/UI/Buttons/buttonsecretFINALEbreaked.png"),
            new ButtonDefinition(
                "MinigamesButton",
                360f,
                "Assets/ArtSource/UI/Buttons/buttonminigamesFINALEbreaked.png",
                "Assets/ArtSource/UI/Buttons/buttonminigamesFINALEbreaked.png"),
            new ButtonDefinition(
                "DialogueButton",
                180f,
                "Assets/ArtSource/UI/Buttons/buttondialogueFINALstatic.png",
                "Assets/ArtSource/UI/Buttons/buttondialogueFINALpressed.png"),
            new ButtonDefinition(
                "AchievementsButton",
                -180f,
                "Assets/ArtSource/UI/Buttons/buttonachievementsFINALEstatic.png",
                "Assets/ArtSource/UI/Buttons/buttonachievementsFINALEpressed.png"),
            new ButtonDefinition(
                "SettingsButton",
                0f,
                "Assets/ArtSource/UI/Buttons/buttonsettingsFINALEstatic.png",
                "Assets/ArtSource/UI/Buttons/buttonsettingsFINALEpressed.png")
        };

        [InitializeOnLoadMethod]
        private static void ScheduleRequestedSetup()
        {
            EditorApplication.delayCall += TryRunRequestedSetup;
        }

        [MenuItem("Tools/LoveChronicle/Настроить кнопки главного экрана")]
        public static void RunFromMenu()
        {
            ConfigureMainMenuButtons();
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
                ConfigureMainMenuButtons();
                File.Delete(requestPath);
                Debug.Log("LoveChronicle: кнопки главного экрана созданы.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void ConfigureMainMenuButtons()
        {
            foreach (var definition in Buttons)
            {
                ConfigureUiSprite(definition.NormalSpritePath, definition.UsesSpriteSheet);
                if (!definition.UsesSpriteSheet)
                {
                    ConfigureUiSprite(definition.PressedSpritePath);
                }
            }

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
                var existingRoot = FindDirectChild(safeAreaRoot.transform, "MainMenuButtons");
                if (existingRoot != null)
                {
                    UnityEngine.Object.DestroyImmediate(existingRoot.gameObject);
                }

                var root = new GameObject("MainMenuButtons", typeof(RectTransform));
                root.layer = LayerMask.NameToLayer("UI");
                root.transform.SetParent(safeAreaRoot.transform, false);
                var rootRect = root.GetComponent<RectTransform>();
                rootRect.anchorMin = Vector2.zero;
                rootRect.anchorMax = Vector2.one;
                rootRect.offsetMin = Vector2.zero;
                rootRect.offsetMax = Vector2.zero;
                rootRect.pivot = new Vector2(0.5f, 0.5f);

                foreach (var definition in Buttons)
                {
                    CreateButton(root.transform, definition);
                }

                var dailyButton = FindSceneObject(scene, "DailyCheckInButton");
                if (dailyButton != null && dailyButton.GetComponent<PressableButtonAnimator>() == null)
                {
                    dailyButton.AddComponent<PressableButtonAnimator>();
                }

                var calendarController = safeAreaRoot.GetComponentInChildren<CalendarController>(true);
                if (calendarController != null)
                {
                    var serializedCalendar = new SerializedObject(calendarController);
                    serializedCalendar.FindProperty("slotDigitChangeSeconds").floatValue = 0.09f;
                    serializedCalendar.FindProperty("slotDigitStopSeconds").floatValue = 1.18f;
                    serializedCalendar.FindProperty("slotBounceSeconds").floatValue = 0.36f;
                    serializedCalendar.FindProperty("slotCelebrationDelaySeconds").floatValue = 0.5f;
                    serializedCalendar.FindProperty("slotCelebrationSeconds").floatValue = 2.2f;
                    serializedCalendar.FindProperty("slotParticleCount").intValue = 72;
                    serializedCalendar.FindProperty("slotParticleColor").colorValue =
                        new Color32(255, 198, 65, 255);
                    serializedCalendar.ApplyModifiedPropertiesWithoutUndo();
                }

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

        private static void CreateButton(Transform parent, ButtonDefinition definition)
        {
            var buttonObject = new GameObject(
                definition.ObjectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button),
                typeof(PressableButtonAnimator));
            buttonObject.layer = LayerMask.NameToLayer("UI");
            buttonObject.transform.SetParent(parent, false);

            if (definition.ObjectName == "DialogueButton")
            {
                var dialogue = buttonObject.AddComponent<DialogueSceneButton>();
                var warningSprites = AssetDatabase.LoadAllAssetsAtPath("Assets/ArtSource/UI/warningsplashrotatephone.png");
                var serializedDialogue = new SerializedObject(dialogue);
                serializedDialogue.FindProperty("rotationIcon").objectReferenceValue = Array.Find(warningSprites,
                    asset => asset is Sprite && asset.name == "warningsplashrotatephone_0");
                serializedDialogue.FindProperty("rotationMessage").objectReferenceValue = Array.Find(warningSprites,
                    asset => asset is Sprite && asset.name == "warningsplashrotatephone_20");
                serializedDialogue.FindProperty("notificationSprite").objectReferenceValue =
                    LoadNamedSprite("Assets/ArtSource/UI/notification.png", "notification_0");
                serializedDialogue.ApplyModifiedPropertiesWithoutUndo();
            }

            var rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(definition.X, RowTop);
            rect.sizeDelta = new Vector2(ButtonSize, ButtonSize);
            if (definition.ObjectName == "SettingsButton")
            {
                ConfigureSettingsArtwork(buttonObject.AddComponent<SettingsMenuController>());
            }

            var normalSprite = definition.UsesSpriteSheet
                ? LoadNamedSprite(definition.NormalSpritePath, Path.GetFileNameWithoutExtension(definition.NormalSpritePath) + "_0")
                : LoadSprite(definition.NormalSpritePath);
            var pressedSprite = definition.UsesSpriteSheet
                ? LoadNamedSprite(definition.PressedSpritePath, Path.GetFileNameWithoutExtension(definition.PressedSpritePath) + "_1")
                : LoadSprite(definition.PressedSpritePath);
            if (definition.UsesSpriteSheet)
            {
                rect.sizeDelta = new Vector2(ButtonSize * normalSprite.rect.width / normalSprite.rect.height, ButtonSize);
            }
            var image = buttonObject.GetComponent<Image>();
            image.sprite = normalSprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = true;

            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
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
            colors.disabledColor = Color.white;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0f;
            button.colors = colors;
        }

        private static void ConfigureSettingsArtwork(SettingsMenuController controller)
        {
            var settings = new SerializedObject(controller);
            var window = LoadNamedSprite("Assets/ArtSource/UI/settingsmenu.png", "settingsmenu_0");
            var line = LoadNamedSprite("Assets/ArtSource/UI/linesettings.png", "linesettings_0");
            const string togglePath = "Assets/ArtSource/UI/trigger_on_off.png";
            const string closePath = "Assets/ArtSource/UI/Buttons/buttoncloseFINALE.png";

            settings.FindProperty("windowSprite").objectReferenceValue = window;
            settings.FindProperty("lineSprite").objectReferenceValue = line;
            settings.FindProperty("toggleOnSprite").objectReferenceValue = LoadNamedSprite(togglePath, "trigger_on_off_0");
            settings.FindProperty("toggleOffSprite").objectReferenceValue = LoadNamedSprite(togglePath, "trigger_on_off_1");
            settings.FindProperty("closeSprite").objectReferenceValue = LoadNamedSprite(closePath, "buttoncloseFINALE_0");
            settings.FindProperty("closePressedSprite").objectReferenceValue = LoadNamedSprite(closePath, "buttoncloseFINALE_1");
            settings.FindProperty("dropdownArrow").objectReferenceValue = LoadNamedSprite("Assets/ArtSource/UI/arrowscroll.png", "arrowscroll_0");
            settings.FindProperty("titleAlphabet").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ArtSource/Fonts/myfont.png");
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Sprite LoadNamedSprite(string path, string spriteName)
        {
            return Array.Find(AssetDatabase.LoadAllAssetsAtPath(path),
                asset => asset is Sprite && asset.name == spriteName) as Sprite;
        }

        private static void ConfigureUiSprite(string path, bool multiple = false)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter
                ?? throw new FileNotFoundException("Не найден UI-спрайт.", path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = multiple ? SpriteImportMode.Multiple : SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            // The snow simulation reads these small button textures once to cache their upper edge.
            importer.isReadable = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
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

        private static string GetRequestPath()
        {
            var projectRoot = Directory.GetParent(Application.dataPath)?.FullName
                ?? throw new InvalidOperationException("Не найден корень проекта.");
            return Path.Combine(projectRoot, "Library", RequestFileName);
        }

        private sealed class ButtonDefinition
        {
            public ButtonDefinition(string objectName, float x, string normalSpritePath, string pressedSpritePath)
            {
                ObjectName = objectName;
                X = x;
                NormalSpritePath = normalSpritePath;
                PressedSpritePath = pressedSpritePath;
            }

            public string ObjectName { get; }
            public float X { get; }
            public string NormalSpritePath { get; }
            public string PressedSpritePath { get; }
            public bool UsesSpriteSheet => NormalSpritePath == PressedSpritePath;
        }
    }
}
