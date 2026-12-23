using System;
using System.Collections;
using System.Collections.Generic;
using LoveChronicle.Audio;
using LoveChronicle.Identity;
using LoveChronicle.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LoveChronicle.Loading
{
    public sealed class LoadingScreenController : MonoBehaviour
    {
        public const string FirstLaunchCompletedKey = "LoveChronicle.Loading.FirstLaunchCompleted.v2";
#if UNITY_EDITOR
        private const string EditorFirstLaunchResetRequestFile = "LoveChronicle.ResetFirstLaunch.request";
#endif

        [Header("Scenes and server")]
        [SerializeField] private string mainSceneName = "Main";
        [SerializeField] private string apiBaseUrl = "http://127.0.0.1:5078";
        [SerializeField, Tooltip("Optional API URL for Android development builds on the local network.")]
        private string androidDevelopmentApiBaseUrl;
        [SerializeField] private int requestTimeoutSeconds = 4;
        [SerializeField] private bool enforceDeviceAuthorization;
        [SerializeField] private bool previewRegularLaunchInEditor;

        [Header("UI")]
        [SerializeField] private Image loadBarImage;
        [SerializeField] private Button loadBarButton;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private TMP_Text percentageText;
        [SerializeField] private CanvasGroup presentationCanvasGroup;
        [SerializeField] private Image blackBackgroundImage;
        [SerializeField] private Sprite[] loadBarFrames;

        [Header("Entrance and loading label")]
        [SerializeField] private float loadingUiFadeInSeconds = 0.5f;
        [SerializeField] private float loadingLabelFrameSeconds = 0.16f;

        [Header("Tap sounds")]
        [SerializeField] private AudioClip[] loadingTapSounds;
        [SerializeField, Range(0f, 1f)] private float loadingTapVolume = 0.5f;

        [Header("Loading completion")]
        [SerializeField] private AudioClip endLoadSound;
        [SerializeField, Range(0f, 1f)] private float endLoadVolume = 0.5f;
        [SerializeField] private Color completedPercentageColor = new Color(0.25f, 1f, 0.42f, 1f);
        [SerializeField] private float completionCelebrationSeconds = 1.1f;
        [SerializeField, Range(4, 16)] private int completionStarCount = 8;

        [Header("First launch")]
        [SerializeField, TextArea] private string[] firstLaunchMessages =
        {
            "ПОДКЛЮЧЕНИЕ К СЕРВЕРУ...",
            "ПРОВЕРЯЕМ ТВОЙ ID...",
            "ВРОДЕ ВСЁ УСПЕШНО,\nПРОДОЛЖАЕМ ЗАГРУЗКУ...",
            "ЧЕТ КАКАЯ-ТО ДОЛГАЯ ЗАГРУЗКА...",
            "ЭЭ, ВСМ, ОНА ОСТАНОВИЛАСЬ",
            "ПОМОГИ ЛЮБИМАЯ ОНА НЕ ИДЁТ!",
            "ТАПАЙ ПО НЕЙ ТАПАЙ!!!",
            "СИГМА-ГАСТ!!! УМНИЧКА, ЗАХОДИ В ИГРУ"
        };
        [SerializeField] private float successfulCheckMessageSeconds = 2f;
        [SerializeField] private float thirdMessageSeconds = 5.4f;
        [SerializeField] private float fourthMessageSeconds = 2.9f;
        [SerializeField] private float stoppedMessageSeconds = 3.2f;
        [SerializeField] private float helpMessageSeconds = 2.4f;
        [SerializeField] private float finalMessageSeconds = 3f;
        [SerializeField] private int requiredLoadBarTaps = 4;
        [SerializeField] private float firstLaunchLoopFrameSeconds = 0.12f;
        [SerializeField] private float firstLaunchDrainDelaySeconds = 1f;
        [SerializeField] private float firstLaunchDrainStepSeconds = 0.75f;
        [SerializeField] private float lastSegmentBlinkSeconds = 0.35f;

        [Header("Regular launches")]
        [SerializeField, TextArea] private string[] regularLoadingMessages =
        {
            "1",
            "2",
            "3",
            "4",
            "5",
            "6"
        };
        [SerializeField] private Vector2 regularMessageChangeRangeSeconds = new Vector2(2f, 3.2f);

        [Header("Transition")]
        [SerializeField] private float loadingContentFadeSeconds = 0.75f;
        [SerializeField] private float transitionPauseSeconds;
        [SerializeField] private float sceneFadeSeconds = 2f;

        private AsyncOperation _mainSceneLoad;
        private Coroutine _messageShuffle;
        private Coroutine _loadBarLoop;
        private Coroutine _loadBarDrain;
        private Coroutine _lastSegmentBlink;
        private Coroutine _loadingLabelLoop;
        private Coroutine _tapPulse;
        private AudioSource _tapAudioSource;
        private AudioSource _endLoadAudioSource;
        private AudioListener _temporaryAudioListener;
        private RawImage _loadingLabelImage;
        private RawImage _loadingBatteryImage;
        private Image _transitionCurtainImage;
        private int _loadingLabelFrame;
        private int _currentFrame;
        private int _tapCount;
        private bool _acceptingTaps;
        private bool _loopLoadBar;
        private bool _serverReachable;
        private bool _deviceAuthorized;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            DeviceIdentity.Initialize();
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD
            if (!string.IsNullOrWhiteSpace(androidDevelopmentApiBaseUrl)) apiBaseUrl = androidDevelopmentApiBaseUrl;
#endif
            GameServer.Configure(apiBaseUrl, requestTimeoutSeconds);

            requiredLoadBarTaps = Mathf.Max(1, requiredLoadBarTaps);
            firstLaunchLoopFrameSeconds = Mathf.Max(0.03f, firstLaunchLoopFrameSeconds);
            firstLaunchDrainDelaySeconds = Mathf.Max(0f, firstLaunchDrainDelaySeconds);
            firstLaunchDrainStepSeconds = Mathf.Max(0.05f, firstLaunchDrainStepSeconds);
            lastSegmentBlinkSeconds = Mathf.Max(0.05f, lastSegmentBlinkSeconds);
            loadingUiFadeInSeconds = Mathf.Max(0.05f, loadingUiFadeInSeconds);
            loadingLabelFrameSeconds = Mathf.Max(0.04f, loadingLabelFrameSeconds);
            completionCelebrationSeconds = Mathf.Max(0.4f, completionCelebrationSeconds);
            completionStarCount = Mathf.Clamp(completionStarCount, 4, 16);
            loadingContentFadeSeconds = Mathf.Max(0.05f, loadingContentFadeSeconds);
            transitionPauseSeconds = Mathf.Max(0f, transitionPauseSeconds);
            sceneFadeSeconds = Mathf.Max(0.1f, sceneFadeSeconds);

            ConfigureTapAudio();
            GameAudioSettings.Changed += OnAudioSettingsChanged;
            CreateSeparatedLoadingIndicator();

            if (presentationCanvasGroup != null)
            {
                presentationCanvasGroup.alpha = 0f;
                presentationCanvasGroup.interactable = true;
                presentationCanvasGroup.blocksRaycasts = true;
            }

            if (loadBarButton != null)
            {
                loadBarButton.onClick.RemoveListener(OnLoadBarTapped);
                loadBarButton.onClick.AddListener(OnLoadBarTapped);
                loadBarButton.interactable = false;
            }

            SetLoadBarFrame(0);
        }

        private void Start()
        {
            if (_loadingLabelImage != null)
            {
                _loadingLabelLoop = StartCoroutine(AnimateLoadingLabel());
            }

            StartCoroutine(RunLoadingScreen());
        }

        private void OnDestroy()
        {
            GameAudioSettings.Changed -= OnAudioSettingsChanged;
            if (loadBarButton != null)
            {
                loadBarButton.onClick.RemoveListener(OnLoadBarTapped);
            }
        }

        private IEnumerator RunLoadingScreen()
        {
            var isFirstLaunch = ShouldRunFirstLaunch();
            var remainingMessages = isFirstLaunch ? null : CreateRegularMessagePool();

            if (percentageText != null)
            {
                percentageText.gameObject.SetActive(!isFirstLaunch);
            }

            ConfigureMessagePlacement(isFirstLaunch);
            if (isFirstLaunch)
            {
                SetMessage(FirstLaunchMessage(0));
            }
            else
            {
                SetMessage(TakeRandomRegularMessage(remainingMessages));
            }

            yield return FadeInLoadingInterface();

            if (isFirstLaunch)
            {
                yield return RunFirstLaunchSequence();
                MarkFirstLaunchComplete();
            }
            else
            {
                var identityCheck = StartCoroutine(RefreshDeviceAccess());
                yield return identityCheck;
                if (enforceDeviceAuthorization && !_deviceAuthorized) yield return WaitForAuthorization();
            }

            if (percentageText != null) percentageText.gameObject.SetActive(true);
            ConfigureMessagePlacement(false);
            yield return RunRegularLoadingSequence(remainingMessages ?? CreateRegularMessagePool());
            if (_mainSceneLoad == null) yield break;
            yield return ActivateMainScene();
        }

        private IEnumerator RefreshDeviceAccess()
        {
            yield return CheckServerConnection();
            yield return CheckDeviceIdentity();
        }

        private IEnumerator RunFirstLaunchSequence()
        {
            StartFirstLaunchLoadBarLoop();

            SetMessage(FirstLaunchMessage(0));
            var phaseStartedAt = Time.realtimeSinceStartup;
            yield return CheckServerConnection();
            yield return WaitForMinimumPhaseDuration(phaseStartedAt, successfulCheckMessageSeconds);

            SetMessage(FirstLaunchMessage(1));
            phaseStartedAt = Time.realtimeSinceStartup;
            yield return CheckDeviceIdentity();
            yield return WaitForMinimumPhaseDuration(phaseStartedAt, successfulCheckMessageSeconds);

            if (enforceDeviceAuthorization && !_deviceAuthorized)
            {
                yield return WaitForAuthorization();
            }

            yield return ShowFirstLaunchMessage(2, thirdMessageSeconds);
            yield return ShowFirstLaunchMessage(3, fourthMessageSeconds);

            // The animation and messages run independently. Only the moment at which
            // the bar "breaks" is synchronized: wait for the exact four-missing frame,
            // freeze it there, and then show the stopped-loading message.
            yield return StopFirstLaunchLoopAtFrame(InteractiveStallFrame());
            SetMessage(FirstLaunchMessage(4));
            yield return new WaitForSecondsRealtime(stoppedMessageSeconds);

            SetMessage(FirstLaunchMessage(5));
            StartFirstLaunchLoadBarDrain(firstLaunchDrainDelaySeconds);
            yield return new WaitForSecondsRealtime(helpMessageSeconds);

            SetMessage(FirstLaunchMessage(6));
            _tapCount = 0;
            _acceptingTaps = true;
            if (loadBarButton != null)
            {
                loadBarButton.interactable = true;
            }

            while (_currentFrame < LastLoadBarFrame())
            {
                yield return null;
            }

            _acceptingTaps = false;
            StopFirstLaunchLoadBarDrain();
            StopLastSegmentBlink();
            if (loadBarButton != null)
            {
                loadBarButton.interactable = false;
            }

            StopLoadingAnimations();
            SetLoadBarFrame(LastLoadBarFrame());
            SetMessage(FirstLaunchMessage(7));
            yield return new WaitForSecondsRealtime(finalMessageSeconds);
        }

        private void StartFirstLaunchLoadBarLoop()
        {
            StopFirstLaunchLoadBarLoop();
            SetLoadBarFrame(0);
            _loopLoadBar = true;
            _loadBarLoop = StartCoroutine(LoopFirstLaunchLoadBar());
        }

        private IEnumerator LoopFirstLaunchLoadBar()
        {
            while (_loopLoadBar && LastLoadBarFrame() > 0)
            {
                yield return new WaitForSecondsRealtime(firstLaunchLoopFrameSeconds);
                if (!_loopLoadBar)
                {
                    break;
                }

                var nextFrame = _currentFrame >= LastLoadBarFrame() ? 0 : _currentFrame + 1;
                SetLoadBarFrame(nextFrame);
            }

            _loadBarLoop = null;
        }

        private void StartFirstLaunchLoadBarDrain(float delaySeconds)
        {
            StopFirstLaunchLoadBarDrain();
            StopLastSegmentBlink();
            _loadBarDrain = StartCoroutine(DrainFirstLaunchLoadBar(delaySeconds));
        }

        private IEnumerator DrainFirstLaunchLoadBar(float delaySeconds)
        {
            if (delaySeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(delaySeconds);
            }

            while (_currentFrame > 1)
            {
                SetLoadBarFrame(_currentFrame - 1);
                if (_currentFrame <= 1)
                {
                    StartLastSegmentBlink();
                    break;
                }

                yield return new WaitForSecondsRealtime(firstLaunchDrainStepSeconds);
            }

            _loadBarDrain = null;
        }

        private void StopFirstLaunchLoadBarDrain()
        {
            if (_loadBarDrain == null)
            {
                return;
            }

            StopCoroutine(_loadBarDrain);
            _loadBarDrain = null;
        }

        private void StartLastSegmentBlink()
        {
            StopLastSegmentBlink();
            _lastSegmentBlink = StartCoroutine(BlinkLastLoadBarSegment());
        }

        private IEnumerator BlinkLastLoadBarSegment()
        {
            var visible = true;
            while (_currentFrame == 1)
            {
                yield return new WaitForSecondsRealtime(lastSegmentBlinkSeconds);
                visible = !visible;
                UpdateIndicatorUv(_loadingBatteryImage, visible ? 1 : 0, 0f, 8f);
            }

            UpdateIndicatorUv(_loadingBatteryImage, _currentFrame, 0f, 8f);
            _lastSegmentBlink = null;
        }

        private void StopLastSegmentBlink()
        {
            if (_lastSegmentBlink != null)
            {
                StopCoroutine(_lastSegmentBlink);
                _lastSegmentBlink = null;
            }

            UpdateIndicatorUv(_loadingBatteryImage, _currentFrame, 0f, 8f);
        }

        private IEnumerator StopFirstLaunchLoopAtFrame(int targetFrame)
        {
            targetFrame = Mathf.Clamp(targetFrame, 0, LastLoadBarFrame());
            while (_loadBarLoop != null && _currentFrame != targetFrame)
            {
                yield return null;
            }

            StopFirstLaunchLoadBarLoop();
            SetLoadBarFrame(targetFrame);
        }

        private void StopFirstLaunchLoadBarLoop()
        {
            _loopLoadBar = false;
            if (_loadBarLoop == null)
            {
                return;
            }

            StopCoroutine(_loadBarLoop);
            _loadBarLoop = null;
        }

        private IEnumerator ShowFirstLaunchMessage(int messageIndex, float durationSeconds)
        {
            SetMessage(FirstLaunchMessage(messageIndex));
            yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, durationSeconds));
        }

        private IEnumerator RunRegularLoadingSequence(List<string> remainingMessages)
        {
            if (remainingMessages.Count > 0)
            {
                if (string.IsNullOrEmpty(messageText?.text)) SetMessage(TakeRandomRegularMessage(remainingMessages));
                _messageShuffle = StartCoroutine(ShuffleRegularMessages(remainingMessages));
            }

            SetPercentage(0);
            SetLoadBarFrame(0);
            yield return GameUpdateLoader.Initialize(apiBaseUrl, requestTimeoutSeconds, (received, total) =>
            {
                var percent = total > 0 ? Mathf.FloorToInt(100f * received / total) : 0;
                SetPercentage(percent, received, total);
                SetLoadBarFrame(FrameForPercentage(percent));
            });

            if (!GameUpdateLoader.IsReady)
            {
                StopLoadingAnimations();
                SetMessage("НЕ УДАЛОСЬ ЗАГРУЗИТЬ ИГРУ. ПЕРЕЗАПУСТИ ПРИЛОЖЕНИЕ");
                yield break;
            }

            if (_serverReachable) yield return GameUpdateLoader.SynchronizeAchievements();
            _mainSceneLoad = GameUpdateLoader.LoadSceneAsync(mainSceneName);
            if (_mainSceneLoad == null)
            {
                StopLoadingAnimations();
                SetMessage("НЕ УДАЛОСЬ НАЙТИ ОСНОВНУЮ СЦЕНУ");
                yield break;
            }
            _mainSceneLoad.allowSceneActivation = false;
            while (_mainSceneLoad.progress < 0.9f)
            {
                if (!GameUpdateLoader.DownloadedUpdate)
                {
                    var percent = Mathf.FloorToInt(_mainSceneLoad.progress / 0.9f * 100f);
                    SetPercentage(percent);
                    SetLoadBarFrame(FrameForPercentage(percent));
                }
                yield return null;
            }
            SetPercentage(100, GameUpdateLoader.DownloadedBytes, GameUpdateLoader.DownloadTotalBytes);
            SetLoadBarFrame(LastLoadBarFrame());
            yield return PlayLoadingCompletion();
        }

        private IEnumerator PlayLoadingCompletion()
        {
            StopLoadingAnimations();

            if (percentageText == null)
            {
                yield return PlayEndLoadSound();
                yield return new WaitForSecondsRealtime(completionCelebrationSeconds);
                yield break;
            }

            percentageText.color = completedPercentageColor;
            yield return PlayEndLoadSound();

            var percentageRect = percentageText.rectTransform;
            var basePosition = percentageRect.anchoredPosition;
            percentageText.ForceMeshUpdate();
            var originalMeshInfo = percentageText.textInfo.CopyMeshInfoVertexData();
            var stars = CreateCompletionStars(basePosition);
            var elapsed = 0f;

            while (elapsed < completionCelebrationSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                var normalized = Mathf.Clamp01(elapsed / completionCelebrationSeconds);
                AnimatePercentageSnake(percentageText, originalMeshInfo, normalized);
                AnimateCompletionStars(stars, normalized);
                yield return null;
            }

            RestorePercentageMesh(percentageText, originalMeshInfo);
            DestroyCompletionStars(stars);
        }

        private static void AnimatePercentageSnake(
            TMP_Text text,
            TMP_MeshInfo[] originalMeshInfo,
            float progress)
        {
            var textInfo = text.textInfo;
            var envelope = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
            var visibleCharacterIndex = 0;

            for (var characterIndex = 0; characterIndex < textInfo.characterCount; characterIndex++)
            {
                var character = textInfo.characterInfo[characterIndex];
                if (!character.isVisible)
                {
                    continue;
                }

                var materialIndex = character.materialReferenceIndex;
                var vertexIndex = character.vertexIndex;
                var originalVertices = originalMeshInfo[materialIndex].vertices;
                var destinationVertices = textInfo.meshInfo[materialIndex].vertices;

                // A small phase shift passes a continuous wave through the word.
                // Keeping both phase and amplitude modest prevents the glyphs from
                // separating into individual jumping characters.
                var phase = visibleCharacterIndex * 0.82f;
                var verticalOffset = Mathf.Sin(progress * Mathf.PI * 2.4f - phase) * 7f * envelope;
                var offset = new Vector3(0f, verticalOffset, 0f);

                destinationVertices[vertexIndex] = originalVertices[vertexIndex] + offset;
                destinationVertices[vertexIndex + 1] = originalVertices[vertexIndex + 1] + offset;
                destinationVertices[vertexIndex + 2] = originalVertices[vertexIndex + 2] + offset;
                destinationVertices[vertexIndex + 3] = originalVertices[vertexIndex + 3] + offset;
                visibleCharacterIndex++;
            }

            for (var meshIndex = 0; meshIndex < textInfo.meshInfo.Length; meshIndex++)
            {
                textInfo.meshInfo[meshIndex].mesh.vertices = textInfo.meshInfo[meshIndex].vertices;
                text.UpdateGeometry(textInfo.meshInfo[meshIndex].mesh, meshIndex);
            }
        }

        private static void RestorePercentageMesh(TMP_Text text, TMP_MeshInfo[] originalMeshInfo)
        {
            var textInfo = text.textInfo;
            for (var meshIndex = 0; meshIndex < textInfo.meshInfo.Length; meshIndex++)
            {
                var destination = textInfo.meshInfo[meshIndex].vertices;
                var source = originalMeshInfo[meshIndex].vertices;
                Array.Copy(source, destination, Mathf.Min(source.Length, destination.Length));
                textInfo.meshInfo[meshIndex].mesh.vertices = destination;
                text.UpdateGeometry(textInfo.meshInfo[meshIndex].mesh, meshIndex);
            }
        }

        private void StopLoadingAnimations()
        {
            StopFirstLaunchLoadBarLoop();
            StopFirstLaunchLoadBarDrain();
            StopLastSegmentBlink();

            if (_loadingLabelLoop != null)
            {
                StopCoroutine(_loadingLabelLoop);
                _loadingLabelLoop = null;
            }

            if (_messageShuffle != null)
            {
                StopCoroutine(_messageShuffle);
                _messageShuffle = null;
            }

            if (_tapPulse != null)
            {
                StopCoroutine(_tapPulse);
                _tapPulse = null;
                if (loadBarImage != null)
                {
                    loadBarImage.rectTransform.localScale = Vector3.one;
                }
            }
        }

        private IEnumerator PlayEndLoadSound()
        {
            if (!GameAudioSettings.IsEnabled(AudioChannel.SoundEffects))
            {
                yield break;
            }

            if (FindFirstObjectByType<AudioListener>() == null)
            {
                _temporaryAudioListener = gameObject.GetComponent<AudioListener>();
                if (_temporaryAudioListener == null)
                {
                    _temporaryAudioListener = gameObject.AddComponent<AudioListener>();
                }

                _temporaryAudioListener.enabled = true;
            }

            if (_endLoadAudioSource == null || endLoadSound == null)
            {
                Debug.LogError("LoveChronicle: endload sound or its AudioSource is missing.");
                yield break;
            }

            if (endLoadSound.loadState == AudioDataLoadState.Unloaded)
            {
                endLoadSound.LoadAudioData();
            }

            var waitStartedAt = Time.realtimeSinceStartup;
            while (endLoadSound.loadState == AudioDataLoadState.Loading &&
                   Time.realtimeSinceStartup - waitStartedAt < 2f)
            {
                yield return null;
            }

            if (endLoadSound.loadState == AudioDataLoadState.Failed)
            {
                Debug.LogError("LoveChronicle: endload audio data failed to load.");
                yield break;
            }

            _endLoadAudioSource.clip = endLoadSound;
            _endLoadAudioSource.volume = endLoadVolume;
            _endLoadAudioSource.Play();
            Debug.Log(
                "LoveChronicle: playing endload '" + endLoadSound.name +
                "', state=" + endLoadSound.loadState +
                ", length=" + endLoadSound.length.ToString("0.00") + "s.");
            yield return null;
            if (!_endLoadAudioSource.isPlaying)
            {
                Debug.LogWarning("LoveChronicle: endload AudioSource did not enter the playing state.");
            }
        }

        private CompletionStar[] CreateCompletionStars(Vector2 origin)
        {
            var stars = new CompletionStar[completionStarCount];
            var parent = percentageText.rectTransform.parent;
            var percentageSiblingIndex = percentageText.transform.GetSiblingIndex();

            for (var index = 0; index < stars.Length; index++)
            {
                var angle = (index / (float)stars.Length) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.18f, 0.18f);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var startOffset = direction * UnityEngine.Random.Range(34f, 48f);
                var endOffset = direction * UnityEngine.Random.Range(95f, 145f);
                var size = UnityEngine.Random.Range(12f, 23f);
                var starObject = new GameObject("CompletionStar", typeof(RectTransform));
                starObject.layer = gameObject.layer;
                starObject.transform.SetParent(parent, false);
                starObject.transform.SetSiblingIndex(percentageSiblingIndex);

                var rect = starObject.GetComponent<RectTransform>();
                rect.anchorMin = percentageText.rectTransform.anchorMin;
                rect.anchorMax = percentageText.rectTransform.anchorMax;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = origin + startOffset;
                rect.sizeDelta = new Vector2(size, size);
                rect.localScale = Vector3.zero;
                rect.localRotation = Quaternion.Euler(0f, 0f, index % 2 == 0 ? 0f : 45f);

                var starColor = index % 3 == 0 ? Color.white : completedPercentageColor;
                var horizontal = CreateStarArm("Horizontal", rect, new Vector2(size, Mathf.Max(3f, size * 0.3f)), starColor);
                var vertical = CreateStarArm("Vertical", rect, new Vector2(Mathf.Max(3f, size * 0.3f), size), starColor);
                stars[index] = new CompletionStar(
                    rect,
                    horizontal,
                    vertical,
                    origin + startOffset,
                    origin + endOffset,
                    (index % 3) * 0.055f,
                    starColor);
            }

            return stars;
        }

        private static Image CreateStarArm(string objectName, Transform parent, Vector2 size, Color color)
        {
            var armObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            armObject.layer = parent.gameObject.layer;
            armObject.transform.SetParent(parent, false);
            var rect = armObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;

            var image = armObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void AnimateCompletionStars(CompletionStar[] stars, float progress)
        {
            foreach (var star in stars)
            {
                var localProgress = Mathf.Clamp01((progress - star.Delay) / Mathf.Max(0.01f, 1f - star.Delay));
                var eased = Mathf.SmoothStep(0f, 1f, localProgress);
                star.Rect.anchoredPosition = Vector2.LerpUnclamped(star.StartPosition, star.EndPosition, eased);
                star.Rect.localScale = Vector3.one * (Mathf.Sin(localProgress * Mathf.PI) * 1.15f);
                star.Rect.Rotate(0f, 0f, Time.unscaledDeltaTime * 105f);

                var color = star.BaseColor;
                color.a *= 1f - eased;
                star.Horizontal.color = color;
                star.Vertical.color = color;
            }
        }

        private static void DestroyCompletionStars(CompletionStar[] stars)
        {
            foreach (var star in stars)
            {
                if (star?.Rect != null)
                {
                    Destroy(star.Rect.gameObject);
                }
            }
        }

        private IEnumerator CheckServerConnection()
        {
            _serverReachable = false;
            if (string.IsNullOrWhiteSpace(apiBaseUrl))
            {
                yield break;
            }

            using (var request = UnityWebRequest.Get(CombineApiUrl("/health")))
            {
                request.timeout = Mathf.Max(1, requestTimeoutSeconds);
                yield return request.SendWebRequest();
                _serverReachable = request.result == UnityWebRequest.Result.Success;
            }
        }

        private IEnumerator CheckDeviceIdentity()
        {
            DeviceIdentity.Initialize();
            _deviceAuthorized = DeviceIdentity.IsServerAuthorized;
            Debug.Log("LoveChronicle DeviceID: " + DeviceIdentity.DeviceId +
                      "; local profile: " + DeviceIdentity.ProfileId + ".");

            if (!_serverReachable)
            {
                yield break;
            }

            var body = new DeviceAccessRequest
            {
                deviceId = DeviceIdentity.DeviceId,
                requestedProfileId = DeviceIdentity.ProfileId,
                platform = Application.platform.ToString(),
                appVersion = Application.version
            };
            var json = JsonUtility.ToJson(body);

            using (var request = new UnityWebRequest(CombineApiUrl("/api/v1/devices/check"), "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = Mathf.Max(1, requestTimeoutSeconds);
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    yield break;
                }

                var response = JsonUtility.FromJson<DeviceAccessResponse>(request.downloadHandler.text);
                if (response == null || !response.success)
                {
                    yield break;
                }

                _deviceAuthorized = response.authorized;
                DeviceIdentity.ApplyServerAccess(response.authorized, response.profileId);
            }
        }

        private IEnumerator WaitForAuthorization()
        {
            SetMessage("ЭТОТ DEVICE ID ПОКА НЕ ДОБАВЛЕН В БЕЛЫЙ СПИСОК");
            while (!_deviceAuthorized)
            {
                yield return new WaitForSecondsRealtime(10f);
                yield return CheckServerConnection();
                yield return CheckDeviceIdentity();
            }
        }

        private IEnumerator ShuffleRegularMessages(List<string> remainingMessages)
        {
            var minimum = Mathf.Max(0.2f, regularMessageChangeRangeSeconds.x);
            var maximum = Mathf.Max(minimum, regularMessageChangeRangeSeconds.y);
            while (remainingMessages.Count > 0)
            {
                yield return new WaitForSecondsRealtime(UnityEngine.Random.Range(minimum, maximum));
                SetMessage(TakeRandomRegularMessage(remainingMessages));
            }

            _messageShuffle = null;
        }

        private List<string> CreateRegularMessagePool()
        {
            var messages = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var message in regularLoadingMessages ?? Array.Empty<string>())
            {
                if (!string.IsNullOrWhiteSpace(message) && seen.Add(message.Trim()))
                {
                    messages.Add(message);
                }
            }

            return messages;
        }

        private static string TakeRandomRegularMessage(List<string> remainingMessages)
        {
            if (remainingMessages.Count == 0)
            {
                return string.Empty;
            }

            var index = UnityEngine.Random.Range(0, remainingMessages.Count);
            var message = remainingMessages[index];
            remainingMessages.RemoveAt(index);
            return message;
        }

        private IEnumerator FadeInLoadingInterface()
        {
            if (presentationCanvasGroup == null)
            {
                yield break;
            }

            var elapsed = 0f;
            while (elapsed < loadingUiFadeInSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                presentationCanvasGroup.alpha = Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.Clamp01(elapsed / loadingUiFadeInSeconds));
                yield return null;
            }

            presentationCanvasGroup.alpha = 1f;
        }

        private IEnumerator ActivateMainScene()
        {
            while (_mainSceneLoad.progress < 0.9f)
            {
                yield return null;
            }

            if (presentationCanvasGroup != null)
            {
                presentationCanvasGroup.interactable = false;
                presentationCanvasGroup.blocksRaycasts = true;
                yield return FadeLoadingContent();
                if (transitionPauseSeconds > 0f)
                {
                    yield return new WaitForSecondsRealtime(transitionPauseSeconds);
                }

                PrepareTransitionCurtain();
                Canvas.ForceUpdateCanvases();
                yield return null;
                yield return new WaitForEndOfFrame();
            }

            DisableTemporaryAudioListener();

            _mainSceneLoad.allowSceneActivation = true;
            while (!_mainSceneLoad.isDone)
            {
                yield return null;
            }
            GameUpdateLoader.ConfirmMainSceneLoaded();

            if (presentationCanvasGroup == null)
            {
                Destroy(gameObject);
                yield break;
            }

            if (blackBackgroundImage != null)
            {
                blackBackgroundImage.gameObject.SetActive(false);
            }

            yield return FadeTransitionCurtain();
            presentationCanvasGroup.blocksRaycasts = false;
            Destroy(gameObject);
        }

        private void PrepareTransitionCurtain()
        {
            if (_transitionCurtainImage != null)
            {
                return;
            }

            var canvas = GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.overrideSorting = true;
                canvas.sortingOrder = short.MaxValue;
            }

            var curtainObject = new GameObject(
                "SceneFadeCurtain",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            curtainObject.layer = gameObject.layer;
            curtainObject.transform.SetParent(transform, false);
            curtainObject.transform.SetAsLastSibling();

            var curtainRect = curtainObject.GetComponent<RectTransform>();
            curtainRect.anchorMin = Vector2.zero;
            curtainRect.anchorMax = Vector2.one;
            curtainRect.pivot = new Vector2(0.5f, 0.5f);
            curtainRect.anchoredPosition = Vector2.zero;
            curtainRect.sizeDelta = Vector2.zero;
            curtainRect.localScale = Vector3.one;

            _transitionCurtainImage = curtainObject.GetComponent<Image>();
            _transitionCurtainImage.color = Color.black;
            _transitionCurtainImage.raycastTarget = true;
        }

        private IEnumerator FadeTransitionCurtain()
        {
            if (_transitionCurtainImage == null)
            {
                yield return new WaitForSecondsRealtime(sceneFadeSeconds);
                yield break;
            }

            var baseColor = Color.black;
            _transitionCurtainImage.color = baseColor;
            var elapsed = 0f;
            while (elapsed < sceneFadeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                var normalized = Mathf.Clamp01(elapsed / sceneFadeSeconds);
                var color = baseColor;
                color.a = baseColor.a * (1f - Mathf.SmoothStep(0f, 1f, normalized));
                _transitionCurtainImage.color = color;
                yield return null;
            }

            var transparent = baseColor;
            transparent.a = 0f;
            _transitionCurtainImage.color = transparent;
            _transitionCurtainImage.raycastTarget = false;
        }

        private IEnumerator FadeLoadingContent()
        {
            var loadBarColor = loadBarImage != null ? loadBarImage.color : Color.white;
            var loadingLabelColor = _loadingLabelImage != null ? _loadingLabelImage.color : Color.white;
            var loadingBatteryColor = _loadingBatteryImage != null ? _loadingBatteryImage.color : Color.white;
            var messageColor = messageText != null ? messageText.color : Color.white;
            var percentageColor = percentageText != null ? percentageText.color : Color.white;
            var elapsed = 0f;

            while (elapsed < loadingContentFadeSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                var alpha = 1f - Mathf.SmoothStep(0f, 1f, elapsed / loadingContentFadeSeconds);
                SetGraphicAlpha(loadBarImage, loadBarColor, alpha);
                SetGraphicAlpha(_loadingLabelImage, loadingLabelColor, alpha);
                SetGraphicAlpha(_loadingBatteryImage, loadingBatteryColor, alpha);
                SetGraphicAlpha(messageText, messageColor, alpha);
                SetGraphicAlpha(percentageText, percentageColor, alpha);
                yield return null;
            }

            SetGraphicAlpha(loadBarImage, loadBarColor, 0f);
            SetGraphicAlpha(_loadingLabelImage, loadingLabelColor, 0f);
            SetGraphicAlpha(_loadingBatteryImage, loadingBatteryColor, 0f);
            SetGraphicAlpha(messageText, messageColor, 0f);
            SetGraphicAlpha(percentageText, percentageColor, 0f);
        }

        private static void SetGraphicAlpha(Graphic graphic, Color baseColor, float alpha)
        {
            if (graphic == null)
            {
                return;
            }

            baseColor.a *= Mathf.Clamp01(alpha);
            graphic.color = baseColor;
        }

        private IEnumerator WaitForMinimumPhaseDuration(float phaseStartedAt, float minimumSeconds)
        {
            var remaining = minimumSeconds - (Time.realtimeSinceStartup - phaseStartedAt);
            if (remaining > 0f)
            {
                yield return new WaitForSecondsRealtime(remaining);
            }
        }

        private void OnLoadBarTapped()
        {
            if (!_acceptingTaps || _currentFrame >= LastLoadBarFrame())
            {
                return;
            }

            StopFirstLaunchLoadBarDrain();
            StopLastSegmentBlink();

            _tapCount++;
            var frame = Mathf.Min(LastLoadBarFrame(), _currentFrame + 1);
            SetLoadBarFrame(frame);
            PlayTapSound(frame >= LastLoadBarFrame());

            if (!Application.isPlaying)
            {
                return;
            }

            if (frame < LastLoadBarFrame())
            {
                StartFirstLaunchLoadBarDrain(firstLaunchDrainStepSeconds);
            }

            if (_tapPulse != null)
            {
                StopCoroutine(_tapPulse);
            }

            _tapPulse = StartCoroutine(PulseLoadBar());
        }

        private void ConfigureTapAudio()
        {
#if UNITY_EDITOR
            // In the Editor, always resolve the latest file at this path. This keeps
            // testing functional even when the WAV and its .meta/GUID were replaced.
            var latestEndLoadSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/_Game/Sounds/LoadScene/endload.wav");
            if (latestEndLoadSound != null)
            {
                endLoadSound = latestEndLoadSound;
            }
#endif

            if (FindFirstObjectByType<AudioListener>() == null)
            {
                _temporaryAudioListener = gameObject.AddComponent<AudioListener>();
            }

            _tapAudioSource = GetComponent<AudioSource>();
            if (_tapAudioSource == null)
            {
                _tapAudioSource = gameObject.AddComponent<AudioSource>();
            }

            _tapAudioSource.playOnAwake = false;
            _tapAudioSource.loop = false;
            _tapAudioSource.spatialBlend = 0f;
            _tapAudioSource.ignoreListenerPause = true;

            _endLoadAudioSource = gameObject.AddComponent<AudioSource>();
            _endLoadAudioSource.playOnAwake = false;
            _endLoadAudioSource.loop = false;
            _endLoadAudioSource.spatialBlend = 0f;
            _endLoadAudioSource.ignoreListenerPause = true;
            _endLoadAudioSource.priority = 0;
            _endLoadAudioSource.volume = endLoadVolume;
            _endLoadAudioSource.bypassEffects = true;
            _endLoadAudioSource.bypassListenerEffects = true;
            _endLoadAudioSource.bypassReverbZones = true;
            OnAudioSettingsChanged(AudioChannel.SoundEffects);

            if (loadingTapSounds == null)
            {
                return;
            }

            foreach (var clip in loadingTapSounds)
            {
                if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
                {
                    clip.LoadAudioData();
                }
            }

            if (endLoadSound != null && endLoadSound.loadState == AudioDataLoadState.Unloaded)
            {
                endLoadSound.LoadAudioData();
            }
        }

        private void DisableTemporaryAudioListener()
        {
            if (_temporaryAudioListener == null)
            {
                return;
            }

            _temporaryAudioListener.enabled = false;
            Destroy(_temporaryAudioListener);
            _temporaryAudioListener = null;
        }

        private void PlayTapSound(bool completesLoadBar)
        {
            if (!GameAudioSettings.IsEnabled(AudioChannel.SoundEffects) ||
                _tapAudioSource == null || loadingTapSounds == null || loadingTapSounds.Length == 0)
            {
                return;
            }

            var clipIndex = completesLoadBar ? loadingTapSounds.Length - 1 : 0;
            var clip = loadingTapSounds[clipIndex];
            if (clip != null)
            {
                _tapAudioSource.PlayOneShot(clip, loadingTapVolume);
            }
        }

        private void OnAudioSettingsChanged(AudioChannel channel)
        {
            if (channel == AudioChannel.SoundEffects)
            {
                GameAudioSettings.Apply(_tapAudioSource, channel);
                GameAudioSettings.Apply(_endLoadAudioSource, channel);
            }
        }

        private IEnumerator PulseLoadBar()
        {
            if (loadBarImage == null)
            {
                yield break;
            }

            var rect = loadBarImage.rectTransform;
            var baseScale = Vector3.one;
            const float duration = 0.14f;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var pulse = Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI) * 0.055f;
                rect.localScale = baseScale * (1f + pulse);
                yield return null;
            }

            rect.localScale = baseScale;
            _tapPulse = null;
        }

        private void ConfigureMessagePlacement(bool firstLaunch)
        {
            if (messageText == null)
            {
                return;
            }

            var rect = messageText.rectTransform;
            if (firstLaunch)
            {
                // The first-launch layout is authored in the scene. Keeping it here
                // untouched means Inspector changes to Y, size and typography work.
                return;
            }

            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 110f);
            rect.sizeDelta = new Vector2(940f, 190f);
        }

        private void SetMessage(string value)
        {
            if (messageText != null)
            {
                messageText.text = value ?? string.Empty;
            }
        }

        private void SetPercentage(int percentage, long received = 0, long total = 0)
        {
            if (percentageText != null)
            {
                var value = Mathf.Clamp(percentage, 0, 100) + "%";
                percentageText.rectTransform.sizeDelta = new Vector2(880, percentageText.rectTransform.sizeDelta.y);
                percentageText.richText = true;
                if (total > 0)
                    value += string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        " <size=65%>({0:F1}/{1:F1}MB)</size>", received / 1048576d, total / 1048576d);
                percentageText.text = value;
            }
        }

        private void SetLoadBarFrame(int frameIndex)
        {
            if (loadBarImage == null || loadBarFrames == null || loadBarFrames.Length == 0)
            {
                return;
            }

            _currentFrame = Mathf.Clamp(frameIndex, 0, loadBarFrames.Length - 1);
            loadBarImage.sprite = loadBarFrames[_currentFrame];
            UpdateIndicatorUv(_loadingBatteryImage, _currentFrame, 0f, 8f);
        }

        private void CreateSeparatedLoadingIndicator()
        {
            if (loadBarImage == null || loadBarFrames == null || loadBarFrames.Length == 0 ||
                loadBarFrames[0] == null || loadBarFrames[0].texture == null)
            {
                return;
            }

            var indicatorRect = loadBarImage.rectTransform;
            var indicatorWidth = indicatorRect.sizeDelta.x;
            var indicatorHeight = indicatorRect.sizeDelta.y;
            if (indicatorWidth <= 0f || indicatorHeight <= 0f)
            {
                return;
            }

            _loadingLabelImage = CreateIndicatorPart(
                "LoadingLabelAnimated",
                indicatorRect,
                new Vector2(0f, indicatorHeight * 5f / 14f),
                new Vector2(indicatorWidth, indicatorHeight * 4f / 14f));
            _loadingBatteryImage = CreateIndicatorPart(
                "LoadingBattery",
                indicatorRect,
                new Vector2(0f, -indicatorHeight * 3f / 14f),
                new Vector2(indicatorWidth, indicatorHeight * 8f / 14f));

            UpdateIndicatorUv(_loadingLabelImage, 0, 10f, 4f);
            UpdateIndicatorUv(_loadingBatteryImage, 0, 0f, 8f);
            loadBarImage.enabled = false;
        }

        private RawImage CreateIndicatorPart(
            string objectName,
            RectTransform parent,
            Vector2 position,
            Vector2 size)
        {
            var partObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            partObject.layer = gameObject.layer;
            partObject.transform.SetParent(parent, false);

            var rect = partObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;

            var image = partObject.GetComponent<RawImage>();
            image.texture = loadBarFrames[0].texture;
            image.color = loadBarImage.color;
            image.raycastTarget = false;
            return image;
        }

        private IEnumerator AnimateLoadingLabel()
        {
            while (_loadingLabelImage != null && loadBarFrames != null && loadBarFrames.Length > 0)
            {
                UpdateIndicatorUv(_loadingLabelImage, _loadingLabelFrame, 10f, 4f);
                _loadingLabelFrame = (_loadingLabelFrame + 1) % loadBarFrames.Length;
                yield return new WaitForSecondsRealtime(loadingLabelFrameSeconds);
            }

            _loadingLabelLoop = null;
        }

        private void UpdateIndicatorUv(RawImage image, int frameIndex, float cropBottomPixels, float cropHeightPixels)
        {
            if (image == null || loadBarFrames == null || loadBarFrames.Length == 0)
            {
                return;
            }

            frameIndex = Mathf.Clamp(frameIndex, 0, loadBarFrames.Length - 1);
            var frame = loadBarFrames[frameIndex];
            if (frame == null || frame.texture == null)
            {
                return;
            }

            var texture = frame.texture;
            var spriteRect = frame.rect;
            image.texture = texture;
            image.uvRect = new Rect(
                spriteRect.x / texture.width,
                (spriteRect.y + cropBottomPixels) / texture.height,
                spriteRect.width / texture.width,
                cropHeightPixels / texture.height);
        }

        private int FrameForPercentage(int percentage)
        {
            if (loadBarFrames == null || loadBarFrames.Length <= 1)
            {
                return 0;
            }

            return Mathf.FloorToInt(Mathf.Clamp01(percentage / 100f) * (loadBarFrames.Length - 1));
        }

        private int InteractiveStallFrame()
        {
            return Mathf.Max(0, LastLoadBarFrame() - requiredLoadBarTaps);
        }

        private int LastLoadBarFrame()
        {
            return loadBarFrames == null ? 0 : Mathf.Max(0, loadBarFrames.Length - 1);
        }

        private string FirstLaunchMessage(int index)
        {
            return firstLaunchMessages != null && index >= 0 && index < firstLaunchMessages.Length
                ? firstLaunchMessages[index]
                : string.Empty;
        }

        private string CombineApiUrl(string path)
        {
            return apiBaseUrl.TrimEnd('/') + path;
        }

        private bool ShouldRunFirstLaunch()
        {
#if UNITY_EDITOR
            var resetRequestPath = System.IO.Path.GetFullPath(System.IO.Path.Combine(
                Application.dataPath,
                "..",
                "Library",
                EditorFirstLaunchResetRequestFile));
            if (System.IO.File.Exists(resetRequestPath))
            {
                System.IO.File.Delete(resetRequestPath);
                PlayerPrefs.DeleteKey("LoveChronicle.Loading.FirstLaunchCompleted.v1");
                PlayerPrefs.DeleteKey(FirstLaunchCompletedKey);
                PlayerPrefs.Save();
                Debug.Log("LoveChronicle: запрос на повторный запуск мини-игры выполнен.");
                return true;
            }

            if (previewRegularLaunchInEditor)
            {
                return false;
            }
#endif
            return PlayerPrefs.GetInt(FirstLaunchCompletedKey, 0) == 0;
        }

        private static void MarkFirstLaunchComplete()
        {
            PlayerPrefs.SetInt(FirstLaunchCompletedKey, 1);
            PlayerPrefs.Save();
        }

        [Serializable]
        private sealed class DeviceAccessRequest
        {
            public string deviceId;
            public string requestedProfileId;
            public string platform;
            public string appVersion;
        }

        [Serializable]
        private sealed class DeviceAccessResponse
        {
            public bool success;
            public string deviceId;
            public bool authorized;
            public string profileId;
        }

        private sealed class CompletionStar
        {
            public CompletionStar(
                RectTransform rect,
                Image horizontal,
                Image vertical,
                Vector2 startPosition,
                Vector2 endPosition,
                float delay,
                Color baseColor)
            {
                Rect = rect;
                Horizontal = horizontal;
                Vertical = vertical;
                StartPosition = startPosition;
                EndPosition = endPosition;
                Delay = delay;
                BaseColor = baseColor;
            }

            public RectTransform Rect { get; }
            public Image Horizontal { get; }
            public Image Vertical { get; }
            public Vector2 StartPosition { get; }
            public Vector2 EndPosition { get; }
            public float Delay { get; }
            public Color BaseColor { get; }
        }
    }
}
