using System;
using System.Collections;
using System.Text;
using LoveChronicle.Identity;
using UnityEngine;
using UnityEngine.Networking;

namespace LoveChronicle.UI
{
    public static class GameServer
    {
        [Serializable] private sealed class ErrorResponse { public string error; }

        public static string BaseUrl { get; private set; } = "http://127.0.0.1:5078";
        public static int Timeout { get; private set; } = 12;
        public static string AdminKey { get; set; }

        public static void Configure(string url, int timeout)
        {
            BaseUrl = (url ?? "").Trim().TrimEnd('/');
            Timeout = Mathf.Clamp(timeout, 3, 60);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            AdminKey = null;
            BaseUrl = "http://127.0.0.1:5078";
            Timeout = 12;
        }

        public static IEnumerator Send<T>(string path, string method, object payload, bool admin, Action<T, string> completed) where T : class
        {
            if (string.IsNullOrEmpty(BaseUrl))
            {
                completed(null, "Адрес сервера не задан.");
                yield break;
            }

            DeviceIdentity.Initialize();
            using var request = new UnityWebRequest(BaseUrl + path, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = Timeout };
            if (payload != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload)));
                request.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            }
            if (admin)
            {
                request.SetRequestHeader("X-Device-Id", DeviceIdentity.DeviceId);
                request.SetRequestHeader("X-Admin-Key", AdminKey ?? "");
            }
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                var error = request.responseCode == 401 ? "Нет доступа. Проверьте админ-ключ и регистрацию устройства." :
                    string.IsNullOrEmpty(request.downloadHandler.text) ? request.error : request.downloadHandler.text;
                if (request.responseCode != 401 && !string.IsNullOrEmpty(request.downloadHandler.text))
                {
                    try { error = JsonUtility.FromJson<ErrorResponse>(request.downloadHandler.text)?.error ?? error; }
                    catch (ArgumentException) { }
                }
                if (admin && request.responseCode == 401) AdminKey = null;
                completed(null, error);
                yield break;
            }
            T data;
            try { data = JsonUtility.FromJson<T>(request.downloadHandler.text); }
            catch (Exception exception) { completed(null, exception.Message); yield break; }
            completed(data, data == null ? "Пустой ответ сервера." : null);
        }
    }
}
