using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HybridCLR;
using HybridCLR.Commands;
using HybridCLR.Installer;
using HybridCLR.Settings;
using LoveChronicle.Loading;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LoveChronicle.Editor
{
    public static class GameUpdateBuild
    {
        private const string AssemblyName = "LoveChronicle.Game";
        private const string LoadingScene = "Assets/_Game/Scenes/Loading.unity";
        private static readonly string[] GameScenes =
        {
            "Assets/_Game/Scenes/Main.unity",
            "Assets/_Game/Scenes/Dialogue.unity",
            "Assets/_Game/Scenes/Admin.unity"
        };
        private static readonly string[] GameResources =
        {
            "Assets/_Game/Content/GameAudio.prefab",
            "Assets/_Game/Content/AchievementIcons.asset"
        };
        private static string Project => Directory.GetParent(Application.dataPath).FullName;
        private static string Embedded => Path.Combine(Application.streamingAssetsPath, "GameUpdate");
        private static string Work => Path.Combine(Project, "Library", "LoveChronicleUpdates");
        private static string BaseConfig => Path.Combine(Project, "ProjectSettings", "LoveChronicleUpdateBase.json");
        private static string PublishRoot => Path.Combine(Project, "Server", "Updates", "Android");
        private static string KeyPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LoveChronicle", "UpdateSigningKey.xml");
        private static bool _preparingBase;

        [MenuItem("Tools/LoveChronicle/Обновления/1. Подготовить базовый APK")]
        public static void PrepareBase()
        {
            RequireAndroid();
            ConfigureHybridCLR();
            UseBootstrapSceneOnly();
            var installer = new InstallerController();
            if (!installer.HasInstalledHybridCLR() || installer.InstalledLibil2cppVersion != installer.PackageVersion)
                installer.InstallDefaultHybridCLR();

            // Generate the bridges and stripped AOT assemblies for this exact development/release configuration.
            _preparingBase = true;
            try { PrebuildCommand.GenerateAll(); }
            finally { _preparingBase = false; }
            var config = new UpdateBootstrapConfig { baseId = Guid.NewGuid().ToString("N") };
            using (var rsa = SigningKey(true)) config.publicKey = rsa.ToXmlString(false);
            Directory.CreateDirectory(Embedded);
            config.metadata = CopyMetadata();
            WriteJson(Path.Combine(Embedded, "bootstrap.json"), config);
            BuildContent(Embedded, config, "baseline");
            WriteJson(BaseConfig, new BaseBuild
            {
                config = config, development = EditorUserBuildSettings.development,
                unityVersion = Application.unityVersion
            });
            AssetDatabase.Refresh();
            Debug.Log("LoveChronicle: базовый пакет подготовлен. Теперь соберите APK с текущими настройками Development Build.");
        }

        public static void PrepareDevelopmentBase()
        {
            EditorUserBuildSettings.development = true;
            PrepareBase();
        }

        [MenuItem("Tools/LoveChronicle/Обновления/2. Опубликовать обновление")]
        public static void Publish()
        {
            RequireAndroid();
            var baseBuild = ReadBase();
            if (baseBuild.development != EditorUserBuildSettings.development ||
                baseBuild.unityVersion != Application.unityVersion)
                throw new BuildFailedException("Настройки базового APK изменились. Выберите прежний Development Build и версию Unity.");
            var version = DateTime.UtcNow.ToString("yyyyMMddHHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            var staging = Path.Combine(Work, version);
            var manifest = BuildContent(staging, baseBuild.config, version);
            var channel = Path.Combine(PublishRoot, baseBuild.config.baseId);
            var objects = Path.Combine(channel, "files");
            Directory.CreateDirectory(objects);
            foreach (var file in manifest.files)
            {
                var destination = Path.Combine(objects, file.sha256);
                if (!File.Exists(destination)) File.Copy(Path.Combine(staging, file.name), destination);
            }
            var manifestPath = Path.Combine(channel, GameUpdateManifest.ManifestFile);
            var temporary = manifestPath + ".tmp";
            File.Copy(Path.Combine(staging, GameUpdateManifest.ManifestFile), temporary, true);
            if (File.Exists(manifestPath)) File.Replace(temporary, manifestPath, null);
            else File.Move(temporary, manifestPath);
            Debug.Log($"LoveChronicle: опубликовано обновление {version}. Размер полного пакета {manifest.files.Sum(file => file.size) / 1048576d:F1} MB.");
        }

        internal static void ValidatePlayerBuild(BuildReport report)
        {
            if (_preparingBase || report.summary.platform != BuildTarget.Android ||
                (report.summary.options & BuildOptions.BuildScriptsOnly) != 0) return;
            var baseBuild = ReadBase();
            var development = (report.summary.options & BuildOptions.Development) != 0;
            if (development != baseBuild.development || baseBuild.unityVersion != Application.unityVersion ||
                !File.Exists(Path.Combine(Embedded, GameUpdateManifest.ManifestFile)))
                throw new BuildFailedException("Сначала подготовьте базовый APK через Tools/LoveChronicle/Обновления.");
            if (EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path != LoadingScene))
                throw new BuildFailedException("Сцены игры должны находиться в пакетах обновления. Оставьте в Build Settings только Loading.");
        }

        private static void RequireAndroid()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new BuildFailedException("Переключите активную платформу на Android.");
        }

        private static void ConfigureHybridCLR()
        {
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            var settings = HybridCLRSettings.instance;
            settings.enable = true;
            settings.useGlobalIl2cpp = false;
            settings.hybridclrRepoURL = "https://github.com/focus-creative-games/hybridclr.git";
            settings.il2cppPlusRepoURL = "https://github.com/focus-creative-games/il2cpp_plus.git";
            settings.hotUpdateAssemblies = new[] { AssemblyName };
            settings.hotUpdateAssemblyDefinitions = Array.Empty<UnityEditorInternal.AssemblyDefinitionAsset>();
            HybridCLRSettings.Save();
        }

        internal static void UseBootstrapSceneOnly()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(LoadingScene, true) }
                .Concat(GameScenes.Select(scene => new EditorBuildSettingsScene(scene, false))).ToArray();
        }

        private static BaseBuild ReadBase()
        {
            var path = BaseConfig;
            if (!File.Exists(path)) throw new BuildFailedException("Сначала подготовьте базовый APK.");
            return JsonUtility.FromJson<BaseBuild>(File.ReadAllText(path));
        }

        private static GameUpdateManifest BuildContent(string destination, UpdateBootstrapConfig config, string version)
        {
            Directory.CreateDirectory(destination);
            CompileDllCommand.CompileDll(BuildTarget.Android, EditorUserBuildSettings.development);
            var dll = Path.Combine(SettingsUtil.GetHotUpdateDllsOutputDirByTarget(BuildTarget.Android), GameUpdateManifest.GameAssembly);
            File.Copy(dll, Path.Combine(destination, GameUpdateManifest.GameAssembly), true);
            var bundleDirectory = Path.Combine(Project, "ServerData", "Android");
            Directory.CreateDirectory(bundleDirectory);
            // Every asset referenced by more than one bundle belongs to the same shared bundle.
            // Keeping shaders and fonts shared prevents duplicate objects across scenes.
            var common = AssetDatabase.GetDependencies(GameScenes, true)
                .Concat(AssetDatabase.GetDependencies(GameResources, true))
                .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) &&
                    !GameScenes.Contains(path) && !GameResources.Contains(path) &&
                    !path.EndsWith(".cs") && !path.EndsWith(".asmdef") && !path.EndsWith(".unity") &&
                    !AssetDatabase.IsValidFolder(path))
                .Distinct().OrderBy(path => path, StringComparer.Ordinal).ToArray();
            var builds = new List<AssetBundleBuild>
            {
                new AssetBundleBuild { assetBundleName = GameUpdateManifest.SharedBundle, assetNames = common },
                new AssetBundleBuild { assetBundleName = GameUpdateManifest.ContentBundle, assetNames = GameResources,
                    addressableNames = new[] { "GameAudio", "AchievementIcons" } }
            };
            for (var i = 0; i < GameScenes.Length; i++)
                builds.Add(new AssetBundleBuild { assetBundleName = GameUpdateManifest.SceneBundles[i], assetNames = new[] { GameScenes[i] } });
            var result = BuildPipeline.BuildAssetBundles(bundleDirectory, builds.ToArray(),
                BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.Android);
            if (result == null) throw new BuildFailedException("Не удалось собрать игровые AssetBundles.");
            foreach (var build in builds)
                File.Copy(Path.Combine(bundleDirectory, build.assetBundleName),
                    Path.Combine(destination, build.assetBundleName), true);
            var manifest = new GameUpdateManifest
            {
                platform = "Android", bootstrapVersion = GameUpdateManifest.BootstrapVersion,
                baseId = config.baseId, version = version,
                files = new[] { GameUpdateManifest.GameAssembly, GameUpdateManifest.SharedBundle,
                    GameUpdateManifest.ContentBundle }.Concat(GameUpdateManifest.SceneBundles)
                    .Select(name => Describe(destination, name)).ToArray()
            };
            using var rsa = SigningKey(false);
            if (rsa.ToXmlString(false) != config.publicKey)
                throw new BuildFailedException("Ключ обновлений отличается от ключа базового APK.");
            var payload = Encoding.UTF8.GetBytes(JsonUtility.ToJson(manifest));
            WriteJson(Path.Combine(destination, GameUpdateManifest.ManifestFile), new SignedUpdateManifest
            {
                payload = Convert.ToBase64String(payload),
                signature = Convert.ToBase64String(rsa.SignData(payload, CryptoConfig.MapNameToOID("SHA256")))
            });
            return manifest;
        }

        private static string[] CopyMetadata()
        {
            var source = SettingsUtil.GetAssembliesPostIl2CppStripDir(BuildTarget.Android);
            var destination = Path.Combine(Embedded, "metadata");
            Directory.CreateDirectory(destination);
            var names = new List<string>();
            var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                GameUpdateManifest.GameAssembly, "HybridCLR.Runtime.dll", "UnityEngine.dll",
                "netstandard.dll", "System.Runtime.dll"
            };
            foreach (var file in Directory.GetFiles(source, "*.dll"))
            {
                var name = Path.GetFileName(file);
                if (excluded.Contains(name)) continue;
                // Native and framework assemblies are retained from the base build.
                File.Copy(file, Path.Combine(destination, name + ".bytes"), true);
                names.Add(name + ".bytes");
            }
            return names.ToArray();
        }

        private static UpdateFile Describe(string directory, string name)
        {
            var path = Path.Combine(directory, name);
            using var stream = File.OpenRead(path);
            using var hash = SHA256.Create();
            return new UpdateFile
            {
                name = name, size = stream.Length,
                sha256 = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant()
            };
        }

        private static RSACryptoServiceProvider SigningKey(bool create)
        {
            var rsa = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false };
            if (File.Exists(KeyPath)) rsa.FromXmlString(File.ReadAllText(KeyPath));
            else if (create)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(KeyPath));
                File.WriteAllText(KeyPath, rsa.ToXmlString(true));
            }
            else
            {
                rsa.Dispose();
                throw new BuildFailedException("Ключ подписи обновлений отсутствует.");
            }
            return rsa;
        }

        private static void WriteJson<T>(string path, T value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(value, true), new UTF8Encoding(false));
        }

        [Serializable]
        private sealed class BaseBuild
        {
            public UpdateBootstrapConfig config;
            public bool development;
            public string unityVersion;
        }
    }

    internal sealed class GameUpdateBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report) => GameUpdateBuild.ValidatePlayerBuild(report);
    }
}
