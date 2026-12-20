using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    [DisallowMultipleComponent]
    public sealed class PeriodicSpriteAnimator : MonoBehaviour
    {
        [SerializeField] private Image targetImage;
        [SerializeField] private Sprite[] frames;
        [SerializeField, Min(0f), Tooltip("Seconds between animation starts. Zero plays continuously.")]
        private float animationIntervalSeconds = 0f;
        [SerializeField, Min(1f)] private float framesPerSecond = 10f;

        private Coroutine _animationLoop;

        private void OnEnable()
        {
            ShowRestFrame();
            if (targetImage != null && frames != null && frames.Length > 1)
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

            ShowRestFrame();
        }

        private void OnValidate()
        {
            animationIntervalSeconds = Mathf.Max(0f, animationIntervalSeconds);
            framesPerSecond = Mathf.Max(1f, framesPerSecond);
            if (!Application.isPlaying)
            {
                ShowRestFrame();
            }
        }

        private IEnumerator PlayPeriodically()
        {
            if (animationIntervalSeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(animationIntervalSeconds);
            }

            while (true)
            {
                var frameDelay = 1f / Mathf.Max(1f, framesPerSecond);
                for (var index = 0; index < frames.Length; index++)
                {
                    targetImage.sprite = frames[index];
                    yield return new WaitForSecondsRealtime(frameDelay);
                }

                ShowRestFrame();
                var restDelay = animationIntervalSeconds - frames.Length * frameDelay;
                if (restDelay > 0f)
                {
                    yield return new WaitForSecondsRealtime(restDelay);
                }
            }
        }

        private void ShowRestFrame()
        {
            if (targetImage != null && frames != null && frames.Length > 0)
            {
                targetImage.sprite = frames[frames.Length - 1];
            }
        }
    }
}
