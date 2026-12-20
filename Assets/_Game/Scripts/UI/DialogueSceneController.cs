using UnityEngine;
using UnityEngine.InputSystem;

namespace LoveChronicle.UI
{
    public sealed class DialogueSceneController : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float fadeSeconds = 1f;
        [SerializeField] private Sprite rotationIcon;
        [SerializeField] private Sprite rotationMessage;

        private void Awake()
        {
            SceneTransition.SetOrientation(ScreenOrientation.LandscapeLeft);
        }

        private void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                ReturnToMain();
            }
        }

        public void ReturnToMain()
        {
            SceneTransition.Load("Main", ScreenOrientation.Portrait, fadeSeconds, rotationIcon, rotationMessage);
        }
    }
}
