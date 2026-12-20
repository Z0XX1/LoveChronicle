using UnityEditor;
using UnityEngine;

namespace LoveChronicle.Editor
{
    public sealed class DiaryAlphabetImporter : AssetPostprocessor
    {
        private const string AlphabetPath = "Assets/ArtSource/Fonts/myfont.png";

        private void OnPreprocessTexture()
        {
            if (assetPath != AlphabetPath)
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.isReadable = true;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.RGBA32;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            android.crunchedCompression = false;
            importer.SetPlatformTextureSettings(android);
        }
    }
}
