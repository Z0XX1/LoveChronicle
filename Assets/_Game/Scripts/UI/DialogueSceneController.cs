using System.Collections;
using System.Linq;
using LoveChronicle.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LoveChronicle.UI
{
    public sealed class DialogueSceneController : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float fadeSeconds = 1f;
        [SerializeField] private Sprite rotationIcon;
        [SerializeField] private Sprite rotationMessage;
        [SerializeField] private PigDialogueView dialogueView;
        [SerializeField, Min(0f)] private float knockPauseSeconds = 0.35f;
        [SerializeField, Min(0f)] private float reactionPauseSeconds = 2f;
        [Header("Welcome achievement")]
        [SerializeField] private Sprite achievementPlaque;
        [SerializeField] private TMP_FontAsset achievementFont;

        private Coroutine _dialogue;
        private bool _returning;
        private bool _finishingWelcome;
        private AchievementNotification _achievementNotification;

        private void Awake()
        {
            SceneTransition.SetOrientation(ScreenOrientation.LandscapeLeft);
            dialogueView.Initialize();
        }

        private void Start()
        {
            if (DialogueProgress.Load() == null || AchievementProgress.CanReplayWelcome)
            {
                _dialogue = StartCoroutine(WelcomeDialogue());
            }
            else
            {
                _dialogue = StartCoroutine(PlayPublishedDialogue());
            }
        }

        private IEnumerator PlayPublishedDialogue()
        {
            var script = RemoteGameProgress.NextDialogue;
            if (script == null)
            {
                dialogueView.ShowIdle();
                _dialogue = null;
                yield break;
            }

            var run = RemoteGameProgress.Begin(script);
            var node = script.FindNode(run.currentNodeId);
            if (node == null)
            {
                dialogueView.ShowIdle();
                _dialogue = null;
                yield break;
            }
            yield return dialogueView.OpenWindow();
            dialogueView.AlignPublishedPigToFrame();
            yield return dialogueView.RevealPig(node.emotion);
            while (!run.completed && (node = script.FindNode(run.currentNodeId)) != null)
            {
                dialogueView.SetEmotion(node.emotion);
                var hasAnswers = node.answers.Length > 0;
                yield return dialogueView.Say(node.text, !hasAnswers);
                if (hasAnswers) yield return dialogueView.Choose(node.answers.Select(answer => answer.text).ToArray());
                RemoteGameProgress.Advance(run, node, hasAnswers ? dialogueView.SelectedAnswer : -1);
            }
            _dialogue = null;
            ReturnToMain();
        }

        private void OnDestroy()
        {
            RemoteGameProgress.CancelSync();
            if (_achievementNotification != null) Destroy(_achievementNotification.gameObject);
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
            if (_returning || _finishingWelcome || SceneTransition.IsRunning)
            {
                return;
            }

            _returning = true;
            if (_dialogue != null)
            {
                StopCoroutine(_dialogue);
                _dialogue = null;
            }
            dialogueView.DisableInput();
            GameAudioController.Play(GameSound.DialogueExit);
            SceneTransition.Load("Main", ScreenOrientation.Portrait, fadeSeconds, rotationIcon, rotationMessage);
        }

        private IEnumerator WelcomeDialogue()
        {
            yield return dialogueView.WaitForKnocks();
            yield return new WaitForSecondsRealtime(knockPauseSeconds);
            yield return dialogueView.OpenWindow();
            yield return dialogueView.Say("А, уже иду уже иду!");
            yield return dialogueView.RevealPig(10);

            yield return dialogueView.Say("Добро пожаловать моя девочка!");
            yield return dialogueView.Say("Что, удивлена что тут такое есть? Хехе.", false);
            yield return dialogueView.Choose("Афигеть!", "Ваще нет.");

            if (dialogueView.SelectedAnswer == 1)
            {
                dialogueView.SetEmotion(6);
                yield return dialogueView.Say("Ну ладно( Не думал что это для тебя дефолт...");
                yield return dialogueView.Say("Если хочешь забрать ачивку сразу, то забирай и уходи отсюда.", false);
                yield return FinishWelcome(WelcomeDialogueProgress.Offended);
                yield break;
            }

            dialogueView.SetEmotion(3);
            yield return dialogueView.Say("Да! Прикинь! Это хозяин подготовил заранее чтобы как-то разнообразить эту игрушку.");
            dialogueView.SetEmotion(1);
            yield return dialogueView.Say("Вообще ты наверное немного в ступоре что тут происходит, но давай я объясню.");
            yield return dialogueView.Say("Смотри, всё что ты тут видишь это визуальная новелла от моего хозяина специально для любимой!");
            yield return dialogueView.Say("Все диалоги которые у тебя будут со мной, будут написаны лично хозяином для тебя прямо в реальном времени!");
            yield return dialogueView.Say("И за каждый пройденный диалог, ты будешь получать какие-то награды.");
            yield return dialogueView.Say("Будь то монетки, билетики или достижения.");
            dialogueView.SetEmotion(11);
            yield return dialogueView.Say("А может и что-то поинтереснее...");
            dialogueView.SetEmotion(10);
            yield return dialogueView.Say("Лады! Давай пока не об этом, лучше расскажу тебе что-нибудь ещё.", false);
            yield return dialogueView.Choose("Почему тут ваще есть новелла?");

            dialogueView.SetEmotion(11);
            yield return dialogueView.Say("Вообще я не знаю почему он её сделал, ведь он жёсткий хейтер новелл...");
            dialogueView.SetEmotion(1);
            yield return dialogueView.Say("Но может быть специально для любимой он сделал её прикольной и интересной!");
            dialogueView.SetEmotion(10);
            yield return dialogueView.Say("Ведь функция диалогов в реальном времени, это очень крутая функция!");
            yield return dialogueView.Say("И для меня это что-то типа...");
            dialogueView.SetEmotion(4);
            yield return new WaitForSecondsRealtime(reactionPauseSeconds);
            dialogueView.SetEmotion(10);
            yield return dialogueView.Say("Ну ты поняла хехе.");
            dialogueView.SetEmotion(1);
            yield return dialogueView.Say("В общем, надеюсь тебе сё понятно, а пока иди потыкайся в игрушке и заходи ко мне через 5 минуток.");
            yield return dialogueView.Say("Ты увидишь над кнопкой такой красный маячок-напоминание о том, что можешь ко мне зайти.");
            dialogueView.SetEmotion(12);
            yield return dialogueView.Say("Ну сё, давай любимая, приятного пользования! Надеюсь ожидания стоили того!", false);
            yield return FinishWelcome(WelcomeDialogueProgress.Welcomed);
        }

        private IEnumerator FinishWelcome(string outcome)
        {
            _finishingWelcome = true;
            dialogueView.DisableInput();
            DialogueProgress.Complete(outcome);
            RemoteGameProgress.RestoreDialogueAchievements();
            yield return new WaitForSecondsRealtime(1f);
            if (AchievementProgress.IsPending(AchievementProgress.WelcomeDialogue))
            {
                _achievementNotification = AchievementNotification.Create(achievementPlaque, achievementFont,
                    new Vector2(2340, 1080), automatic: false);
                yield return _achievementNotification.PresentPending(AchievementProgress.WelcomeDialogue);
            }
            _finishingWelcome = false;
            _dialogue = null;
            ReturnToMain();
        }
    }
}
