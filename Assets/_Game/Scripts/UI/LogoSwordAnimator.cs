using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    public sealed class LogoSwordAnimator : MonoBehaviour
    {
        [SerializeField] private Image swordImage;
        [SerializeField] private Sprite[] frames;
        [SerializeField] private Image logoImage;
        [SerializeField] private Sprite summerLogo;
        [SerializeField] private Sprite[] winterFrames;
        [SerializeField] private float animationIntervalSeconds = 10f;
        [SerializeField] private float framesPerSecond = 12f;

        private Coroutine _animationLoop;
        private bool _winter;
        private bool _seasonAssigned;

        private bool HasWinterFrames => logoImage != null && winterFrames != null && winterFrames.Length > 0;
        private Sprite[] ActiveFrames => _winter && HasWinterFrames ? winterFrames : frames;
        private Image ActiveImage => _winter && HasWinterFrames ? logoImage : swordImage;

        private void Awake()
        {
            ClampSettings();
            if (!_seasonAssigned)
            {
                _winter = HasWinterFrames && logoImage.sprite == winterFrames[winterFrames.Length - 1];
            }
            ShowStaticFrame();
        }

        private void OnEnable()
        {
            ShowStaticFrame();
            if (_animationLoop == null && ActiveImage != null && ActiveFrames != null && ActiveFrames.Length > 0)
            {
                _animationLoop = StartCoroutine(PlayPeriodically());
            }
        }

        private void OnDisable()
        {
            if (_animationLoop != null)
            {
                StopCoroutine(_animationLoop);
                _animationLoop = null;
            }

            ShowStaticFrame();
        }

        private void OnValidate()
        {
            ClampSettings();
        }

        public void SetWinter(bool winter)
        {
            winter = winter && HasWinterFrames;
            _seasonAssigned = true;
            if (_winter == winter)
            {
                return;
            }

            if (_animationLoop != null)
            {
                StopCoroutine(_animationLoop);
                _animationLoop = null;
            }

            _winter = winter;
            ShowStaticFrame();
            if (isActiveAndEnabled && ActiveImage != null && ActiveFrames != null && ActiveFrames.Length > 0)
            {
                _animationLoop = StartCoroutine(PlayPeriodically());
            }
        }

        private IEnumerator PlayPeriodically()
        {
            yield return new WaitForSecondsRealtime(animationIntervalSeconds);

            while (true)
            {
                var frameDelaySeconds = 1f / framesPerSecond;
                var activeFrames = ActiveFrames;
                var activeImage = ActiveImage;
                for (var frameIndex = 0; frameIndex < activeFrames.Length; frameIndex++)
                {
                    activeImage.sprite = activeFrames[frameIndex];
                    yield return new WaitForSecondsRealtime(frameDelaySeconds);
                }

                ShowStaticFrame();

                // Keep animation starts spaced by the configured interval rather than
                // adding the animation duration on top of that interval.
                var animationDuration = activeFrames.Length * frameDelaySeconds;
                var delayBeforeNextStart = Mathf.Max(0.05f, animationIntervalSeconds - animationDuration);
                yield return new WaitForSecondsRealtime(delayBeforeNextStart);
            }
        }

        private void ShowStaticFrame()
        {
            if (swordImage != null && frames != null && frames.Length > 0)
            {
                swordImage.sprite = frames[0];
                swordImage.enabled = !_winter;
            }

            if (logoImage != null)
            {
                if (_winter && HasWinterFrames)
                {
                    logoImage.sprite = winterFrames[winterFrames.Length - 1];
                }
                else if (summerLogo != null)
                {
                    logoImage.sprite = summerLogo;
                }
            }
        }

        private void ClampSettings()
        {
            animationIntervalSeconds = Mathf.Max(0.1f, animationIntervalSeconds);
            framesPerSecond = Mathf.Max(1f, framesPerSecond);
        }
    }
}
