using System;
using System.Collections.Generic;

namespace LoveChronicle.Loading
{
    [Serializable]
    public sealed class GameUpdateManifest
    {
        public const string GameAssembly = "LoveChronicle.Game.dll";
        public const string BootstrapVersion = "1";
        public const string ManifestFile = "manifest.json";
        public const string ContentBundle = "content.bundle";
        public const string SharedBundle = "shared.bundle";
        public static readonly string[] SceneBundles = { "scene-main.bundle", "scene-dialogue.bundle", "scene-admin.bundle" };

        public string platform;
        public string bootstrapVersion;
        public string baseId;
        public string version;
        public UpdateFile[] files;

        public static bool IsSafeName(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 128 || value == "." || value == "..") return false;
            foreach (var c in value)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9') &&
                    c != '.' && c != '-' && c != '_') return false;
            return true;
        }

        public bool IsValid(string expectedBaseId)
        {
            if (platform != "Android" || bootstrapVersion != BootstrapVersion ||
                !IsSafeName(baseId) || baseId != expectedBaseId || !IsSafeName(version) ||
                files == null || files.Length != 3 + SceneBundles.Length) return false;
            var required = new HashSet<string>(SceneBundles) { GameAssembly, ContentBundle, SharedBundle };
            foreach (var file in files)
            {
                if (file == null || !required.Remove(file.name) || file.size <= 0 ||
                    string.IsNullOrEmpty(file.sha256) || file.sha256.Length != 64) return false;
                foreach (var c in file.sha256)
                    if (!Uri.IsHexDigit(c)) return false;
            }
            return required.Count == 0;
        }
    }

    [Serializable]
    public sealed class UpdateFile
    {
        public string name;
        public long size;
        public string sha256;
    }

    [Serializable]
    public sealed class SignedUpdateManifest
    {
        public string payload;
        public string signature;
    }

    [Serializable]
    public sealed class UpdateBootstrapConfig
    {
        public string baseId;
        public string publicKey;
        public string[] metadata;
    }
}
