using TMPro;
using UnityEngine.EventSystems;

namespace LoveChronicle.Diary
{
    public sealed class DiaryNameInputField : TMP_InputField
    {
        public override void OnDeselect(BaseEventData eventData)
        {
            // The confirm button can take focus before TMP has polled the final keyboard text.
            if (isFocused && touchScreenKeyboard != null && text != touchScreenKeyboard.text)
                text = touchScreenKeyboard.text;

            base.OnDeselect(eventData);
        }
    }
}
