using System;
using System.Reflection;
using LoveChronicle.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LoveChronicle.Editor
{
    [InitializeOnLoad]
    internal static class GameViewOrientation
    {
        private const int PortraitWidth = 1080;
        private const int PortraitHeight = 2340;
        private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static bool _reportedError;

        static GameViewOrientation()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            SceneManager.activeSceneChanged += OnSceneChanged;
            SceneTransition.EditorOrientationRequested += OnOrientationRequested;
            EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.delayCall += ApplyForActiveScene;
        }

        private static void OnSceneChanged(Scene previous, Scene current)
        {
            ApplyForScene(current);
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode || state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.delayCall += ApplyForActiveScene;
            }
        }

        private static void ApplyForActiveScene()
        {
            ApplyForScene(SceneManager.GetActiveScene());
        }

        private static void ApplyForScene(Scene scene)
        {
            if (!scene.IsValid() || (scene.name != "Dialogue" && scene.name != "Main" && scene.name != "Loading" && scene.name != "Admin"))
            {
                return;
            }

            ApplyOrientation(scene.name == "Dialogue");
        }

        private static void OnOrientationRequested(ScreenOrientation orientation)
        {
            ApplyOrientation(orientation == ScreenOrientation.LandscapeLeft || orientation == ScreenOrientation.LandscapeRight);
        }

        private static void ApplyOrientation(bool landscape)
        {
            var width = landscape ? PortraitHeight : PortraitWidth;
            var height = landscape ? PortraitWidth : PortraitHeight;

            try
            {
                SetGameViewResolution(width, height);
            }
            catch (Exception exception)
            {
                if (!_reportedError)
                {
                    _reportedError = true;
                    Debug.LogWarning($"LoveChronicle: could not change the Game View resolution. {exception.GetBaseException().Message}");
                }
            }
        }

        private static void SetGameViewResolution(int width, int height)
        {
            // Unity's Game View size selector is an internal editor API.
            var editorAssembly = typeof(EditorWindow).Assembly;
            var gameViewType = editorAssembly.GetType("UnityEditor.GameView", true);
            var gameViews = Resources.FindObjectsOfTypeAll(gameViewType);
            if (gameViews.Length == 0)
            {
                return;
            }

            var sizesType = editorAssembly.GetType("UnityEditor.GameViewSizes", true);
            var sizeType = editorAssembly.GetType("UnityEditor.GameViewSize", true);
            var sizeKindType = editorAssembly.GetType("UnityEditor.GameViewSizeType", true);
            var singletonType = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = singletonType.GetProperty("instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            var group = sizesType.GetProperty("currentGroup", InstanceMembers).GetValue(sizes);
            var groupType = group.GetType();

            var getSize = groupType.GetMethod("GetGameViewSize", InstanceMembers);
            var getTotalCount = groupType.GetMethod("GetTotalCount", InstanceMembers);
            var count = (int)getTotalCount.Invoke(group, null);
            var sizeWidth = sizeType.GetProperty("width", InstanceMembers);
            var sizeHeight = sizeType.GetProperty("height", InstanceMembers);
            var sizeKind = sizeType.GetProperty("sizeType", InstanceMembers);
            var fixedResolution = Enum.Parse(sizeKindType, "FixedResolution");

            var index = 0;
            for (; index < count; index++)
            {
                var size = getSize.Invoke(group, new object[] { index });
                if ((int)sizeWidth.GetValue(size) == width && (int)sizeHeight.GetValue(size) == height &&
                    Equals(sizeKind.GetValue(size), fixedResolution))
                {
                    break;
                }
            }

            if (index == count)
            {
                var size = Activator.CreateInstance(sizeType, fixedResolution, width, height, "LoveChronicle");
                groupType.GetMethod("AddCustomSize", InstanceMembers).Invoke(group, new[] { size });
                sizesType.GetMethod("SaveToHDD", InstanceMembers).Invoke(sizes, null);
            }

            var selectSize = gameViewType.GetMethod("SizeSelectionCallback", InstanceMembers);
            foreach (EditorWindow gameView in gameViews)
            {
                selectSize.Invoke(gameView, new object[] { index, null });
                gameView.Repaint();
            }
        }
    }
}
