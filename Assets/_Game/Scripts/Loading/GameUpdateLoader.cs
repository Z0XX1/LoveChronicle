using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HybridCLR;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace LoveChronicle.Loading
{
    public static class GameUpdateLoader
    {
        private const string Folder = "GameUpdate";
        private static AssetBundle _shared, _content;
        private static AssetBundle[] _scenes;
        private static Assembly _gameAssembly;
        public static bool IsReady { get; private set; }
        public static bool DownloadedUpdate { get; private set; }
        public static long DownloadedBytes { get; private set; }
        public static long DownloadTotalBytes { get; private set; }
        private static string _pendingActivePath, _pendingManifest, _attemptedKey;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            IsReady = DownloadedUpdate = false;
            DownloadedBytes = DownloadTotalBytes = 0;
            _gameAssembly = null;
            _shared = _content = null;
            _scenes = null;
            _pendingActivePath = _pendingManifest = _attemptedKey = null;
        }

        public static IEnumerator Initialize(string api, int timeout, Action<long, long> report)
        {
            if (IsReady) yield break;
#if UNITY_EDITOR
            _gameAssembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "LoveChronicle.Game");
            IsReady = _gameAssembly != null;
            yield break;
#else
            var root = Path.Combine(Application.persistentDataPath, Folder);
            Directory.CreateDirectory(root);
            var configText = "";
            yield return ReadText(StreamingUrl("bootstrap.json"), timeout, value => configText = value);
            var config = Parse<UpdateBootstrapConfig>(configText);
            if (config == null || !GameUpdateManifest.IsSafeName(config.baseId) || string.IsNullOrEmpty(config.publicKey))
                yield break;
            root = Path.Combine(root, config.baseId);
            Directory.CreateDirectory(root);
            var objects = Path.Combine(root, "objects");
            Directory.CreateDirectory(objects);
            var baselineText = "";
            yield return ReadText(StreamingUrl(GameUpdateManifest.ManifestFile), timeout, value => baselineText = value);
            var baseline = Verify(baselineText, config);
            if (baseline == null) yield break;

            // The embedded fallback is always usable without an Internet connection.
            foreach (var file in baseline.files)
            {
                var destination = ObjectPath(objects, file);
                if (Matches(destination, file)) continue;
                var copied = false;
                yield return FetchFile(StreamingUrl(file.name), destination, file, 0, null, value => copied = value);
                if (!copied) yield break;
            }

            var activePath = Path.Combine(root, "active.json");
            var cachedText = ReadCachedText(activePath);
            var cached = Verify(cachedText, config);
            var selected = cached != null && Complete(cached, objects) ? cached : baseline;
            var candidateText = "";
            if (!string.IsNullOrWhiteSpace(api))
                yield return ReadText(api.TrimEnd('/') + "/api/v1/updates/Android/" + config.baseId + "/manifest",
                    timeout, value => candidateText = value);
            var candidate = Verify(candidateText, config);
            var attemptedKey = "LoveChronicle.Update.Attempt." + config.baseId;
            var rejectedKey = "LoveChronicle.Update.Rejected." + config.baseId;
            var interruptedVersion = PlayerPrefs.GetString(attemptedKey, "");
            if (!string.IsNullOrEmpty(interruptedVersion))
                PlayerPrefs.SetString(rejectedKey, interruptedVersion);
            var rejectedVersion = PlayerPrefs.GetString(rejectedKey, "");
            if (candidate != null && candidate.version != rejectedVersion &&
                (selected.version == baseline.version || string.CompareOrdinal(candidate.version, selected.version) >= 0))
            {
                var missing = candidate.files.Where(file => !Matches(ObjectPath(objects, file), file)).ToArray();
                var total = missing.Sum(file => file.size);
                long received = 0;
                var success = true;
                if (total > 0) report?.Invoke(0, total);
                foreach (var file in missing)
                {
                    var address = api.TrimEnd('/') + "/api/v1/updates/Android/" + config.baseId + "/files/" + file.sha256;
                    var downloaded = false;
                    yield return FetchFile(address, ObjectPath(objects, file), file, received,
                        bytes => report?.Invoke(bytes, total), value => downloaded = value);
                    if (!downloaded)
                    {
                        success = false;
                        break;
                    }
                    received += file.size;
                }
                if (success)
                {
                    selected = candidate;
                    cachedText = candidateText;
                    DownloadedUpdate = total > 0;
                    DownloadedBytes = DownloadTotalBytes = total;
                    if (DownloadedUpdate) report?.Invoke(total, total);
                }
                else
                {
                    report?.Invoke(0, 0);
                    Debug.LogWarning("LoveChronicle: update download failed, using the last complete version.");
                }
            }

            // Metadata is from this APK's own AOT build, regardless of the downloaded game version.
            foreach (var name in config.metadata ?? Array.Empty<string>())
            {
                if (!GameUpdateManifest.IsSafeName(name)) yield break;
                using var request = UnityWebRequest.Get(StreamingUrl("metadata/" + name));
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) yield break;
                var result = RuntimeApi.LoadMetadataForAOTAssembly(request.downloadHandler.data, HomologousImageMode.SuperSet);
                if (result != LoadImageErrorCode.OK && result != LoadImageErrorCode.HOMOLOGOUS_ASSEMBLY_HAS_LOADED)
                {
                    Debug.LogError("LoveChronicle: failed to load AOT metadata for " + name + ": " + result);
                    yield break;
                }
            }

            // Load code exactly once. A failure after Assembly.Load requires a fresh process.
            // Keep the previous manifest until all assets and scene paths have been validated.
            if (rejectedVersion == selected.version)
            {
                selected = baseline;
                cachedText = baselineText;
            }
            PlayerPrefs.SetString(attemptedKey, selected.version);
            PlayerPrefs.Save();
            try
            {
                _gameAssembly = Assembly.Load(File.ReadAllBytes(PathFor(selected, objects, GameUpdateManifest.GameAssembly)));
                _shared = AssetBundle.LoadFromFile(PathFor(selected, objects, GameUpdateManifest.SharedBundle));
                _content = AssetBundle.LoadFromFile(PathFor(selected, objects, GameUpdateManifest.ContentBundle));
                _scenes = GameUpdateManifest.SceneBundles.Select(name =>
                    AssetBundle.LoadFromFile(PathFor(selected, objects, name))).ToArray();
                IsReady = _shared != null && _content != null && _scenes.All(bundle => bundle != null) &&
                    _gameAssembly.GetType("LoveChronicle.UI.AchievementProgress") != null &&
                    CanLoadScene("Main") && CanLoadScene("Dialogue") && CanLoadScene("Admin") &&
                    _content.LoadAsset<GameObject>("GameAudio") != null &&
                    _content.LoadAsset<UnityEngine.Object>("AchievementIcons") != null;
                if (IsReady)
                {
                    _pendingActivePath = activePath;
                    _pendingManifest = selected == baseline ? baselineText : cachedText;
                    _attemptedKey = attemptedKey;
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("LoveChronicle update activation failed: " + exception.Message);
            }
#endif
        }

        public static void ConfirmMainSceneLoaded()
        {
            if (_pendingActivePath == null) return;
            WriteCachedText(_pendingActivePath, _pendingManifest);
            _pendingActivePath = _pendingManifest = null;
            if (_attemptedKey != null) PlayerPrefs.DeleteKey(_attemptedKey);
            PlayerPrefs.Save();
        }

        public static IEnumerator SynchronizeAchievements()
        {
            var method = _gameAssembly?.GetType("LoveChronicle.UI.AchievementProgress")?.GetMethod("Synchronize",
                BindingFlags.Public | BindingFlags.Static);
            if (method?.Invoke(null, null) is IEnumerator sync) yield return sync;
        }

        public static T LoadAsset<T>(string name) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            var extension = typeof(T) == typeof(GameObject) ? ".prefab" : ".asset";
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>("Assets/_Game/Content/" + name + extension);
#else
            return _content != null ? _content.LoadAsset<T>(name) : null;
