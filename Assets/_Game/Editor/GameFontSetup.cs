using System;
using System.Collections.Generic;
using System.IO;
using LoveChronicle.Diary;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace LoveChronicle.Editor
{
    public static class GameFontSetup
    {
        public const string SourceFontPath = "Assets/ArtSource/Fonts/PixCyrillic.ttf";
        public const string FontAssetPath = "Assets/_Game/Settings/PixCyrillic Bitmap.asset";
        private const string EntrySourceFontPath = "Assets/ArtSource/Fonts/PixCyrillic-AShortHikeEdition.ttf";
        private const string EntryFontAssetPath = "Assets/_Game/Fonts/PixCyrillic ASH Bitmap.asset";
        private const string SymbolFontPath = "Assets/_Game/Fonts/Diary Symbol Fallback.asset";
        private const string SymbolSourcePath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";
        private const string RequestFileName = "LoveChronicle.ApplyGameFont.request";
        private const string GameCharacters =
            "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ" +
            "абвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789" +
            " .,!?:;%+-—«»()\"'|";

        [InitializeOnLoadMethod]
        private static void ScheduleRequestedSetup()
        {
            EditorApplication.delayCall += TryApplyRequestedSetup;
        }

        private static void TryApplyRequestedSetup()
        {
            var path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Library", RequestFileName);
            if (!File.Exists(path))
            {
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryApplyRequestedSetup;
                return;
            }

            ApplyGameFont();
            File.Delete(path);
        }

        [MenuItem("Tools/LoveChronicle/Настроить общий шрифт игры")]
        public static void ApplyGameFont()
        {
            var fontAsset = LoadOrCreateFontAsset();
            var entryFontAsset = LoadOrCreateEntryFontAsset();
            ApplySceneFont("Assets/_Game/Scenes/Main.unity", fontAsset, entryFontAsset);
            ApplySceneFont("Assets/_Game/Scenes/Loading.unity", fontAsset, entryFontAsset);
            ApplySceneFont("Assets/_Game/Scenes/Dialogue.unity", fontAsset, entryFontAsset);

            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings != null)
            {
                var serialized = new SerializedObject(settings);
                serialized.FindProperty("m_defaultFontAsset").objectReferenceValue = fontAsset;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            AssetDatabase.SaveAssets();
            Debug.Log("LoveChronicle: Pix Cyrillic applied to game UI, ASH Edition applied to diary entries.");
        }

        public static TMP_FontAsset LoadOrCreateFontAsset()
        {
            return LoadOrCreateBitmapFont(SourceFontPath, FontAssetPath, "PixCyrillic Bitmap");
        }

        public static TMP_FontAsset LoadOrCreateEntryFontAsset()
        {
            return LoadOrCreateBitmapFont(EntrySourceFontPath, EntryFontAssetPath, "PixCyrillic ASH Bitmap");
        }

        private static TMP_FontAsset LoadOrCreateBitmapFont(string sourcePath, string assetPath, string name)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (font != null)
            {
                return font;
            }

            var symbols = CreateBitmapAsset(SymbolSourcePath, SymbolFontPath, "Diary Symbol Fallback", 256, "•…♥");
            font = CreateBitmapAsset(sourcePath, assetPath, name, 1024, GameCharacters);

            font.fallbackFontAssetTable = new List<TMP_FontAsset> { symbols };
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            return font;
        }

        private static TMP_FontAsset CreateBitmapAsset(string sourcePath, string assetPath, string name, int atlasSize, string characters)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            var source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
            if (source == null)
            {
                throw new FileNotFoundException("Не найден шрифт.", sourcePath);
            }

            var fontAsset = TMP_FontAsset.CreateFontAsset(source, 64, 1, GlyphRenderMode.RASTER_HINTED,
                atlasSize, atlasSize, AtlasPopulationMode.Dynamic, true);
            if (fontAsset == null)
            {
                throw new InvalidOperationException("Не удалось создать Font Asset: " + sourcePath);
            }

            fontAsset.name = name;
            fontAsset.material.name = name + " Material";
            fontAsset.atlasTextures[0].name = name + " Atlas";
            fontAsset.atlasTextures[0].filterMode = FilterMode.Point;
            AssetDatabase.CreateAsset(fontAsset, assetPath);
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
            fontAsset.TryAddCharacters(characters);
            var serialized = new SerializedObject(fontAsset);
            serialized.FindProperty("m_ClearDynamicDataOnBuild").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(fontAsset);
            EditorUtility.SetDirty(fontAsset.atlasTextures[0]);
            return fontAsset;
        }

        private static void ApplySceneFont(string path, TMP_FontAsset fontAsset, TMP_FontAsset entryFontAsset)
        {
            var scene = SceneManager.GetSceneByPath(path);
            var openedForSetup = !scene.IsValid() || !scene.isLoaded;
            if (openedForSetup)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }

            try
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                    {
                        text.font = fontAsset;
                        text.fontSharedMaterial = fontAsset.material;
                        EditorUtility.SetDirty(text);
                    }

                    foreach (var diary in root.GetComponentsInChildren<DiaryController>(true))
                    {
                        var serialized = new SerializedObject(diary);
                        serialized.FindProperty("font").objectReferenceValue = fontAsset;
                        serialized.FindProperty("entryFont").objectReferenceValue = entryFontAsset;
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (openedForSetup)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
