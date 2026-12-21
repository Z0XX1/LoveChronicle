using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LoveChronicle.Identity;
using LoveChronicle.UI;
using LoveChronicle.Weather;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.Calendar
{
    public sealed class CalendarController : MonoBehaviour
    {
        [Header("Server")]
        [SerializeField] private string apiBaseUrl = "http://127.0.0.1:5078";
        [SerializeField, Tooltip("Optional API URL for Android development builds on the local network.")]
        private string androidDevelopmentApiBaseUrl;
        [SerializeField] private string profileId = "wife";
        [SerializeField] private int initialRemainingDays = 365;
        [SerializeField] private float syncIntervalSeconds = 1800f;
        [SerializeField] private int requestTimeoutSeconds = 12;

        [Header("UI")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text remainingDaysText;
        [SerializeField] private TMP_Text remainingDaysShadowText;
        [SerializeField] private TMP_Text dailyStatusText;
        [SerializeField] private TMP_Text syncStatusText;
        [SerializeField] private Button checkInButton;
        [SerializeField] private LeftPageSlider pageSlider;

        [Header("Number slot animation")]
        [SerializeField] private float slotDigitChangeSeconds = 0.09f;
        [SerializeField] private float slotDigitStopSeconds = 1.18f;
        [SerializeField] private float slotBounceSeconds = 0.36f;
        [SerializeField] private float slotCelebrationDelaySeconds = 0.5f;
        [SerializeField] private float slotCelebrationSeconds = 2.2f;
        [SerializeField, Range(6, 100)] private int slotParticleCount = 72;
        [SerializeField] private Color slotParticleColor = new Color32(255, 198, 65, 255);

        private CalendarLocalStore _store;
        private CalendarLocalState _state;
        private CalendarApiClient _apiClient;
        private bool _syncInProgress;
        private bool _syncRequestedWhileBusy;
        private DateTimeOffset _nextDayResetUtc;
        private float _nextDayCheckAt;
        private string _lastSyncError;
        private Coroutine _numberAnimation;
        private Coroutine _slotAnimation;
        private RectTransform _celebrationLayer;
        private bool _slotRolling;
        private bool _slotStopping;
        private char[] _slotDigits = Array.Empty<char>();
        private float[] _slotPhases = Array.Empty<float>();
        private char[] _slotTextBuffer = Array.Empty<char>();
        private bool _slotTextDirty;
        private CalendarSlotMesh _mainSlotMesh;
        private CalendarSlotMesh _shadowSlotMesh;
        private string _displayedDays;
        private Vector3 _remainingDaysBaseScale = Vector3.one;
        private Vector3 _remainingDaysShadowBaseScale = Vector3.one;
        private Vector2 _remainingDaysBasePosition;
        private Vector2 _remainingDaysShadowBasePosition;
        private static readonly HashSet<string> RevealedProfiles = new HashSet<string>(StringComparer.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSlotSession() => RevealedProfiles.Clear();

        public event Action SecretsChanged;

        public string ApiBaseUrl => apiBaseUrl;
        public float SyncIntervalSeconds => syncIntervalSeconds;
        public int RequestTimeoutSeconds => requestTimeoutSeconds;

        private const string FixedWidthPrefix = "<mspace=0.5721em>";
        private const string FixedWidthSuffix = "</mspace>";
        private bool IsCalendarHidden => pageSlider != null && pageSlider.IsOpen;

        private void Awake()
        {
            initialRemainingDays = Mathf.Max(0, initialRemainingDays);
            syncIntervalSeconds = Mathf.Max(60f, syncIntervalSeconds);
            slotDigitChangeSeconds = Mathf.Max(0.025f, slotDigitChangeSeconds);
            slotDigitStopSeconds = Mathf.Max(0.08f, slotDigitStopSeconds);
            slotBounceSeconds = Mathf.Max(0.15f, slotBounceSeconds);
            slotCelebrationDelaySeconds = Mathf.Max(0f, slotCelebrationDelaySeconds);
            slotCelebrationSeconds = Mathf.Max(0.35f, slotCelebrationSeconds);
            slotParticleCount = Mathf.Clamp(slotParticleCount, 6, 100);
            DeviceIdentity.Initialize();
            profileId = DeviceIdentity.ProfileId;

            if (remainingDaysShadowText == null)
            {
                remainingDaysShadowText = GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(text =>
                    string.Equals(text.name, "RemainingDaysSHADOW", StringComparison.OrdinalIgnoreCase));
            }

            EnsureSlotViewport();

            if (remainingDaysText != null)
            {
                remainingDaysText.overflowMode = TextOverflowModes.Overflow;
                _remainingDaysBaseScale = remainingDaysText.rectTransform.localScale;
                _remainingDaysBasePosition = remainingDaysText.rectTransform.anchoredPosition;
            }

            if (remainingDaysShadowText != null)
            {
                remainingDaysShadowText.overflowMode = TextOverflowModes.Overflow;
                _remainingDaysShadowBaseScale = remainingDaysShadowText.rectTransform.localScale;
                _remainingDaysShadowBasePosition = remainingDaysShadowText.rectTransform.anchoredPosition;
            }

            _store = new CalendarLocalStore(profileId, initialRemainingDays);
            _state = _store.LoadOrCreate();
            _state.deviceId = DeviceIdentity.DeviceId;
            _store.Save(_state);
            if (!string.IsNullOrEmpty(_state.lastMarkedLocalDate))
                AchievementProgress.RestoreFromHistory(AchievementProgress.FirstCheckIn, _state.profileId);
            if (DialogueProgress.Load(_state.profileId) != null)
                AchievementProgress.RestoreFromHistory(AchievementProgress.WelcomeDialogue, _state.profileId);
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD
            if (!string.IsNullOrWhiteSpace(androidDevelopmentApiBaseUrl)) apiBaseUrl = androidDevelopmentApiBaseUrl;
#endif
            _apiClient = new CalendarApiClient(apiBaseUrl, requestTimeoutSeconds);
            GameServer.Configure(apiBaseUrl, requestTimeoutSeconds);

            if (checkInButton != null)
            {
                checkInButton.onClick.RemoveListener(CheckInToday);
                checkInButton.onClick.AddListener(CheckInToday);
            }

            Render();
        }

        private void EnsureSlotViewport()
        {
            if (remainingDaysText == null || remainingDaysShadowText == null)
            {
                return;
            }

            var daysRect = remainingDaysText.rectTransform;
            var shadowRect = remainingDaysShadowText.rectTransform;
            RectTransform viewportRect;
            if (daysRect.parent == shadowRect.parent &&
                string.Equals(daysRect.parent.name, "SlotViewport", StringComparison.Ordinal))
            {
                viewportRect = daysRect.parent as RectTransform;
            }
            else
            {
                var commonParent = daysRect.parent;
                if (commonParent == null || commonParent != shadowRect.parent)
                {
                    return;
                }

                var viewportObject = new GameObject("SlotViewport", typeof(RectTransform), typeof(RectMask2D));
                viewportObject.layer = gameObject.layer;
                viewportRect = viewportObject.GetComponent<RectTransform>();
                viewportRect.SetParent(commonParent, false);
                viewportRect.anchorMin = new Vector2(0.5f, 0.5f);
                viewportRect.anchorMax = new Vector2(0.5f, 0.5f);
                viewportRect.pivot = new Vector2(0.5f, 0.5f);

                var viewportPosition = (daysRect.anchoredPosition + shadowRect.anchoredPosition) * 0.5f;
                var daysPosition = daysRect.anchoredPosition - viewportPosition;
                var shadowPosition = shadowRect.anchoredPosition - viewportPosition;
                viewportRect.anchoredPosition = viewportPosition;

                shadowRect.SetParent(viewportRect, false);
                shadowRect.anchoredPosition = shadowPosition;
                daysRect.SetParent(viewportRect, false);
                daysRect.anchoredPosition = daysPosition;
                shadowRect.SetSiblingIndex(0);
                daysRect.SetSiblingIndex(1);
                viewportRect.sizeDelta = new Vector2(720f, 170f);
            }

            if (viewportRect == null)
            {
                return;
            }

            // The reels change their vertex positions continuously. Isolate their UI batches.
            if (viewportRect.GetComponent<Canvas>() == null)
            {
                viewportRect.gameObject.AddComponent<Canvas>();
            }

            const float desiredViewportHeight = 222f;
            var upperExpansion = desiredViewportHeight - viewportRect.sizeDelta.y;
            if (Mathf.Abs(upperExpansion) > 0.01f)
            {
                var verticalShift = upperExpansion * 0.5f;
                viewportRect.anchoredPosition += Vector2.up * verticalShift;
                daysRect.anchoredPosition -= Vector2.up * verticalShift;
                shadowRect.anchoredPosition -= Vector2.up * verticalShift;
            }

            viewportRect.sizeDelta = new Vector2(720f, desiredViewportHeight);
            var slotMask = viewportRect.GetComponent<RectMask2D>();
            if (slotMask == null)
            {
                slotMask = viewportRect.gameObject.AddComponent<RectMask2D>();
            }

            slotMask.softness = new Vector2Int(0, 26);
        }

        private void Start()
        {
            if (pageSlider == null)
            {
                pageSlider = FindFirstObjectByType<LeftPageSlider>();
            }
            if (!RevealedProfiles.Contains(_state.profileId)) StartSlotMachine();
            RequestSynchronization();
            StartCoroutine(SynchronizationLoop());
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextDayCheckAt)
            {
                return;
            }

            _nextDayCheckAt = Time.unscaledTime + 1f;
            var now = DateTimeOffset.UtcNow;
            if (now >= _nextDayResetUtc || now < _nextDayResetUtc.AddDays(-1))
            {
                Render(now);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && _state != null)
            {
                Render();
                RequestSynchronization();
            }
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (!isPaused && _state != null)
            {
                Render();
                RequestSynchronization();
            }
        }

        private void OnDestroy()
        {
            if (_celebrationLayer != null) Destroy(_celebrationLayer.gameObject);
            _mainSlotMesh?.Dispose();
            _shadowSlotMesh?.Dispose();
            if (checkInButton != null)
            {
                checkInButton.onClick.RemoveListener(CheckInToday);
            }
        }

        public void CheckInToday()
        {
            if (_state == null)
            {
                return;
            }

            var today = TodayString();
            RevealedProfiles.Add(_state.profileId);
            if (!string.IsNullOrEmpty(_state.lastMarkedLocalDate))
                AchievementProgress.Unlock(AchievementProgress.FirstCheckIn, _state.profileId);
            if (_state.remainingDays <= 0)
            {
                Render();
                RevealSlotValueOrPulse();
                return;
            }

            if (string.Equals(_state.lastMarkedLocalDate, today, StringComparison.Ordinal))
            {
                Render();
                RevealSlotValueOrPulse();
                return;
            }

            _state.pendingCheckIns.Add(new PendingCalendarCheckIn
            {
                eventId = Guid.NewGuid().ToString("D"),
                localDate = today,
                createdAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)
            });
            _state.lastMarkedLocalDate = today;
            _state.remainingDays = Mathf.Max(0, _state.remainingDays - 1);
            _store.Save(_state);
            AchievementProgress.Unlock(AchievementProgress.FirstCheckIn, _state.profileId);
            _lastSyncError = string.Empty;

            Render();
            RevealSlotValueOrPulse();
            RequestSynchronization();
        }

        public bool IsSecretUnlocked(string secretId)
        {
            if (_state == null || string.IsNullOrWhiteSpace(secretId))
            {
                return false;
            }

            return _state.unlockedSecrets.Any(item =>
                item != null &&
                string.Equals(item.secretId, secretId, StringComparison.OrdinalIgnoreCase));
        }

        public bool UnlockSecret(string secretId)
        {
            if (_state == null || string.IsNullOrWhiteSpace(secretId) || IsSecretUnlocked(secretId))
            {
                return false;
            }

            var normalizedSecretId = secretId.Trim();
            var unlockedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            _state.unlockedSecrets.Add(new UnlockedSecret
            {
                secretId = normalizedSecretId,
                unlockedAtUtc = unlockedAtUtc
            });
            _state.pendingSecretUnlocks.Add(new PendingSecretUnlock
            {
                eventId = Guid.NewGuid().ToString("D"),
                secretId = normalizedSecretId,
                createdAtUtc = unlockedAtUtc
            });
            _store.Save(_state);
            _lastSyncError = string.Empty;
            SecretsChanged?.Invoke();
            Render();
            RequestSynchronization();
            return true;
        }

        public void RequestSynchronization()
        {
            if (_state == null || _apiClient == null || !_apiClient.IsConfigured)
            {
                Render();
                return;
            }

            if (_syncInProgress)
            {
                _syncRequestedWhileBusy = true;
                return;
            }

            StartCoroutine(SynchronizeNow());
        }

        private IEnumerator SynchronizationLoop()
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(Mathf.Min(syncIntervalSeconds, 30f));
                RequestSynchronization();
            }
        }

        private IEnumerator SynchronizeNow()
        {
            _syncInProgress = true;
            _syncRequestedWhileBusy = false;
            Render();

            var request = new CalendarSyncRequest
            {
                profileId = _state.profileId,
                deviceId = _state.deviceId,
                initialRemainingDays = initialRemainingDays,
                clientRevision = _state.serverRevision,
                pendingCheckIns = new List<PendingCalendarCheckIn>(_state.pendingCheckIns),
                pendingSecretUnlocks = new List<PendingSecretUnlock>(_state.pendingSecretUnlocks),
                welcomeDialogue = DialogueProgress.ReplayWelcomeInEditor ? null : DialogueProgress.Load(_state.profileId)
            };

            CalendarSyncResult result = null;
            yield return _apiClient.Synchronize(request, value => result = value);

            if (result != null && result.IsSuccess)
            {
                ApplyServerResponse(result.Response);
                _lastSyncError = string.Empty;
            }
            else
            {
                _lastSyncError = result == null ? "Synchronization did not complete." : result.Error;
            }

            _syncInProgress = false;
            Render();

            if (_syncRequestedWhileBusy)
            {
                _syncRequestedWhileBusy = false;
                RequestSynchronization();
            }
        }

        private void ApplyServerResponse(CalendarSyncResponse response)
        {
            if (response == null)
            {
                return;
            }

            var acknowledged = new HashSet<string>(response.acknowledgedEventIds ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            _state.pendingCheckIns.RemoveAll(item => item != null && acknowledged.Contains(item.eventId));

            var acknowledgedSecrets = new HashSet<string>(
                response.acknowledgedSecretEventIds ?? Array.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);
            _state.pendingSecretUnlocks.RemoveAll(item =>
                item != null && acknowledgedSecrets.Contains(item.eventId));

            ApplyServerSecrets(response.secrets ?? Array.Empty<SecretProgress>());
            DialogueProgress.ApplyServerProgress(response.welcomeDialogue, _state.profileId);
            _state.remainingDays = Mathf.Max(0, response.remainingDays);
            _state.serverRevision = Math.Max(0, response.revision);

            if (!string.IsNullOrWhiteSpace(response.lastCheckInLocalDate) &&
                string.CompareOrdinal(response.lastCheckInLocalDate, _state.lastMarkedLocalDate) > 0)
            {
                _state.lastMarkedLocalDate = response.lastCheckInLocalDate;
            }

            _state.lastSuccessfulSyncUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            _store.Save(_state);
            if (!string.IsNullOrEmpty(_state.lastMarkedLocalDate))
                AchievementProgress.RestoreFromHistory(AchievementProgress.FirstCheckIn, _state.profileId);
            SecretsChanged?.Invoke();
        }

        private void ApplyServerSecrets(IEnumerable<SecretProgress> serverSecrets)
        {
            foreach (var serverSecret in serverSecrets)
            {
                if (serverSecret == null || string.IsNullOrWhiteSpace(serverSecret.secretId))
                {
                    continue;
                }

                var localSecret = _state.unlockedSecrets.FirstOrDefault(item =>
                    item != null &&
                    string.Equals(item.secretId, serverSecret.secretId, StringComparison.OrdinalIgnoreCase));

                if (serverSecret.isUnlocked)
                {
                    if (localSecret == null)
                    {
                        _state.unlockedSecrets.Add(new UnlockedSecret
                        {
                            secretId = serverSecret.secretId,
                            unlockedAtUtc = serverSecret.unlockedAtUtc ?? string.Empty
                        });
                    }
                    else if (!string.IsNullOrWhiteSpace(serverSecret.unlockedAtUtc))
                    {
                        localSecret.unlockedAtUtc = serverSecret.unlockedAtUtc;
                    }

                    continue;
                }

                var hasPendingLocalUnlock = _state.pendingSecretUnlocks.Any(item =>
                    item != null &&
                    string.Equals(item.secretId, serverSecret.secretId, StringComparison.OrdinalIgnoreCase));
                if (!hasPendingLocalUnlock && localSecret != null)
                {
                    _state.unlockedSecrets.Remove(localSecret);
                }
            }
        }

        private void Render()
        {
            Render(DateTimeOffset.UtcNow);
        }

        private void Render(DateTimeOffset now)
        {
            if (_state == null)
            {
                return;
            }

            var today = GameDayClock.GetDayId(now);
            var alreadyMarkedToday = string.Equals(_state.lastMarkedLocalDate, today, StringComparison.Ordinal);
            _nextDayResetUtc = GameDayClock.GetNextResetUtc(now);
            _nextDayCheckAt = Time.unscaledTime + 1f;

            if (titleText != null)
            {
                titleText.text = "ОСТАЛОСЬ";
            }

            if (!_slotRolling && !_slotStopping)
            {
                SetDisplayedDays(_state.remainingDays.ToString(CultureInfo.InvariantCulture));
            }

            if (checkInButton != null)
            {
                // The button should always feel pressable. CheckInToday itself guarantees that
                // the number changes only once per local calendar day.
                checkInButton.interactable = true;
            }

            if (dailyStatusText != null)
            {
                if (_state.remainingDays <= 0)
                {
                    dailyStatusText.text = "ДЕНЬ ВСТРЕЧИ НАСТАЛ ♥";
                }
                else if (alreadyMarkedToday)
                {
                    dailyStatusText.text = "СЕГОДНЯ УЖЕ ОТМЕЧЕНО";
                }
                else
                {
                    dailyStatusText.text = "НАЖМИ «ТЫК», ЧТОБЫ ОТМЕТИТЬ СЕГОДНЯ";
                }
            }

            if (syncStatusText != null)
            {
                syncStatusText.text = BuildSyncStatus();
            }
        }

        private string BuildSyncStatus()
        {
            var pendingCount = _state.pendingCheckIns.Count;

            if (_apiClient == null || !_apiClient.IsConfigured)
            {
                return pendingCount > 0
                    ? "СОХРАНЕНО НА ТЕЛЕФОНЕ • СЕРВЕР НЕ НАСТРОЕН"
                    : "СЕРВЕР ПОКА НЕ НАСТРОЕН";
            }

            if (_syncInProgress)
            {
                return "СИНХРОНИЗАЦИЯ…";
            }

            if (!string.IsNullOrWhiteSpace(_lastSyncError))
            {
                return pendingCount > 0
                    ? "ОФЛАЙН • ОТМЕТКА СОХРАНЕНА НА ТЕЛЕФОНЕ"
                    : "ОФЛАЙН • ПОВТОРИМ ПОЗЖЕ";
            }

            if (pendingCount > 0)
            {
                return "ОЖИДАЕТ СИНХРОНИЗАЦИИ: " + pendingCount;
            }

            if (string.IsNullOrWhiteSpace(_state.lastSuccessfulSyncUtc))
            {
                return "ПОДКЛЮЧЕНИЕ К СЕРВЕРУ…";
            }

            DateTime utc;
            if (DateTime.TryParse(_state.lastSuccessfulSyncUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out utc))
            {
                return "СИНХРОНИЗИРОВАНО • " + utc.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
            }

            return "СИНХРОНИЗИРОВАНО";
        }

        private void StartSlotMachine()
        {
            if (_state == null || remainingDaysText == null)
            {
                return;
            }

            if (_numberAnimation != null)
            {
                StopCoroutine(_numberAnimation);
                _numberAnimation = null;
            }

            if (_slotAnimation != null)
            {
                StopCoroutine(_slotAnimation);
            }

            _slotRolling = true;
            _slotStopping = false;
            _displayedDays = null;
            SetNumberScale(1f);
            SetNumberVerticalOffset(0f);
            _mainSlotMesh ??= new CalendarSlotMesh(remainingDaysText);
            if (remainingDaysShadowText != null)
            {
                _shadowSlotMesh ??= new CalendarSlotMesh(remainingDaysShadowText);
            }
            InitializeSlotReels(Mathf.Max(1, _state.remainingDays.ToString(CultureInfo.InvariantCulture).Length));
            _slotAnimation = StartCoroutine(RollSlotMachine());
        }

        private IEnumerator RollSlotMachine()
        {
            while (_slotRolling && !_slotStopping)
            {
                if (!IsCalendarHidden)
                {
                    AdvanceSlotReels(Time.unscaledDeltaTime, null);
                    RenderSlotReels(null);
                }
                yield return null;
            }
        }

        private void RevealSlotValueOrPulse()
        {
            if (_slotRolling)
            {
                BeginSlotStop();
                return;
            }

            if (!_slotStopping)
            {
                AnimateRemainingDays();
            }
        }

        private void BeginSlotStop()
        {
            if (_state == null || _slotStopping)
            {
                return;
            }

            if (_slotAnimation != null)
            {
                StopCoroutine(_slotAnimation);
                _slotAnimation = null;
            }

            _slotRolling = false;
            _slotStopping = true;
            SetNumberVerticalOffset(0f);
            var targetValue = _state.remainingDays.ToString(CultureInfo.InvariantCulture);
            if (_slotDigits.Length != targetValue.Length)
            {
                InitializeSlotReels(targetValue.Length);
            }

            _slotAnimation = StartCoroutine(SettleSlotMachine(targetValue));
        }

        private IEnumerator SettleSlotMachine(string targetValue)
        {
            var lockedDigits = new bool[targetValue.Length];
            RenderSlotReels(lockedDigits);

            for (var digitIndex = 0; digitIndex < targetValue.Length; digitIndex++)
            {
                var elapsed = 0f;
                while (elapsed < slotDigitStopSeconds)
                {
                    if (IsCalendarHidden)
                    {
                        yield return null;
                        continue;
                    }
                    elapsed += Time.unscaledDeltaTime;
                    AdvanceSlotReels(Time.unscaledDeltaTime, lockedDigits);
                    RenderSlotReels(lockedDigits);
                    yield return null;
                }

                if (_slotDigits[digitIndex] != targetValue[digitIndex])
                {
                    _slotDigits[digitIndex] = targetValue[digitIndex];
                    _slotTextDirty = true;
                }
                yield return LandSlotDigit(digitIndex, lockedDigits);
                lockedDigits[digitIndex] = true;
                yield return BounceSlotDigit(digitIndex, lockedDigits);
            }

            while (IsCalendarHidden)
            {
                yield return null;
            }

            _mainSlotMesh?.Stop();
            _shadowSlotMesh?.Stop();
            SetDisplayedDays(targetValue);

            var celebrationDelay = 0f;
            while (celebrationDelay < slotCelebrationDelaySeconds || IsCalendarHidden)
            {
                if (!IsCalendarHidden)
                {
                    celebrationDelay += Time.unscaledDeltaTime;
                }
                yield return null;
            }

            yield return PlayNumberCelebration();
            _slotStopping = false;
            _slotAnimation = null;
            SetNumberScale(1f);
            SetNumberVerticalOffset(0f);
            Render();
        }

        private IEnumerator LandSlotDigit(int digitIndex, bool[] lockedDigits)
        {
            const float landingSeconds = 0.2f;
            var elapsed = 0f;
            while (elapsed < landingSeconds)
            {
                if (IsCalendarHidden)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.unscaledDeltaTime;
                AdvanceSlotReels(Time.unscaledDeltaTime, lockedDigits, digitIndex);
                RenderSlotReels(
                    lockedDigits,
                    digitIndex,
                    Mathf.Clamp01(elapsed / landingSeconds));
                yield return null;
            }

            RenderSlotReels(lockedDigits, digitIndex, 1f);
        }

        private IEnumerator BounceSlotDigit(int digitIndex, bool[] lockedDigits)
        {
            var elapsed = 0f;
            while (elapsed < slotBounceSeconds)
            {
                if (IsCalendarHidden)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.unscaledDeltaTime;
                AdvanceSlotReels(Time.unscaledDeltaTime, lockedDigits);
                RenderSlotReels(
                    lockedDigits,
                    -1,
                    1f,
                    digitIndex,
                    Mathf.Clamp01(elapsed / slotBounceSeconds));
                yield return null;
            }

            RenderSlotReels(lockedDigits);
        }

        private void InitializeSlotReels(int digitCount)
        {
            digitCount = Mathf.Max(1, digitCount);
            if (_slotDigits.Length != digitCount)
            {
                _slotDigits = new char[digitCount];
                _slotPhases = new float[digitCount];
                _slotTextBuffer = new char[FixedWidthPrefix.Length + digitCount * 3 + 2 + FixedWidthSuffix.Length];
                FixedWidthPrefix.CopyTo(0, _slotTextBuffer, 0, FixedWidthPrefix.Length);
                FixedWidthSuffix.CopyTo(0, _slotTextBuffer, _slotTextBuffer.Length - FixedWidthSuffix.Length, FixedWidthSuffix.Length);
            }
            _slotTextDirty = true;
            for (var index = 0; index < digitCount; index++)
            {
                _slotDigits[index] = RandomDigit();
                _slotPhases[index] = 0f;
            }
        }

        private void AdvanceSlotReels(float deltaTime, bool[] lockedDigits, int heldDigit = -1)
        {
            for (var index = 0; index < _slotDigits.Length; index++)
            {
                if (index == heldDigit || (lockedDigits != null && index < lockedDigits.Length && lockedDigits[index]))
                {
                    continue;
                }

                _slotPhases[index] += deltaTime / slotDigitChangeSeconds;
                while (_slotPhases[index] >= 1f)
                {
                    _slotPhases[index] -= 1f;
                    _slotDigits[index] = NextDigit(_slotDigits[index]);
                    _slotTextDirty = true;
                }
            }
        }

        private void RenderSlotReels(
            bool[] lockedDigits,
            int landingDigit = -1,
            float landingProgress = 1f,
            int bouncingDigit = -1,
            float bounceProgress = 1f)
        {
            if (IsCalendarHidden || _slotDigits.Length == 0)
            {
                return;
            }

            if (_slotTextDirty)
            {
                UpdateSlotTextBuffer();
            }

            _mainSlotMesh?.Render(_slotTextBuffer, _slotTextDirty, _slotPhases, lockedDigits,
                landingDigit, landingProgress, bouncingDigit, bounceProgress);
            _shadowSlotMesh?.Render(_slotTextBuffer, _slotTextDirty, _slotPhases, lockedDigits,
                landingDigit, landingProgress, bouncingDigit, bounceProgress);
            _slotTextDirty = false;
        }

        private void UpdateSlotTextBuffer()
        {
            var digitCount = _slotDigits.Length;
            var start = FixedWidthPrefix.Length;
            _slotTextBuffer[start + digitCount] = '\n';
            _slotTextBuffer[start + digitCount * 2 + 1] = '\n';
            for (var digitIndex = 0; digitIndex < _slotDigits.Length; digitIndex++)
            {
                _slotTextBuffer[start + digitIndex] = NextDigit(_slotDigits[digitIndex]);
                _slotTextBuffer[start + digitCount + 1 + digitIndex] = _slotDigits[digitIndex];
                _slotTextBuffer[start + digitCount * 2 + 2 + digitIndex] = PreviousDigit(_slotDigits[digitIndex]);
            }
        }

        private IEnumerator PlayNumberCelebration()
        {
            if (remainingDaysText == null)
            {
                yield break;
            }

            var weather = GetComponentInParent<WeatherController>();
            var page = weather != null ? weather.transform : remainingDaysText.canvas.rootCanvas.transform;
            _celebrationLayer = AdminUi.Rect(page, "CalendarConfetti");
            AdminUi.Stretch(_celebrationLayer);
            _celebrationLayer.gameObject.AddComponent<Canvas>();
            _celebrationLayer.gameObject.AddComponent<RectMask2D>();
            var particles = CreateNumberParticles(_celebrationLayer, weather != null ? weather.CurrentLook : default);
            var elapsed = 0f;
            try
            {
                while (elapsed < slotCelebrationSeconds)
                {
                    if (IsCalendarHidden)
                    {
                        yield return null;
                        continue;
                    }
                    elapsed += Time.unscaledDeltaTime;
                    AnimateNumberParticles(particles, elapsed);
                    yield return null;
                }
            }
            finally
            {
                if (_celebrationLayer != null) Destroy(_celebrationLayer.gameObject);
                _celebrationLayer = null;
            }
        }

        private NumberParticle[] CreateNumberParticles(RectTransform parent, WeatherLook weather)
        {
            var particles = new NumberParticle[slotParticleCount];
            var width = parent.rect.width;
            var height = parent.rect.height;
            var darkness = Mathf.Max(weather.Lighting.y, weather.Lighting.z * 0.8f, weather.Conditions.x * 0.45f);
            var paleBackground = Mathf.Max(weather.Conditions.y, weather.Conditions.z) * (1f - weather.Lighting.y);

            for (var index = 0; index < particles.Length; index++)
            {
                var side = index % 2 == 0 ? -1f : 1f;
                var start = new Vector2(side * (width * 0.5f + 12f),
                    parent.rect.yMin + height * UnityEngine.Random.Range(0.23f, 0.3f));
                var verticalSpeed = height * UnityEngine.Random.Range(0.9f, 1.45f);
                var horizontalSpeed = -side * width * UnityEngine.Random.Range(1.15f, 1.85f);
                var velocity = new Vector2(horizontalSpeed, verticalSpeed);
                var delay = UnityEngine.Random.Range(0f, 0.055f);
                var lifetime = (slotCelebrationSeconds - delay) * UnityEngine.Random.Range(0.75f, 1f);
                var size = new Vector2(UnityEngine.Random.Range(23f, 34f), UnityEngine.Random.Range(36f, 53f));
                Color color = (index % 5) switch
                {
                    0 => slotParticleColor,
                    1 => new Color32(255, 130, 42, 255),
                    2 => new Color32(65, 220, 102, 255),
                    3 => new Color32(255, 65, 133, 255),
                    _ => new Color32(44, 180, 250, 255)
                };
                Color.RGBToHSV(color, out var hue, out var saturation, out var value);
                color = Color.HSVToRGB(hue, Mathf.Lerp(saturation, 0.94f, paleBackground * 0.55f),
                    Mathf.Lerp(Mathf.Max(value, 0.9f), 1f, 0.55f + darkness * 0.45f));
                color = Color.Lerp(color, new Color(1f, 0.98f, 0.89f), darkness * 0.18f);
                var particleObject = new GameObject("CalendarConfetti", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
                particleObject.layer = parent.gameObject.layer;
                particleObject.transform.SetParent(parent, false);
                particleObject.transform.SetAsLastSibling();

                var rect = particleObject.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = parent.pivot;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = start;
                rect.sizeDelta = size;
                rect.localScale = Vector3.zero;
                var group = particleObject.GetComponent<CanvasGroup>();
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
                var image = particleObject.GetComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
                particles[index] = new NumberParticle(
                    rect,
                    group,
                    start,
                    velocity,
                    UnityEngine.Random.Range(1.7f, 2.5f),
                    height * UnityEngine.Random.Range(0.20f, 0.34f),
                    delay,
                    lifetime,
                    UnityEngine.Random.Range(0.58f, 0.73f),
                    UnityEngine.Random.Range(0f, 360f),
                    UnityEngine.Random.Range(350f, 720f) * (index % 2 == 0 ? 1f : -1f));
            }

            return particles;
        }

        private static void AnimateNumberParticles(NumberParticle[] particles, float elapsed)
        {
            foreach (var particle in particles)
            {
                var age = Mathf.Clamp(elapsed - particle.Delay, 0f, particle.Lifetime);
                var localProgress = age / particle.Lifetime;
                // Air resistance slows the launch while gravity brings each piece to its own falling speed.
                var dragTravel = (1f - Mathf.Exp(-particle.Drag * age)) / particle.Drag;
                var horizontal = particle.Velocity.x * dragTravel;
                var vertical = (particle.Velocity.y + particle.FallSpeed) * dragTravel - particle.FallSpeed * age;
                var phase = particle.StartAngle * Mathf.Deg2Rad;
                var sway = Mathf.Sin(age * (3f + particle.Drag) + phase) * 30f * (1f - Mathf.Exp(-2f * age));
                particle.Rect.anchoredPosition = particle.StartPosition + new Vector2(horizontal + sway, vertical);
                var appearance = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.035f, localProgress));
                var disappearance = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(particle.FadeStart, 1f, localProgress));
                var flutter = 0.52f + 0.48f * Mathf.Abs(Mathf.Cos(localProgress * Mathf.PI * 3f + phase));
                particle.Rect.localScale = new Vector3(appearance * flutter, appearance, 1f);
                particle.Rect.localRotation = Quaternion.Euler(0f, 0f, particle.StartAngle + particle.TurnAngle * localProgress);
                particle.Group.alpha = appearance * disappearance;
            }
        }

        private static char RandomDigit()
        {
            return (char)('0' + UnityEngine.Random.Range(0, 10));
        }

        private static char NextDigit(char currentDigit)
        {
            return currentDigit >= '0' && currentDigit <= '8'
                ? (char)(currentDigit + 1)
                : '0';
        }

        private static char PreviousDigit(char currentDigit)
        {
            return currentDigit >= '1' && currentDigit <= '9'
                ? (char)(currentDigit - 1)
                : '9';
        }

        private void SetDisplayedDays(string value)
        {
            if (string.Equals(_displayedDays, value, StringComparison.Ordinal))
            {
                return;
            }

            _displayedDays = value;
            // The font has different advance widths for individual digits. Keeping every
            // digit in the same-width cell prevents rolling digits from pushing already
            // stopped neighbours left and right.
            // 0.5721em maps one digit cell to 61 screen pixels at the 1080px reference
            // resolution with the current calendar/text scale. Equal glyphs therefore
            // land on the same pixel phase instead of rounding differently in Game View.
            var fixedWidthValue = FixedWidthPrefix + value + FixedWidthSuffix;
            if (remainingDaysText != null)
            {
                remainingDaysText.text = fixedWidthValue;
            }

            if (remainingDaysShadowText != null)
            {
                remainingDaysShadowText.text = fixedWidthValue;
            }
        }

        private void SetNumberVerticalOffset(float offset)
        {
            if (remainingDaysText != null)
            {
                remainingDaysText.rectTransform.anchoredPosition = _remainingDaysBasePosition + Vector2.up * offset;
            }

            if (remainingDaysShadowText != null)
            {
                remainingDaysShadowText.rectTransform.anchoredPosition =
                    _remainingDaysShadowBasePosition + Vector2.up * offset;
            }
        }

        private void AnimateRemainingDays()
        {
            if (remainingDaysText == null)
            {
                return;
            }

            if (_numberAnimation != null)
            {
                StopCoroutine(_numberAnimation);
            }

            _numberAnimation = StartCoroutine(NumberPulse());
        }

        private IEnumerator NumberPulse()
        {
            SetNumberScale(1f);

            const float duration = 0.22f;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                if (IsCalendarHidden)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.unscaledDeltaTime;
                var normalized = Mathf.Clamp01(elapsed / duration);
                var pulse = Mathf.Sin(normalized * Mathf.PI) * 0.12f;
                SetNumberScale(1f + pulse);
                yield return null;
            }

            SetNumberScale(1f);
            _numberAnimation = null;
        }

        private void SetNumberScale(float multiplier)
        {
            if (remainingDaysText != null)
            {
                remainingDaysText.rectTransform.localScale = _remainingDaysBaseScale * multiplier;
            }

            if (remainingDaysShadowText != null)
            {
                remainingDaysShadowText.rectTransform.localScale = _remainingDaysShadowBaseScale * multiplier;
            }
        }

        private static string TodayString()
        {
            return GameDayClock.CurrentDayId;
        }

        private sealed class NumberParticle
        {
            public NumberParticle(
                RectTransform rect,
                CanvasGroup group,
                Vector2 startPosition,
                Vector2 velocity,
                float drag,
                float fallSpeed,
                float delay,
                float lifetime,
                float fadeStart,
                float startAngle,
                float turnAngle)
            {
                Rect = rect;
                Group = group;
                StartPosition = startPosition;
                Velocity = velocity;
                Drag = drag;
                FallSpeed = fallSpeed;
                Delay = delay;
                Lifetime = lifetime;
                FadeStart = fadeStart;
                StartAngle = startAngle;
                TurnAngle = turnAngle;
            }

            public RectTransform Rect { get; }
            public CanvasGroup Group { get; }
            public Vector2 StartPosition { get; }
            public Vector2 Velocity { get; }
            public float Drag { get; }
            public float FallSpeed { get; }
            public float Delay { get; }
            public float Lifetime { get; }
            public float FadeStart { get; }
            public float StartAngle { get; }
            public float TurnAngle { get; }
        }
    }
}
