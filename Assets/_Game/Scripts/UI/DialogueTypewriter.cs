using System;
using System.Collections;
using LoveChronicle.Audio;
using TMPro;
using UnityEngine;

namespace LoveChronicle.UI
{
    public static class DialogueTypewriter
    {
        public static IEnumerator Reveal(TMP_Text label, string line, float charactersPerSecond, Func<bool> skip = null)
        {
            label.text = line;
            label.maxVisibleCharacters = 0;
            label.ForceMeshUpdate();

            var totalCharacters = label.textInfo.characterCount;
            var visibleCharacters = 0;
            var elapsed = 0f;
            while (visibleCharacters < totalCharacters)
            {
                if (skip != null && skip())
                {
                    GameAudioController.StopDialogueLetters();
                    break;
                }

                elapsed += Time.unscaledDeltaTime;
                var next = Mathf.Min(totalCharacters, Mathf.FloorToInt(elapsed * charactersPerSecond));
                if (next != visibleCharacters)
                {
                    for (var i = visibleCharacters; i < next; i++)
                    {
                        if (!char.IsWhiteSpace(label.textInfo.characterInfo[i].character))
                        {
                            GameAudioController.PlayDialogueLetter();
                            break;
                        }
                    }
                    label.maxVisibleCharacters = next;
                    visibleCharacters = next;
                }

                yield return null;
            }

            label.maxVisibleCharacters = int.MaxValue;
        }
    }
}
