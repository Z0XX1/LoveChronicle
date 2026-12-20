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

        private Button _button;

        private void Awake()
        {
            _button = GetComponent<Button>();
        }

        private void OnEnable()
        {
            _button.onClick.AddListener(OpenDialogue);
        }

        private void OnDisable()
        {
            _button.onClick.RemoveListener(OpenDialogue);
        }

        private void OpenDialogue()
        {
            SceneTransition.Load("Dialogue", ScreenOrientation.LandscapeLeft, fadeSeconds, rotationIcon, rotationMessage);
        }
    }
}
