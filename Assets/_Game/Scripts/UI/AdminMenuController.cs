using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using LoveChronicle.Diary;
using LoveChronicle.Identity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoveChronicle.UI
{
    public sealed class AdminMenuController : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset dialogueFont;
        [SerializeField] private TMP_FontAsset interfaceFont;
        [SerializeField] private Sprite dropdownArrow;
        [SerializeField] private Sprite shopBackground;
        [SerializeField] private Material shopBlur;
        [SerializeField] private Sprite dialogueWindow;
        [SerializeField] private Sprite answerWindow;
        [SerializeField] private Sprite[] emotions;
        private const string Api = "/api/v1/admin/game";
        private static readonly string[] WeatherNames = { "Локальная настройка", "Ясно", "Переменная облачность", "Пасмурно", "Туман", "Морось", "Дождь", "Ливень", "Снег", "Снегопад", "Гроза", "Автоматически" };
        private static readonly string[] TimeNames = { "Локальная настройка", "Автоматически", "День", "Ночь" };
        private static readonly string[] SeasonNames = { "Локальная настройка", "Автоматически", "Зима", "Лето" };
        private AdminUi _ui, _previewUi;
        private RectTransform _root, _content, _modal, _tabs, _footer;
        private Button[] _tabButtons;
        private Button _refreshButton;
        private TMP_Text _status;
        private AdminDashboard _dashboard;
        private AuthoredDialogue _editing;
        private int _selectedNode;
        private int _tab;
        private bool _busy;
        private bool _editorDirty;
        private Func<bool> _diaryHasUnsavedChanges;
        private Func<bool> _environmentHasUnsavedChanges;
        private RenderTexture _previewBackground;
        private TMP_InputField _diaryEntry;
        private RectTransform _pageViewport;
        private float _diaryViewportHeight = -1f;
        private bool _showAdminAchievements;
        private AchievementIcons _achievementIcons;

        [Serializable] private sealed class TextPayload { public string text; }
        [Serializable] private sealed class Success { public bool success; }
        [Serializable] private sealed class CalendarPayload { public int remainingDays; }
        [Serializable] private sealed class AchievementPayload { public bool unlocked; }

        private void Awake()
        {
            SceneTransition.SetOrientation(ScreenOrientation.Portrait);
            _ui = new AdminUi(interfaceFont, dropdownArrow);
            _previewUi = new AdminUi(dialogueFont);
            var canvas = Array.Find(FindObjectsByType<Canvas>(FindObjectsSortMode.None),
                candidate => candidate.gameObject.scene == gameObject.scene && candidate.isRootCanvas);
            if (canvas == null) return;
            var background = AdminUi.Rect(canvas.transform, "AdminBackground");
            AdminUi.Stretch(background);
            AdminUi.Image(background, AdminUi.Paper).raycastTarget = true;
            var safe = AdminUi.Rect(background, "AdminSafeArea");
            AdminUi.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            _root = _ui.Column(safe, "AdminPanel", 18, 10);
            AdminUi.Stretch(_root);
            var header = _ui.Row(_root, 72);
            _ui.Button(header, "Назад", Exit, 64, width: 152);
            var title = _ui.Heading(header, "Админ-панель", 42, 72);
            title.alignment = TextAlignmentOptions.Center;
            _refreshButton = _ui.Button(header, "Обновить", () => Navigate(() => StartCoroutine(Refresh())), 64, width: 178);
            _tabs = _ui.Row(_root, 64);
            _tabButtons = new[]
            {
                _ui.Button(_tabs, "Окружение", () => SelectTab(0)),
                _ui.Button(_tabs, "Дневник", () => SelectTab(1)),
                _ui.Button(_tabs, "Диалоги", () => SelectTab(2)),
                _ui.Button(_tabs, "Ачивки", () => SelectTab(3))
            };
            UpdateTabs();
            _content = _ui.Scroll(_root);
            _pageViewport = _content.GetComponentInParent<ScrollRect>().viewport;
            _footer = _ui.Row(_root, 68);
            _footer.gameObject.SetActive(false);
            _status = _ui.Label(_root, "", 28, 36);
            _status.color = AdminUi.Muted;
            _status.gameObject.SetActive(false);
            _tabs.gameObject.SetActive(false);
            _refreshButton.gameObject.SetActive(false);
            if (!DeviceIdentity.CanOpenAdmin)
            {
                SetStatus("Доступ разрешён только администратору.");
                return;
            }
            if (string.IsNullOrEmpty(GameServer.AdminKey)) ShowLogin();
            else StartCoroutine(Refresh());
        }

        private void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (_modal != null) CloseModal();
                else Exit();
            }
            if (_diaryEntry != null && Mathf.Abs(_pageViewport.rect.height - _diaryViewportHeight) >= 1f)
                FitDiaryEntry();
        }

        private void ShowLogin()
        {
            Clear();
            _tabs.gameObject.SetActive(false);
            _refreshButton.gameObject.SetActive(false);
            var card = _ui.Card(_content, "Login");
            _ui.Heading(card, "Вход администратора");
            _ui.Label(card, "Введи серверный админ-ключ.", 33);
            var key = _ui.Input(card, "", "Админ-ключ", 64, 256, password: true);
            var loginButtons = _ui.Row(card);
            void Login()
            {
                if (!DeviceIdentity.CanOpenAdmin || _busy || string.IsNullOrWhiteSpace(key.text)) return;
                GameServer.AdminKey = key.text.Trim();
                StartCoroutine(Refresh());
            }
            _ui.Button(loginButtons, "Войти", Login, primary: true);
            key.onSubmit.AddListener(_ => Login());
            _ui.Button(loginButtons, "Вставить ключ", () => key.text = GUIUtility.systemCopyBuffer.Trim());
            var info = _ui.Card(_content, "DeviceInfo");
            _ui.Heading(info, "Устройство", 34, 44);
            _ui.Label(info, DeviceIdentity.DeviceId, 28, 36).color = AdminUi.Muted;
            _ui.Button(info, "Копировать Device ID", () => GUIUtility.systemCopyBuffer = DeviceIdentity.DeviceId);
        }

        private IEnumerator Refresh()
        {
            if (_busy || !DeviceIdentity.CanOpenAdmin) yield break;
            _busy = true;
            SetStatus("Загрузка данных игрока...");
            yield return AchievementProgress.Synchronize();
            AdminDashboard snapshot = null;
            string error = null;
            yield return GameServer.Send<AdminDashboard>(Api + "/dashboard", "GET", null, true, (data, failure) => { snapshot = data; error = failure; });
            _busy = false;
            if (snapshot?.success != true)
            {
                SetStatus(error ?? "Не удалось загрузить данные.");
                if (_dashboard == null || string.IsNullOrEmpty(GameServer.AdminKey))
                {
                    _dashboard = null;
                    ShowLogin();
                }
                yield break;
            }
            _dashboard = snapshot;
            AchievementProgress.ApplySnapshot(snapshot.adminAchievements, "admin");
            SetStatus("");
            _tabs.gameObject.SetActive(true);
            _refreshButton.gameObject.SetActive(true);
            ShowTab();
        }

        private void SelectTab(int tab) => Navigate(() => { _tab = tab; ShowTab(); });

        private void UpdateTabs()
        {
            for (var i = 0; i < _tabButtons.Length; i++) AdminUi.SetPrimary(_tabButtons[i], i == _tab);
        }

        private void ShowTab()
        {
            if (_dashboard == null) return;
            _editing = null;
            _editorDirty = false;
            _diaryHasUnsavedChanges = null;
            _environmentHasUnsavedChanges = null;
            Clear();
            UpdateTabs();
            if (_tab == 0) ShowEnvironment();
            else if (_tab == 1) ShowDiary();
            else if (_tab == 2) ShowDialogueHistory();
            else ShowAchievements();
        }

        private void ShowAchievements()
        {
            if (_achievementIcons == null) _achievementIcons = AchievementIcons.Load();
            var snapshot = _showAdminAchievements ? _dashboard.adminAchievements : _dashboard.playerAchievements;
            var profile = _showAdminAchievements ? "admin" : "wife";
            var profiles = _ui.Row(_content);
            _ui.Button(profiles, "Игрок", () => Navigate(() => { _showAdminAchievements = false; ShowTab(); }), primary: !_showAdminAchievements);
            _ui.Button(profiles, "Мои достижения", () => Navigate(() => { _showAdminAchievements = true; ShowTab(); }), primary: _showAdminAchievements);
            if (snapshot == null || snapshot.definitions == null)
            {
                _ui.Label(_content, "Сервер не предоставил список достижений.");
                return;
            }
            var unlocked = snapshot.unlockedIds ?? Array.Empty<string>();
            var actions = _ui.Row(_content);
            _ui.Button(actions, "Сбросить все", () =>
            {
                Confirm(_showAdminAchievements ? "Сбросить все твои достижения?" : "Сбросить все достижения игрока?",
                    () => StartCoroutine(MutateAchievements(profile, Api + "/achievements/reset/" + profile, null, "Сброс достижений...")));
            });

            _ui.Heading(_content, $"Открытые {unlocked.Length}/{snapshot.definitions.Length}");
            foreach (var achievement in snapshot.definitions.Where(item => unlocked.Contains(item.id)))
                ShowAchievementEntry(achievement, profile, true);
            _ui.Heading(_content, "Закрытые");
            foreach (var achievement in snapshot.definitions.Where(item => !unlocked.Contains(item.id)))
                ShowAchievementEntry(achievement, profile, false);
        }

        private void ShowAchievementEntry(AchievementDefinition achievement, string profile, bool unlocked)
        {
            var card = _ui.Card(_content, "Achievement");
            var row = _ui.Row(card, 116);
            var icon = _achievementIcons != null ? _achievementIcons.GetIcon(achievement, true) : null;
            if (icon != null)
            {
                var rect = AdminUi.Rect(row, "Icon");
                AdminUi.Height(rect, 76, 76);
                AdminUi.Image(rect, Color.white, icon).preserveAspect = true;
            }
            var label = _ui.Label(row, achievement.Title + "\n" + achievement.Text, 28);
            AdminUi.Width(label.rectTransform, 0, 1);
            var action = unlocked ? "Забрать" : "Выдать";
            _ui.Button(row, action, () =>
            {
                var recipient = profile == "admin" ? "себе" : "игроку";
                var question = unlocked ? $"Забрать достижение у {(profile == "admin" ? "себя" : "игрока")}?" : $"Выдать достижение {recipient}?";
                Confirm(question + "\n" + achievement.Title + "\n" + achievement.Text, () => StartCoroutine(MutateAchievements(profile,
                    Api + "/achievements/" + profile + "/" + UnityEngine.Networking.UnityWebRequest.EscapeURL(achievement.Id),
                    new AchievementPayload { unlocked = !unlocked }, "Обновление достижения...")));
            }, 64, primary: !unlocked, width: 174);
        }

        private IEnumerator MutateAchievements(string profile, string path, object payload, string status)
        {
            if (_busy) yield break;
            _busy = true;
            SetStatus(status);
            AchievementSyncResponse response = null;
            string error = null;
            yield return GameServer.Send<AchievementSyncResponse>(path, "PUT", payload, true,
                (data, failure) => { response = data; error = failure; });
            _busy = false;
            if (response?.success != true)
            {
                SetStatus(error ?? "Не удалось обновить достижения.");
                yield break;
            }
            AchievementProgress.ApplySnapshot(response.achievements, profile);
            if (profile == "admin") _dashboard.adminAchievements = response.achievements;
            else _dashboard.playerAchievements = response.achievements;
            SetStatus("");
            ShowTab();
        }

        private void ShowEnvironment()
        {
            var status = _dashboard.environment;
            var current = status?.current;
            var actual = _ui.Card(_content, "ActualEnvironment");
            _ui.Heading(actual, "У игрока сейчас");
            if (current == null || string.IsNullOrEmpty(status.lastSeenUtc))
                _ui.Label(actual, "Игрок пока не отправил данные.", 33);
            else
            {
                ShowValue(actual, "Погода", WeatherLabel(current.weather));
                ShowValue(actual, "Время суток", TimeNames[Mathf.Clamp(current.timeOfDay + 1, 0, 3)]);
                ShowValue(actual, "Сезон", SeasonNames[Mathf.Clamp(current.season + 1, 0, 3)]);
                _ui.Label(actual, "Получено " + FormatTime(status.lastSeenUtc), 27, 36).color = AdminUi.Muted;
            }
            var card = _ui.Card(_content, "Overrides");
            _ui.Heading(card, "Настройки игрока");
            var source = status?.settings ?? new RemoteEnvironment();
            var draft = new RemoteEnvironment { weather = source.weather, timeOfDay = source.timeOfDay, season = source.season };
            _ui.Dropdown(_ui.Field(card, "Погода"), WeatherNames, draft.weather + 1, value => draft.weather = value - 1);
            _ui.Dropdown(_ui.Field(card, "Время суток"), TimeNames, draft.timeOfDay + 1, value => draft.timeOfDay = value - 1);
            _ui.Dropdown(_ui.Field(card, "Сезон"), SeasonNames, draft.season + 1, value => draft.season = value - 1);
            var actions = _ui.Row(card);
            _ui.Button(actions, "Снять ограничения", () => Confirm("Вернуть игроку управление окружением?", () => StartCoroutine(Mutate<RemoteEnvironment>(Api + "/environment", new RemoteEnvironment()))));
            _ui.Button(actions, "Применить", () => Confirm("Применить эти настройки окружения?", () => StartCoroutine(Mutate<RemoteEnvironment>(Api + "/environment", draft))), primary: true);
            var calendar = _ui.Card(_content, "Calendar");
            _ui.Heading(calendar, "Календарь");
            var calendarRow = _ui.Field(calendar, "Осталось дней", 280);
            var days = _ui.Input(calendarRow, _dashboard.remainingDays.ToString(), "Дни", 64, 5);
            days.contentType = TMP_InputField.ContentType.IntegerNumber;
            _environmentHasUnsavedChanges = () => draft.weather != source.weather || draft.timeOfDay != source.timeOfDay ||
                draft.season != source.season || days.text != _dashboard.remainingDays.ToString();
            _ui.Button(calendarRow, "Изменить", () =>
            {
                if (!int.TryParse(days.text, out var count) || count < 0 || count > 10000)
                {
                    SetStatus("Укажите число от 0 до 10000.");
                    return;
                }
                Confirm("Установить игроку " + count + " дней?", () => StartCoroutine(Mutate<Success>(Api + "/calendar", new CalendarPayload { remainingDays = count })));
            }, primary: true, width: 220);
        }

        private void ShowValue(Transform parent, string name, string value)
        {
            var row = _ui.Row(parent, 45);
            _ui.SingleLine(row, name, 32, 45, 280).color = AdminUi.Muted;
            _ui.SingleLine(row, value, 35, 45).fontStyle = FontStyles.Bold;
        }

        private void ShowDiary()
        {
            var diary = _dashboard.diary;
            if (diary == null || string.IsNullOrEmpty(diary.startDate))
            {
                _ui.Label(_ui.Card(_content, "EmptyDiary"), "Дневник ещё не синхронизирован.");
                return;
            }
            var card = _ui.Card(_content, "DiaryName");
            _ui.Heading(card, "Название дневника");
            var nameRow = _ui.Row(card);
            var name = _ui.Input(nameRow, diary.name?.text ?? "", "Название", 64, 12);
            name.onValueChanged.AddListener(value => name.SetTextWithoutNotify(DiaryLocalStore.FilterName(value)));
            _ui.Button(nameRow, "Переименовать", () =>
            {
                var editedName = name.text.Trim();
                Confirm("Сохранить новое название дневника игрока?", () => StartCoroutine(Mutate<Success>(Api + "/diary/name", new TextPayload { text = editedName })));
            }, primary: true, width: 290);

            if (!DateTime.TryParseExact(diary.startDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)) return;
            var today = DateTime.ParseExact(LoveChronicle.Calendar.GameDayClock.CurrentDayId, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var entries = diary.entries ?? Array.Empty<DiaryEntry>();
            var dayCount = Mathf.Clamp((today - start).Days + 1, 0, 36500);
            var writtenDays = entries.Where(item => item != null && !string.IsNullOrEmpty(item.text))
                .Select(item => item.localDate).ToHashSet(StringComparer.Ordinal);
            var options = Enumerable.Range(0, dayCount).Reverse().Select(day =>
            {
                var date = start.AddDays(day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                return "День " + (day + 1) + "  " + DiaryLocalStore.FormatDate(date) + (writtenDays.Contains(date) ? "  •" : "");
            }).ToArray();
            if (options.Length == 0) return;
            // Open the most recent day with writing when the current day is still blank.
            var latestWrittenDate = writtenDays.OrderByDescending(value => value, StringComparer.Ordinal).FirstOrDefault();
            var selected = DateTime.TryParseExact(latestWrittenDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var latestWritten)
                ? Mathf.Clamp((today - latestWritten).Days, 0, dayCount - 1) : 0;
            var field = _ui.Card(_content, "DiaryEntry");
            _ui.Heading(field, "Записи по дням");
            TMP_InputField entry = null;
            string Date() => start.AddDays(dayCount - 1 - selected).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string EntryText() => Array.Find(entries, item => item.localDate == Date())?.text ?? "";
            TMP_Dropdown dayDropdown = null;
            var selectionRow = _ui.Row(field);
            _ui.Button(selectionRow, "‹", () => { if (selected < dayCount - 1) dayDropdown.value = selected + 1; }, width: 68);
            dayDropdown = _ui.Dropdown(selectionRow, options, selected, value =>
            {
                void Change() { selected = value; entry.text = EntryText(); }
                if (entry != null && entry.text != EntryText()) Confirm("Открыть другой день и отменить несохранённый текст?", Change, () => dayDropdown.SetValueWithoutNotify(selected));
                else Change();
            });
            _ui.Button(selectionRow, "›", () => { if (selected > 0) dayDropdown.value = selected - 1; }, width: 68);
            _footer.gameObject.SetActive(true);
            entry = _ui.Input(field, EntryText(), "Запись пока пустая", 280, 50000, multiline: true);
            _diaryHasUnsavedChanges = () => name.text != (diary.name?.text ?? "") || entry.text != EntryText();
            _ui.Button(_footer, "Сохранить запись", () =>
            {
                var date = Date();
                var text = entry.text;
                Confirm("Изменить запись от " + DiaryLocalStore.FormatDate(date) + "?", () => StartCoroutine(Mutate<Success>(Api + "/diary/entries/" + date, new TextPayload { text = text })));
            }, primary: true);
            _diaryEntry = entry;
            _diaryViewportHeight = -1f;
        }

        private void FitDiaryEntry()
        {
            Canvas.ForceUpdateCanvases();
            _diaryViewportHeight = _pageViewport.rect.height;
            var layout = _diaryEntry.GetComponent<LayoutElement>();
            var controlsHeight = _content.rect.height - layout.preferredHeight;
            var available = Mathf.Max(280f, _diaryViewportHeight - controlsHeight - 2f);
            layout.preferredHeight = layout.minHeight = available;
        }

        private void ShowDialogueHistory()
        {
            var welcome = _dashboard.welcomeDialogue;
            var header = _ui.Row(_content, 64);
            _ui.Heading(header, "Диалоги", 44, 64);
            _ui.Button(header, "+ Создать диалог", () =>
            {
                var node = new AuthoredNode { id = NewId() };
                _editing = new AuthoredDialogue { id = NewId(), title = "Новый диалог", startNodeId = node.id, nodes = new[] { node } };
                _selectedNode = 0;
                _editorDirty = true;
                ShowEditor();
            }, primary: true, width: 330);
            var intro = _ui.Card(_content, "WelcomeHistory");
            _ui.Heading(intro, "Приветственный диалог");
            _ui.Label(intro, welcome == null || string.IsNullOrEmpty(welcome.outcome) ? "Ещё не пройден" :
                "Ответ: " + (welcome.outcome == WelcomeDialogueProgress.Offended ? "Ваще нет" : "Афигеть") + "  ·  " + FormatTime(welcome.completedAtUtc), 32);
            _ui.Heading(_content, "История");
            if (_dashboard.dialogues == null || _dashboard.dialogues.Length == 0)
                _ui.Label(_content, "Созданных диалогов пока нет.").color = AdminUi.Muted;
            foreach (var dialogue in (_dashboard.dialogues ?? Array.Empty<AuthoredDialogue>()).Reverse())
            {
                var item = _ui.Card(_content, "DialogueHistoryItem");
                var run = Array.Find(_dashboard.runs ?? Array.Empty<AuthoredRun>(), value => value.dialogueId == dialogue.id);
                _ui.Label(item, dialogue.title, 38, 44).fontStyle = FontStyles.Bold;
                _ui.Label(item, dialogue.published ? run == null ? "Опубликован · Не начат" : run.completed ? "Пройден" : "В процессе" : "Черновик", 30, 38).color = AdminUi.Muted;
                if (run != null)
                {
                    foreach (var choice in run.choices ?? Array.Empty<AuthoredChoice>())
                    {
                        var node = dialogue.FindNode(choice.nodeId);
                        if (node == null || choice.answerIndex < 0 || choice.answerIndex >= node.answers.Length) continue;
                        _ui.Label(item, node.text + "\nОтвет: " + node.answers[choice.answerIndex].text, 32, 40);
                    }
                }
                var actions = _ui.Row(item);
                _ui.Button(actions, dialogue.published ? "Посмотреть" : "Редактировать", () =>
                {
                    _editing = JsonUtility.FromJson<AuthoredDialogue>(JsonUtility.ToJson(dialogue));
                    _selectedNode = 0;
                    _editorDirty = false;
                    ShowEditor();
                });
                if (dialogue.published) _ui.Button(actions, "Создать копию", () =>
                {
                    _editing = JsonUtility.FromJson<AuthoredDialogue>(JsonUtility.ToJson(dialogue));
                    _editing.id = NewId();
                    _editing.title += " (копия)";
                    _editing.published = false;
                    _selectedNode = 0;
                    _editorDirty = true;
                    ShowEditor();
                });
            }
        }

        private void ShowEditor()
        {
            Clear();
            var script = _editing;
            var readOnly = script.published;
            var top = _ui.Card(_content, "EditDialogue");
            var titleBar = _ui.Row(top);
            _ui.Button(titleBar, "‹ История", () => Navigate(ShowTab), width: 176);
            _ui.Heading(titleBar, readOnly ? "Опубликованный диалог" : "Редактор диалога", 38, 64);
            var title = _ui.Input(_ui.Field(top, "Название", 220), script.title, "Название диалога", 64, 100);
            title.readOnly = readOnly;
            title.onValueChanged.AddListener(value => { script.title = value; _editorDirty = true; });
            var nodes = script.nodes;
            var choices = nodes.Select((node, index) => (index + 1) + ". " + Short(node.text, 40)).ToArray();
            var navigation = _ui.Row(top);
            _ui.SingleLine(navigation, $"{_selectedNode + 1} / {nodes.Length}", 31, 64, 114);
            var previous = _ui.Button(navigation, "‹", () => { if (_selectedNode > 0) { _selectedNode--; ShowEditor(); } }, width: 68);
            previous.interactable = _selectedNode > 0;
            _ui.Dropdown(navigation, choices, _selectedNode, value => { _selectedNode = value; ShowEditor(); });
            var nextButton = _ui.Button(navigation, "›", () => { if (_selectedNode < script.nodes.Length - 1) { _selectedNode++; ShowEditor(); } }, width: 68);
            nextButton.interactable = _selectedNode < nodes.Length - 1;
            if (!readOnly)
            {
                var row = _ui.Row(top);
                _ui.Button(row, "+ Реплика", () =>
                {
                    if (script.nodes.Length >= 200) return;
                    var next = new AuthoredNode { id = NewId() };
                    if (string.IsNullOrEmpty(script.nodes[_selectedNode].nextNodeId)) script.nodes[_selectedNode].nextNodeId = next.id;
                    script.nodes = script.nodes.Append(next).ToArray();
                    _selectedNode = script.nodes.Length - 1;
                    _editorDirty = true;
                    ShowEditor();
                });
                var remove = _ui.Button(row, "Удалить", () => Confirm("Удалить эту реплику и входящие переходы?", RemoveNode), width: 175);
                remove.interactable = nodes.Length > 1;
                _ui.SingleLine(row, "Старт", 30, 64, 95);
                var startChoices = nodes.Select((node, index) => "Реплика " + (index + 1)).ToArray();
                _ui.Dropdown(row, startChoices, Mathf.Max(0, Array.FindIndex(nodes, node => node.id == script.startNodeId)), value => { script.startNodeId = nodes[value].id; _editorDirty = true; });
            }
            var selected = nodes[_selectedNode];
            var preview = CreatePreview(top, selected);
            var textToolbar = _ui.Row(top);
            _ui.Heading(textToolbar, "Текст свинки", 37, 64);
            _ui.SingleLine(textToolbar, "Эмоция", 31, 64, 132);
            var emotion = _ui.Dropdown(textToolbar, Enumerable.Range(1, emotions.Length).Select(i => i.ToString()).ToArray(), selected.emotion - 1, value => { selected.emotion = value + 1; _editorDirty = true; preview(); });
            AdminUi.Width(emotion.transform as RectTransform, 146);
            emotion.interactable = !readOnly;
            var text = _ui.Input(top, selected.text, "Напиши реплику", 200, 500, multiline: true);
            text.readOnly = readOnly;
            text.onValueChanged.AddListener(value => { selected.text = value; _editorDirty = true; preview(); });
            _footer.gameObject.SetActive(true);
            _ui.Button(_footer, "Предпросмотр", () => ShowPlayback(script, script.startNodeId));
            if (readOnly)
            {
                _ui.Label(top, "Следующая реплика: " + DestinationLabel(selected.nextNodeId, nodes), 32);
                foreach (var answer in selected.answers) _ui.Label(top, answer.text + " → " + DestinationLabel(answer.nextNodeId, nodes), 32);
                return;
            }

            AddDestination(_ui.Field(top, "Продолжение", 280), selected.nextNodeId, false, value => { selected.nextNodeId = value; _editorDirty = true; });
            var answersHeader = _ui.Row(_content);
            _ui.Heading(answersHeader, "Варианты ответа", 39, 64);
            var answerCount = _ui.Dropdown(answersHeader, new[] { "Нет", "1 ответ", "2 ответа", "3 ответа" }, selected.answers.Length, value =>
            {
                selected.answers = Enumerable.Range(0, value).Select(i => i < selected.answers.Length ? selected.answers[i] : new AuthoredAnswer()).ToArray();
                _editorDirty = true;
                ShowEditor();
            });
            AdminUi.Width(answerCount.transform as RectTransform, 280);
            for (var index = 0; index < selected.answers.Length; index++)
            {
                var answer = selected.answers[index];
                var card = _ui.Card(_content, "Answer");
                var answerTitle = _ui.Row(card);
                var answerHeading = _ui.Heading(answerTitle, "Ответ " + (index + 1), 35, 64);
                AdminUi.Width(answerHeading.rectTransform, 174);
                _ui.SingleLine(answerTitle, "Переход", 29, 64, 130);
                AddDestination(answerTitle, answer.nextNodeId, true, value => { answer.nextNodeId = value; _editorDirty = true; });
                var input = _ui.Input(card, answer.text, "Текст ответа", 100, 120, multiline: true);
                input.onValueChanged.AddListener(value => { answer.text = value; _editorDirty = true; preview(); });
            }
            _ui.Button(_footer, "Черновик", () => Confirm("Сохранить черновик на сервере?", () => SaveDialogue(false)));
            _ui.Button(_footer, "Опубликовать", () => Confirm("Опубликовать диалог для игрока?", () => SaveDialogue(true)), primary: true);
        }

        private void AddDestination(Transform parent, string selected, bool allowDefault, Action<string> changed)
        {
            var nodes = _editing.nodes;
            var ids = (allowDefault ? new[] { "default", "" } : new[] { "" }).Concat(nodes.Select(node => node.id)).ToArray();
            var labels = ids.Select(id => DestinationLabel(id, nodes)).ToArray();
            _ui.Dropdown(parent, labels, Mathf.Max(0, Array.IndexOf(ids, selected)), value => changed(ids[value]));
        }

        private void RemoveNode()
        {
            if (_editing.nodes.Length == 1) { SetStatus("Нужна хотя бы одна реплика."); return; }
            var removed = _editing.nodes[_selectedNode];
            _editing.nodes = _editing.nodes.Where(node => node != removed).ToArray();
            foreach (var node in _editing.nodes)
            {
                if (node.nextNodeId == removed.id) node.nextNodeId = "";
                foreach (var answer in node.answers) if (answer.nextNodeId == removed.id) answer.nextNodeId = "default";
            }
            if (_editing.startNodeId == removed.id) _editing.startNodeId = _editing.nodes[0].id;
            _selectedNode = Mathf.Clamp(_selectedNode, 0, _editing.nodes.Length - 1);
            _editorDirty = true;
            ShowEditor();
        }

        private void SaveDialogue(bool publish)
        {
            var script = JsonUtility.FromJson<AuthoredDialogue>(JsonUtility.ToJson(_editing));
            script.published = publish;
            StartCoroutine(Mutate<Success>(Api + "/dialogues/" + script.id, script));
        }

        private Action CreatePreview(Transform parent, AuthoredNode node)
        {
            var previewSlot = AdminUi.Rect(parent, "DialoguePreviewSlot");
            AdminUi.Height(previewSlot, 440);
            var preview = AdminUi.Rect(previewSlot, "DialoguePreview");
            AdminUi.Stretch(preview);
            var aspect = preview.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio = 2340f / 1080f;
            if (_previewBackground == null && shopBlur != null && shopBackground != null)
            {
                var source = shopBackground.texture;
                _previewBackground = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                var material = new Material(shopBlur);
                material.SetFloat("_RenderToTexture", 1f);
                var previous = RenderTexture.active;
                var previousSrgbWrite = GL.sRGBWrite;
                GL.sRGBWrite = false;
                Graphics.Blit(source, _previewBackground, material);
                GL.sRGBWrite = previousSrgbWrite;
                RenderTexture.active = previous;
                Destroy(material);
            }
            if (_previewBackground != null)
            {
                var background = preview.gameObject.AddComponent<RawImage>();
                background.texture = _previewBackground;
                background.raycastTarget = false;
            }
            else AdminUi.Image(preview, Color.white, shopBackground);
            var pig = AdminUi.Rect(preview, "Pig");
            Place(pig, 0.22f, 0.39f, 0.40f, 0.94f);
            var pigImage = AdminUi.Image(pig, Color.white);
            pigImage.preserveAspect = true;
            var frame = AdminUi.Rect(preview, "Window");
            Place(frame, 0.05f, 0.025f, 0.95f, 0.42f);
            var frameImage = AdminUi.Image(frame, Color.white, dialogueWindow);
            frameImage.preserveAspect = true;
            var content = FitSprite(frame, dialogueWindow);
            var label = _previewUi.Text(content, node.text, 23, TextAlignmentOptions.TopLeft);
            Place(label.rectTransform, 0.08f, 0.13f, 0.92f, 0.76f);
            label.color = new Color32(251, 230, 209, 255);
            label.enableAutoSizing = true;
            label.fontSizeMin = 9;
            label.fontSizeMax = 23;
            var answers = new TMP_Text[3];
            for (var i = 0; i < answers.Length; i++)
            {
                var answer = AdminUi.Rect(preview, "Answer" + i);
                Place(answer, 0.635f, 0.465f + i * 0.16f, 0.925f, 0.615f + i * 0.16f);
                AdminUi.Image(answer, Color.white, answerWindow).preserveAspect = true;
                var answerContent = FitSprite(answer, answerWindow);
                answers[i] = _previewUi.Text(answerContent, "", 16, TextAlignmentOptions.Center);
                Place(answers[i].rectTransform, 0.17f, 0.16f, 0.94f, 0.84f);
                answers[i].enableAutoSizing = true;
                answers[i].fontSizeMin = 7;
                answers[i].fontSizeMax = 16;
            }
            void UpdatePreview()
            {
                pigImage.sprite = emotions[Mathf.Clamp(node.emotion - 1, 0, emotions.Length - 1)];
                var width = preview.rect.width;
                var height = preview.rect.height;
                var pigHeight = Mathf.Min(height * 0.552f, width * (0.29f - 241.4346f / 2340f) * 68f / 50f);
                var pigCenter = preview.rect.xMin + width * (0.26f + 118.19498f / 2340f);
                PigDialogueView.PlacePigOnFrame(pigImage, frameImage, preview, pigCenter, pigHeight, node.emotion);
                label.text = node.text;
                for (var i = 0; i < answers.Length; i++)
                {
                    answers[i].transform.parent.parent.gameObject.SetActive(i < node.answers.Length);
                    if (i < node.answers.Length) answers[i].text = node.answers[i].text;
                }
            }
            UpdatePreview();
            StartCoroutine(RefreshPreviewLayout(preview, UpdatePreview));
            return UpdatePreview;
        }

        private IEnumerator RefreshPreviewLayout(RectTransform preview, Action update)
        {
            var lastSize = Vector2.zero;
            while (preview != null && preview.gameObject.activeInHierarchy)
            {
                yield return null;
                if (preview == null || !preview.gameObject.activeInHierarchy) yield break;
                if (preview.rect.size == lastSize) continue;
                lastSize = preview.rect.size;
                update();
            }
        }

        private static RectTransform FitSprite(RectTransform parent, Sprite sprite)
        {
            var content = AdminUi.Rect(parent, "FrameContent");
            AdminUi.Stretch(content);
            var fit = content.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = sprite.rect.width / sprite.rect.height;
            return content;
        }

        private void ShowPlayback(AuthoredDialogue script, string id)
        {
            CloseModal();
            var panel = Modal("Предпросмотр");
            var node = script.FindNode(id);
            if (node == null)
            {
                _ui.Label(panel, string.IsNullOrEmpty(id) ? "Конец диалога" : "Реплика не найдена");
            }
            else
            {
                CreatePreview(panel, node);
                if (node.answers.Length == 0) _ui.Button(panel, "Далее", () => ShowPlayback(script, node.nextNodeId));
                else for (var i = 0; i < node.answers.Length; i++)
                {
                    var choice = i;
                    var answerButton = _ui.Button(panel, node.answers[i].text, () => ShowPlayback(script, node.GetNext(choice)), 94);
                    var label = answerButton.GetComponentInChildren<TMP_Text>();
                    label.textWrappingMode = TextWrappingModes.Normal;
                }
            }
            _ui.Button(panel, "Закрыть предпросмотр", CloseModal);
        }

        private IEnumerator Mutate<T>(string path, object payload) where T : class
        {
            if (_busy) yield break;
            _busy = true;
            SetStatus("Сохранение на сервере...");
            T response = null;
            string error = null;
            yield return GameServer.Send<T>(path, "PUT", payload, true, (data, failure) => { response = data; error = failure; });
            _busy = false;
            if (response == null)
            {
                SetStatus(error ?? "Не удалось сохранить.");
                if (string.IsNullOrEmpty(GameServer.AdminKey)) { _dashboard = null; ShowLogin(); }
                yield break;
            }
            _editorDirty = false;
            yield return Refresh();
        }

        private void Navigate(Action next)
        {
            if (_busy) return;
            if (HasUnsavedChanges())
                Confirm("Выйти без сохранения изменений?", () => { _editorDirty = false; _diaryHasUnsavedChanges = null; _environmentHasUnsavedChanges = null; next(); });
            else next();
        }

        private void Exit() => Navigate(() => SceneTransition.Load("Main", ScreenOrientation.Portrait, 0.5f, null, null));

        private RectTransform Modal(string title)
        {
            _modal = AdminUi.Rect(_root.parent, "Modal");
            AdminUi.Stretch(_modal);
            AdminUi.Image(_modal, new Color(0f, 0f, 0f, 0.65f)).raycastTarget = true;
            var panel = _ui.Column(_modal, "ModalPanel", 22, 12);
            panel.anchorMin = new Vector2(0.04f, 0.5f);
            panel.anchorMax = new Vector2(0.96f, 0.5f);
            panel.sizeDelta = Vector2.zero;
            panel.anchoredPosition = Vector2.zero;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            AdminUi.Image(panel, AdminUi.CardColor).raycastTarget = true;
            _ui.Heading(panel, title, 40, 60);
            return panel;
        }

        private void Confirm(string question, Action yes, Action no = null)
        {
            if (_busy) return;
            CloseModal();
            var panel = Modal("Вы уверены?");
            _ui.Label(panel, question, 35, 92);
            var buttons = _ui.Row(panel, 68);
            _ui.Button(buttons, "Отмена", () => { CloseModal(); no?.Invoke(); });
            _ui.Button(buttons, "Подтвердить", () => { CloseModal(); yes(); }, primary: true);
        }

        private void CloseModal()
        {
            if (_modal == null) return;
            _modal.gameObject.SetActive(false);
            Destroy(_modal.gameObject);
            _modal = null;
        }

        private void Clear()
        {
            _diaryEntry = null;
            _content.GetComponentInParent<ScrollRect>().StopMovement();
            ClearChildren(_content);
            ClearChildren(_footer);
            _footer.gameObject.SetActive(false);
            _content.anchoredPosition = Vector2.zero;
        }

        private void ClearChildren(RectTransform parent)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null);
                Destroy(child);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && _dashboard != null && _modal == null && !HasUnsavedChanges() && !_busy)
                StartCoroutine(Refresh());
        }

        private bool HasUnsavedChanges() => _editorDirty || _diaryHasUnsavedChanges?.Invoke() == true || _environmentHasUnsavedChanges?.Invoke() == true;

        private void OnDestroy()
        {
            AchievementProgress.CancelSync();
            if (_previewBackground == null) return;
            _previewBackground.Release();
            Destroy(_previewBackground);
        }

        private void SetStatus(string message)
        {
            _status.text = message;
            _status.gameObject.SetActive(!string.IsNullOrWhiteSpace(message));
        }
        private static string NewId() => Guid.NewGuid().ToString("N");
        private static string Short(string value, int limit) => string.IsNullOrEmpty(value) ? "Без текста" : value.Length <= limit ? value : value.Substring(0, limit) + "...";
        private static string FormatTime(string value) => DateTimeOffset.TryParse(value, out var date) ? date.ToOffset(TimeSpan.FromHours(5)).ToString("dd.MM.yyyy HH:mm") : "";
        private static string WeatherLabel(int value) => value == 10 ? "Ясная ночь" : WeatherNames[Mathf.Clamp(value + 1, 0, WeatherNames.Length - 1)];
        private static string DestinationLabel(string id, AuthoredNode[] nodes) => id == "default" ? "По умолчанию" : string.IsNullOrEmpty(id) ? "Конец диалога" : "Реплика " + (Array.FindIndex(nodes, node => node.id == id) + 1);
        private static void Place(RectTransform rect, float x, float y, float maxX, float maxY)
        {
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(maxX, maxY);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
