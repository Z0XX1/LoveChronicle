using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.Calendar
{
    public sealed class SwingEasterEggController : MonoBehaviour
    {
        [Header("Secret")]
        [SerializeField] private string secretId = "secretSwing";
        [SerializeField] private int requiredClicks = 3;
        [SerializeField] private float maximumClickIntervalSeconds = 3f;

        [Header("Animation")]
        [SerializeField] private float framesPerSecond = 12f;
        [SerializeField] private Image swingImage;
        [SerializeField] private Button clickArea;
        [SerializeField] private Sprite[] frames;
        [SerializeField] private CalendarController progressController;

        private int _consecutiveClicks;
        private float _lastClickTime = float.NegativeInfinity;
        private Coroutine _animation;

        private void Awake()
        {
            requiredClicks = Mathf.Max(1, requiredClicks);
            maximumClickIntervalSeconds = Mathf.Max(0.1f, maximumClickIntervalSeconds);
            framesPerSecond = Mathf.Max(1f, framesPerSecond);

            ShowStaticFrame();
        }

        private void Start()
        {
            if (progressController == null)
            {
                progressController = FindFirstObjectByType<CalendarController>();
            }

            if (clickArea != null)
            {
                clickArea.onClick.RemoveListener(OnSwingClicked);
                clickArea.onClick.AddListener(OnSwingClicked);
            }

            if (progressController != null)
            {
                progressController.SecretsChanged += RefreshFromProgress;
            }

            RefreshFromProgress();
        }

        private void OnDestroy()
        {
            if (clickArea != null)
            {
                clickArea.onClick.RemoveListener(OnSwingClicked);
            }

            if (progressController != null)
            {
                progressController.SecretsChanged -= RefreshFromProgress;
            }
        }

        private void OnSwingClicked()
        {
            if (progressController == null || progressController.IsSecretUnlocked(secretId))
            {
                return;
            }

            var now = Time.unscaledTime;
            if (now - _lastClickTime > maximumClickIntervalSeconds)
            {
                _consecutiveClicks = 0;
            }

            _lastClickTime = now;
            _consecutiveClicks++;

            if (_consecutiveClicks < requiredClicks)
            {
                return;
            }

            _consecutiveClicks = 0;
            progressController.UnlockSecret(secretId);
        }

        private void RefreshFromProgress()
        {
            var shouldAnimate = progressController != null && progressController.IsSecretUnlocked(secretId);
            if (shouldAnimate)
            {
                StartAnimation();
            }
            else
            {
                StopAnimation();
                ShowStaticFrame();
            }
        }

        private void StartAnimation()
        {
            if (_animation != null || swingImage == null || frames == null || frames.Length == 0)
            {
                return;
            }

            _animation = StartCoroutine(AnimateForever());
        }

        private void StopAnimation()
        {
            if (_animation == null)
            {
                return;
            }

            StopCoroutine(_animation);
            _animation = null;
        }

        private void ShowStaticFrame()
        {
            if (swingImage != null && frames != null && frames.Length > 0)
            {
                swingImage.sprite = frames[0];
            }
        }

        private IEnumerator AnimateForever()
        {
            var frameIndex = 0;
            var frameDelay = new WaitForSecondsRealtime(1f / framesPerSecond);

            while (true)
            {
                swingImage.sprite = frames[frameIndex];
                frameIndex = (frameIndex + 1) % frames.Length;
                yield return frameDelay;
            }
        }
    }
}