#endif
        }

        private static string ScenePath(string name)
        {
            if (_scenes == null) return name;
            return _scenes.Where(bundle => bundle != null).SelectMany(bundle => bundle.GetAllScenePaths()).FirstOrDefault(path =>
                string.Equals(Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase));
        }

        public static bool CanLoadScene(string name)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>("Assets/_Game/Scenes/" + name + ".unity") != null;
#else
            return _scenes != null ? ScenePath(name) != null : Application.CanStreamedLevelBeLoaded(name);
#endif
        }

        public static AsyncOperation LoadSceneAsync(string name)
        {
#if UNITY_EDITOR
            return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Game/Scenes/" + name + ".unity",
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            var path = ScenePath(name);
            return path != null ? SceneManager.LoadSceneAsync(path, LoadSceneMode.Single) : null;
#endif
        }

        private static string StreamingUrl(string name)
        {
            var path = Application.streamingAssetsPath.TrimEnd('/') + "/" + Folder + "/" + name;
            return path.Contains("://") || path.StartsWith("jar:", StringComparison.Ordinal) ? path : new Uri(path).AbsoluteUri;
        }

        private static T Parse<T>(string text) where T : class
        {
            try { return string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<T>(text); }
            catch (ArgumentException) { return null; }
        }

        private static GameUpdateManifest Verify(string text, UpdateBootstrapConfig config)
        {
            try
            {
                var envelope = Parse<SignedUpdateManifest>(text);
                if (envelope == null) return null;
                var payload = Convert.FromBase64String(envelope.payload);
                using var rsa = new RSACryptoServiceProvider();
                rsa.FromXmlString(config.publicKey);
                if (!rsa.VerifyData(payload, CryptoConfig.MapNameToOID("SHA256"), Convert.FromBase64String(envelope.signature)))
                    return null;
                var manifest = Parse<GameUpdateManifest>(Encoding.UTF8.GetString(payload));
                return manifest != null && manifest.IsValid(config.baseId) ? manifest : null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("LoveChronicle rejected an update manifest: " + exception.Message);
                return null;
            }
        }

        private static string ObjectPath(string root, UpdateFile file) => Path.Combine(root, file.sha256.ToLowerInvariant());

        private static string PathFor(GameUpdateManifest manifest, string root, string name) =>
            ObjectPath(root, Array.Find(manifest.files, file => file.name == name));

        private static bool Matches(string path, UpdateFile file)
        {
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length != file.size) return false;
                using var stream = File.OpenRead(path);
                using var sha = SHA256.Create();
                return string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""), file.sha256,
                    StringComparison.OrdinalIgnoreCase);
            }
            catch (IOException) { return false; }
        }

        private static bool Complete(GameUpdateManifest manifest, string root) =>
            manifest.files.All(file => Matches(ObjectPath(root, file), file));

        private static IEnumerator ReadText(string address, int timeout, Action<string> done)
        {
            using var request = UnityWebRequest.Get(address);
            request.timeout = Mathf.Max(3, timeout);
            yield return request.SendWebRequest();
            done(request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : null);
        }

        private static IEnumerator FetchFile(string address, string destination, UpdateFile file, long previous,
            Action<long> progress, Action<bool> done)
        {
            var temporary = destination + ".part";
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var succeeded = false;
                using (var request = new UnityWebRequest(address, UnityWebRequest.kHttpVerbGET))
                {
                    request.downloadHandler = new DownloadHandlerFile(temporary) { removeFileOnAbort = true };
                    request.timeout = 120;
                    var operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        progress?.Invoke(previous + Math.Min(file.size, (long)request.downloadedBytes));
                        yield return null;
                    }
                    succeeded = request.result == UnityWebRequest.Result.Success;
                }
                if (succeeded && Matches(temporary, file))
                {
                    if (File.Exists(destination)) File.Delete(destination);
                    File.Move(temporary, destination);
                    done(true);
                    yield break;
                }
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            done(false);
        }

        private static string ReadCachedText(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path) : null; }
            catch (IOException) { return null; }
        }

        private static void WriteCachedText(string path, string value)
        {
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, value);
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
    }
}
