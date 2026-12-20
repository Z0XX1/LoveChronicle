using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace LoveChronicle.Calendar
{
    public sealed class CalendarApiClient
    {
        private readonly string _baseUrl;
        private readonly int _timeoutSeconds;

        public CalendarApiClient(string baseUrl, int timeoutSeconds)
        {
            _baseUrl = (baseUrl ?? string.Empty).Trim().TrimEnd('/');
            _timeoutSeconds = Mathf.Clamp(timeoutSeconds, 3, 60);
        }

        public bool IsConfigured
        {
            get { return !string.IsNullOrWhiteSpace(_baseUrl); }
        }

        public IEnumerator Synchronize(CalendarSyncRequest payload, Action<CalendarSyncResult> completed)
        {
            if (!IsConfigured)
            {
                completed(CalendarSyncResult.Failure("Server URL is not configured."));
                yield break;
            }

            var json = JsonUtility.ToJson(payload);
            var request = new UnityWebRequest(_baseUrl + "/api/v1/calendar/sync", UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = _timeoutSeconds
            };
            request.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            request.SetRequestHeader("Accept", "application/json");

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                var details = string.IsNullOrWhiteSpace(request.downloadHandler.text)
                    ? request.error
                    : request.downloadHandler.text;
                completed(CalendarSyncResult.Failure("HTTP " + request.responseCode + ": " + details));
                request.Dispose();
                yield break;
            }

            CalendarSyncResponse response;
            try
            {
                response = JsonUtility.FromJson<CalendarSyncResponse>(request.downloadHandler.text);
            }
            catch (Exception exception)
            {
                completed(CalendarSyncResult.Failure("Invalid server response: " + exception.Message));
                request.Dispose();
                yield break;
            }

            request.Dispose();

            if (response == null || !response.success)
            {
                completed(CalendarSyncResult.Failure("The server did not confirm synchronization."));
                yield break;
            }

            completed(CalendarSyncResult.Success(response));
        }
    }
}
