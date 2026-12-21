using LoveChronicle.Weather;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class DialogueSceneButton : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float fadeSeconds = 1f;
        [SerializeField] private Sprite rotationIcon;
        [SerializeField] private Sprite rotationMessage;
        [SerializeField] private Sprite notificationSprite;
        [SerializeField, Min(1f)] private float notificationHeight = 84f;
        [SerializeField] private Vector2 notificationOffset = new Vector2(-2f, 36f);

        private Button _button;
        private Image _notification;
        private RectTransform _notificationOverlayParent;
        private float _nextNotificationCheck;

        private void Awake()
        {
            _button = GetComponent<Button>();

            if (notificationSprite != null)
            {
                var notificationObject = new GameObject("Notification", typeof(RectTransform), typeof(Image));
                notificationObject.layer = gameObject.layer;
                var rect = notificationObject.GetComponent<RectTransform>();
                rect.SetParent(transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
                rect.anchoredPosition = notificationOffset;
                rect.sizeDelta = new Vector2(notificationHeight * notificationSprite.rect.width / notificationSprite.rect.height,
                    notificationHeight);
                _notification = notificationObject.GetComponent<Image>();
                _notification.sprite = notificationSprite;
                _notification.preserveAspect = true;
                _notification.raycastTarget = false;
            }
        }

        private void OnEnable()
        {
            _button.onClick.AddListener(OpenDialogue);
            RefreshNotification();
        }

        private void Start()
        {
            var weather = GetComponentInParent<WeatherController>();
            var snowLayer = weather != null ? weather.SnowLayer : null;
            if (_notification == null || snowLayer == null)
            {
                return;
            }

            // Draw above the snow while keeping the marker within the sliding main page.
            _notificationOverlayParent = snowLayer.parent as RectTransform;
            var rect = _notification.rectTransform;
            rect.SetParent(_notificationOverlayParent, false);
            rect.SetSiblingIndex(snowLayer.GetSiblingIndex() + 1);
            UpdateNotificationPosition();
        }

        private void OnDisable()
        {
            _button.onClick.RemoveListener(OpenDialogue);
            if (_notification != null)
            {
                _notification.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_notificationOverlayParent != null && _notification != null)
            {
                Destroy(_notification.gameObject);
            }
        }

        private void OpenDialogue()
        {
            if (AchievementProgress.CanReplayWelcome)
            {
                SceneTransition.Load("Dialogue", ScreenOrientation.LandscapeLeft, fadeSeconds, rotationIcon, rotationMessage);
                return;
            }
            var progress = DialogueProgress.Load();
            if (progress != null && progress.IsCoolingDown)
            {
                SceneTransition.ShowDialogueCooldown(progress.outcome, fadeSeconds);
                return;
            }

            if (progress != null && RemoteGameProgress.NextDialogue == null)
            {
                SceneTransition.ShowNoDialogue(fadeSeconds);
                return;
            }

            SceneTransition.Load("Dialogue", ScreenOrientation.LandscapeLeft, fadeSeconds, rotationIcon, rotationMessage);
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextNotificationCheck)
            {
                RefreshNotification();
            }
        }

        private void LateUpdate()
        {
            if (_notificationOverlayParent != null && _notification != null && _notification.gameObject.activeSelf)
            {
                UpdateNotificationPosition();
            }
        }

        private void UpdateNotificationPosition()
        {
            var buttonRect = (RectTransform)transform;
            var topRight = buttonRect.rect.max + notificationOffset;
            var rect = _notification.rectTransform;
            rect.position = buttonRect.TransformPoint(topRight);
            rect.localScale = new Vector3(
                _notificationOverlayParent.InverseTransformVector(buttonRect.TransformVector(Vector3.right)).magnitude,
                _notificationOverlayParent.InverseTransformVector(buttonRect.TransformVector(Vector3.up)).magnitude,
                1f);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                RefreshNotification();
            }
        }

        private void RefreshNotification()
        {
            _nextNotificationCheck = Time.unscaledTime + 0.5f;
            if (_notification != null)
            {
                var progress = DialogueProgress.Load();
                _notification.gameObject.SetActive(isActiveAndEnabled && progress != null && !progress.IsCoolingDown &&
                                                   RemoteGameProgress.NextDialogue != null);
            }
        }
    }
}
