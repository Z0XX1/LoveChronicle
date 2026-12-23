using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using LoveChronicle.Calendar;
using LoveChronicle.Audio;
using LoveChronicle.Identity;
using LoveChronicle.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace LoveChronicle.Diary
{
    [DisallowMultipleComponent]
    public sealed class DiaryController : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private TMP_FontAsset entryFont;
        [SerializeField] private CalendarController calendar;
        [SerializeField] private PageDragSurface pageSurface;
        [SerializeField] private Sprite scrollArrow;
        [SerializeField] private Texture2D titleAlphabet;
        [SerializeField, Tooltip("Temporarily asks for a diary name on every full opening.")]
        private bool askNameOnEveryOpen = true;
        [SerializeField, Min(12f)] private float dayFontSize = 44f;
        [SerializeField, Min(12f)] private float dateFontSize = 46f;
        [SerializeField, Min(12f)] private float entryFontSize = 44f;
        [SerializeField, Min(30f)] private float dayRowHeight = 94f;
        [SerializeField, Min(0), Tooltip("Editor only. Opens test days in a separate local diary. Zero uses real progress.")]
        private int previewDaysInEditor = 1;

        private static readonly Color Ink = new Color32(90, 61, 46, 255);
        private static readonly Color DayInk = new Color32(168, 115, 82, 255);
        private static readonly Color LockedDayInk = new Color32(214, 184, 147, 255);
        private static readonly Color SelectedPaper = new Color32(211, 174, 130, 155);
        private static readonly Color ScrollTrackColor = new Color32(214, 184, 147, 255);
        private static readonly Color ScrollThumbColor = new Color32(160, 124, 94, 255);
        private static readonly Color FaintInk = new Color32(140, 102, 76, 65);
        private static readonly Color Invisible = new Color(1f, 1f, 1f, 0f);

        private readonly List<(RectTransform marker, TMP_Text label, Image topLine, Image bottomLine)> _dayRows =
            new List<(RectTransform, TMP_Text, Image, Image)>();
        private DiaryLocalStore _store;
        private DiaryInputField _input;
        private TMP_Text _dateText;
        private TMP_Text _syncStatus;
        private RectTransform _dayContent;
        private ScrollRect _dayScroll;
        private string _selectedDate;
        private string _renderedStartDate;
        private bool _syncing;
        private bool _dirty;
        private float _saveAt;
        private float _nextRefresh;
        private float _nextSync;
        private bool _previewMode;
        private DiaryTitleGraphic _titleGraphic;
        private DiaryTitleGraphic _namePreview;
        private GameObject _nameDialog;
        private TMP_InputField _nameInput;
        private TMP_Text _nameCounter;
        private Button _confirmNameButton;
        private bool _namePromptShownThisVisit;
        private bool _wasPageOpen;
        private float _namePromptWaitUntil;

        private void Awake()
        {
            DeviceIdentity.Initialize();
#if UNITY_EDITOR
            _previewMode = previewDaysInEditor > 0;
#endif
            var storageProfile = DeviceIdentity.ProfileId + (_previewMode ? "_diary_preview" : string.Empty);
            _store = new DiaryLocalStore(storageProfile);
            if (_previewMode)
            {
                _store.EnsurePreviewDays(previewDaysInEditor);
            }
            _dirty = true;
            SaveIfDirty();
            RestoreDiaryAchievement();
            BuildInterface();
            _input.onValueChanged.AddListener(OnEntryChanged);
            _input.onEndEdit.AddListener(_ => SaveIfDirty());
            _input.onDeselect.AddListener(_ => RefreshSelectedEntry());
            RebuildDays();
            SelectDate(_store.CurrentAvailableDate, true);
            _nextSync = Time.unscaledTime;
            _namePromptWaitUntil = Time.unscaledTime + (calendar != null ? calendar.RequestTimeoutSeconds : 0f);
        }

        private void Update()
        {
            var now = Time.unscaledTime;
            if (_dirty && now >= _saveAt)
            {
                SaveIfDirty();
            }

            if (now >= _nextRefresh)
            {
                _nextRefresh = now + 1f;
                RefreshDays();
            }

            if (now >= _nextSync && !_syncing)
            {
                RequestSync();
            }

            var pageOpen = pageSurface != null && pageSurface.IsOpen;
            if (pageOpen && !_wasPageOpen) RequestSync();
            _wasPageOpen = pageOpen;
            if (pageSurface != null && !pageOpen)
            {
                _namePromptShownThisVisit = false;
            }
            else if (pageSurface != null && ((_previewMode && askNameOnEveryOpen) || !_store.HasName) && !_namePromptShownThisVisit && !_nameDialog.activeSelf &&
                     ((_previewMode && askNameOnEveryOpen) || !_syncing || now >= _namePromptWaitUntil))
            {
                OpenNameDialog();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                SaveIfDirty();
            }
            else if (_store != null)
            {
                RefreshDays();
                RequestSync();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused && _store != null)
            {
                RefreshDays();
                RequestSync();
            }
            else
            {
                SaveIfDirty();
            }
        }

        private void OnDisable() => SaveIfDirty();
        private void OnApplicationQuit() => SaveIfDirty();

        private void OnEntryChanged(string value)
        {
            if (string.IsNullOrEmpty(_selectedDate))
            {
                return;
            }

            if (!_store.SetText(_selectedDate, value))
            {
                _input.SetTextWithoutNotify(_store.GetText(_selectedDate));
                UpdateEntryAccess();
                return;
            }
            if (!_dirty)
            {
                _saveAt = Time.unscaledTime + 0.5f;
            }

            _dirty = true;
            SetSyncStatus("Сохранение…");
        }

        private void SaveIfDirty()
        {
            if (_dirty && _store != null)
            {
                try
                {
                    _store.Save();
                    _dirty = false;
                    _nextSync = Mathf.Min(_nextSync, Time.unscaledTime + 3f);
                    if (_store.PendingEntries().Length > 0 || _store.PendingName() != null)
                        SetSyncStatus("Сохранено на устройстве");
                }
                catch (Exception exception)
                {
                    _saveAt = Time.unscaledTime + 2f;
                    Debug.LogWarning("LoveChronicle could not save the diary: " + exception.Message);
                }
            }
        }

        private void RefreshDays()
        {
            if (_previewMode)
            {
                return;
            }

            var wasLatest = _selectedDate == _store.CurrentAvailableDate;
            if (!_store.RefreshAvailableDays())
            {
                UpdateEntryAccess();
                return;
            }

            _dirty = true;
            SaveIfDirty();
            RestoreDiaryAchievement();
            RebuildDays();
            if (wasLatest && !_input.isFocused)
            {
                SelectDate(_store.CurrentAvailableDate, true);
            }

            UpdateEntryAccess();
        }

        private void RestoreDiaryAchievement()
        {
            if (_previewMode) return;
            var today = GameDayClock.CurrentDayId;
            foreach (var entry in _store.State.entries)
            {
                if (string.CompareOrdinal(entry.localDate, today) < 0 && !string.IsNullOrWhiteSpace(entry.text) &&
                    (string.IsNullOrEmpty(entry.baseEditId) || entry.editId != entry.baseEditId))
                {
                    AchievementProgress.RestoreFromHistory(AchievementProgress.FirstDiary, DeviceIdentity.ProfileId);
                    return;
                }
            }
        }

        private void SelectDate(string date, bool revealSelected = false)
        {
            SaveIfDirty();
            _input.DeactivateInputField(true);
            _selectedDate = date;
            _dateText.text = DiaryLocalStore.FormatDate(date);
            _input.SetTextWithoutNotify(_store.GetText(date));
            _input.ResetScroll();
            UpdateSelection();
            UpdateEntryAccess();

            if (revealSelected)
            {
                Canvas.ForceUpdateCanvases();
                _dayScroll.verticalNormalizedPosition = 0f;
            }
        }

        private void RefreshSelectedEntry()
        {
            if (string.IsNullOrEmpty(_selectedDate) || _input.isFocused)
            {
                return;
            }

            var savedText = _store.GetText(_selectedDate);
            if (_input.text != savedText)
            {
                _input.SetTextWithoutNotify(savedText);
                _input.ResetScroll();
            }
        }

        private void RebuildDays()
        {
            if (_renderedStartDate != _store.State.startDate)
            {
                foreach (var row in _dayRows)
                {
                    var buttonObject = row.marker.parent.gameObject;
                    buttonObject.SetActive(false);
                    Destroy(buttonObject);
                }

                _dayRows.Clear();
                _renderedStartDate = _store.State.startDate;
            }

            var count = _store.AvailableDays;
            for (var index = _dayRows.Count; index < count; index++)
            {
                var day = index + 1;
                var date = _store.DateForDay(day);
                var row = CreateRect("Day " + day, _dayContent);
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = Vector2.one;
                row.pivot = new Vector2(0.5f, 1f);
                row.sizeDelta = new Vector2(0f, dayRowHeight - 8f);
                row.anchoredPosition = new Vector2(0f, -index * dayRowHeight);
                var background = AddImage(row, Invisible);
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() =>
                {
                    GameAudioController.Play(GameSound.DiaryDay);
                    SelectDate(date);
                });

                var label = CreateText("Label", row, $"День {day}", dayFontSize, DayInk, TextAlignmentOptions.Center);
                label.enableAutoSizing = true;
                label.fontSizeMin = dayFontSize * 0.68f;
                label.fontSizeMax = dayFontSize;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                var marker = CreateRect("SelectionLines", row);
                var topLine = CreateSelectionLine("TopLine", marker, 0.88f);
                var bottomLine = CreateSelectionLine("BottomLine", marker, 0.12f);
                marker.gameObject.SetActive(false);
                _dayRows.Add((marker, label, topLine, bottomLine));
            }

            _dayContent.sizeDelta = new Vector2(0f, count * dayRowHeight);
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            for (var index = 0; index < _dayRows.Count; index++)
            {
                var date = _store.DateForDay(index + 1);
                var row = _dayRows[index];
                var color = _store.CanEdit(date) ? DayInk : LockedDayInk;
                row.label.color = color;
                row.topLine.color = color;
                row.bottomLine.color = color;
                row.marker.gameObject.SetActive(date == _selectedDate);
            }
        }

        private void UpdateEntryAccess()
        {
            var locked = !_store.CanEdit(_selectedDate);
            if (_input.readOnly == locked)
            {
                return;
            }

            _input.readOnly = locked;
            if (locked)
            {
                _input.DeactivateInputField(true);
            }

            UpdateSelection();
        }

        private static Image CreateSelectionLine(string name, RectTransform parent, float heightAnchor)
        {
            var line = CreateRect(name, parent);
            line.anchorMin = new Vector2(0.07f, heightAnchor);
            line.anchorMax = new Vector2(0.93f, heightAnchor);
            line.sizeDelta = new Vector2(0f, 6f);
            line.anchoredPosition = Vector2.zero;
            var image = AddImage(line, DayInk);
            image.raycastTarget = false;
            return image;
        }

        private void RequestSync()
        {
            if (_syncing || !isActiveAndEnabled) return;
            if (_previewMode || calendar == null || string.IsNullOrWhiteSpace(calendar.ApiBaseUrl))
            {
                _nextSync = Time.unscaledTime + (calendar != null ? calendar.SyncIntervalSeconds : 1800f);
                SetSyncStatus(_previewMode ? "Тестовый дневник" : "Сохранено на устройстве");
                return;
            }

            _nextSync = Time.unscaledTime + Mathf.Min(30f, calendar.SyncIntervalSeconds);
            StartCoroutine(Synchronize());
        }

        private IEnumerator Synchronize()
        {
            _syncing = true;
            try
            {
                SaveIfDirty();
                var sent = _store.PendingEntries();
                var sentName = _store.PendingName();
                // Omit the name member entirely when no name edit is pending.
                DiarySyncRequest payload = sentName == null ? new DiarySyncRequest() : new DiarySyncRequestWithName { name = sentName };
                payload.profileId = DeviceIdentity.ProfileId;
                payload.deviceId = DeviceIdentity.DeviceId;
                payload.startDate = _store.State.startDate;
                payload.entries = sent;
                SetSyncStatus("Синхронизация…");
                var url = calendar.ApiBaseUrl.Trim().TrimEnd('/') + "/api/v1/diary/sync";
                using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload)));
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.timeout = Mathf.Clamp(calendar.RequestTimeoutSeconds, 3, 60);
                    request.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        SyncFailed(request.responseCode > 0 ? "HTTP " + request.responseCode : request.error);
                        yield break;
                    }

                    DiarySyncResponse response;
                    try
                    {
                        response = JsonUtility.FromJson<DiarySyncResponse>(request.downloadHandler.text);
                    }
                    catch (Exception)
                    {
                        SyncFailed("Invalid server response");
                        yield break;
                    }

                    if (response == null || !response.success)
                    {
                        SyncFailed("Unsuccessful server response");
                        yield break;
                    }

                    var previousNameRevision = _store.State.name?.baseEditId;
                    var previousEntryRevision = _store.GetAdminRevision(_selectedDate);
                    _store.Merge(response, sent, sentName);
                    RestoreDiaryAchievement();
                    if (_nameDialog.activeSelf && !string.IsNullOrEmpty(_store.State.name?.baseEditId) &&
                        _store.State.name.baseEditId != previousNameRevision)
                    {
                        CloseNameDialog();
                    }
                    var currentEntryRevision = _store.GetAdminRevision(_selectedDate);
                    if (_input.isFocused && !string.IsNullOrEmpty(currentEntryRevision) && currentEntryRevision != previousEntryRevision)
                    {
                        _input.DeactivateInputField(true);
                        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _input.gameObject)
                            EventSystem.current.SetSelectedGameObject(null);
                    }
                    _titleGraphic.SetTitle(_store.DisplayName);
                    _dirty = true;
                    SaveIfDirty();
                    RebuildDays();
                    RefreshSelectedEntry();
                    UpdateEntryAccess();

                    var hasPendingChanges = _store.PendingEntries().Length > 0 || _store.PendingName() != null;
                    SetSyncStatus(hasPendingChanges ? "Сохранено на устройстве" : "Синхронизировано");
                    _nextSync = Time.unscaledTime + (hasPendingChanges ? 3f : Mathf.Min(30f, calendar.SyncIntervalSeconds));
                }
            }
            finally
            {
                _syncing = false;
            }
        }

        private void SyncFailed(string reason)
        {
            _nextSync = Time.unscaledTime + 5f;
            SetSyncStatus("Нет синхронизации");
            Debug.LogWarning("LoveChronicle diary sync: " + reason);
        }

        private void SetSyncStatus(string value)
        {
            if (_syncStatus != null && _syncStatus.text != value) _syncStatus.text = value;
        }

        private void BuildInterface()
        {
            var root = (RectTransform)transform;
            var titleArea = CreateRegion("DiaryTitle", root, 159, 20, 324, 45);
            _titleGraphic = titleArea.gameObject.AddComponent<DiaryTitleGraphic>();
            _titleGraphic.Configure(titleAlphabet, 9f, LockedDayInk, alignBaselineToBottom: true);
            _titleGraphic.SetTitle(_store.DisplayName);
            _dateText = CreateText("EntryDate", CreateRegion("DateArea", root, 171, 50, 311, 72), string.Empty, dateFontSize, Ink, TextAlignmentOptions.Center);
            _syncStatus = CreateText("DiarySyncStatus", CreateRegion("SyncArea", root, 128, 738, 345, 750),
                "Сохранено на устройстве", 24f, DayInk, TextAlignmentOptions.Center);
            _syncStatus.textWrappingMode = TextWrappingModes.NoWrap;
            _syncStatus.enableAutoSizing = true;
            _syncStatus.fontSizeMin = 18f;
            _syncStatus.fontSizeMax = 24f;
            CreateDayList(root);

            var entry = CreateRegion("EntryInput", root, 128, 100, 345, 736);
            entry.gameObject.SetActive(false);
            var inputBackground = AddImage(entry, Invisible);
            var viewport = CreateRect("TextViewport", entry);
            viewport.gameObject.AddComponent<RectMask2D>();
            var placeholder = CreateText("Placeholder", viewport, "Твоя летопись...", entryFontSize, FaintInk, TextAlignmentOptions.TopLeft);
            var text = CreateText("EntryText", viewport, string.Empty, entryFontSize, Ink, TextAlignmentOptions.TopLeft);
            text.overflowMode = TextOverflowModes.Overflow;

            var scrollbar = CreateScrollbar(root);
            _input = entry.gameObject.AddComponent<DiaryInputField>();
            _input.targetGraphic = inputBackground;
            _input.transition = Selectable.Transition.None;
            _input.textViewport = viewport;
            _input.textComponent = text;
            _input.placeholder = placeholder;
            _input.fontAsset = entryFont != null ? entryFont : font;
            placeholder.font = font;
            _input.pointSize = entryFontSize;
            _input.lineType = TMP_InputField.LineType.MultiLineNewline;
            _input.characterLimit = DiaryLocalStore.MaximumEntryLength;
            _input.richText = false;
            _input.isRichTextEditingAllowed = false;
            _input.onFocusSelectAll = false;
            _input.shouldActivateOnSelect = false;
            _input.restoreOriginalTextOnEscape = false;
            _input.resetOnDeActivation = false;
            _input.shouldHideMobileInput = true;
            _input.customCaretColor = true;
            _input.caretColor = Ink;
            _input.selectionColor = SelectedPaper;
            _input.ConfigureScrollbar(scrollbar);
            _input.scrollSensitivity = 2f;
            _input.ConfigureGestures(pageSurface);
            entry.gameObject.SetActive(true);

            BuildNameDialog(root);
        }

        private void BuildNameDialog(RectTransform root)
        {
            var overlay = CreateRect("DiaryNameDialog", root);
            _nameDialog = overlay.gameObject;
            _nameDialog.SetActive(false);
            AddImage(overlay, new Color32(35, 24, 20, 160));

            var frame = CreateRegion("NameWindow", overlay, 24, 190, 360, 420);
            AddImage(frame, Ink);
            var paper = CreateRect("Paper", frame);
            paper.offsetMin = new Vector2(9f, 9f);
            paper.offsetMax = new Vector2(-9f, -9f);
            AddImage(paper, new Color32(246, 224, 185, 255));

            var question = CreateRect("Question", paper);
            question.anchorMin = new Vector2(0.04f, 0.76f);
            question.anchorMax = new Vector2(0.96f, 0.95f);
            CreateText("Label", question, "КАК НАЗОВЁШЬ ДНЕВНИК?", 42f, Ink, TextAlignmentOptions.Center);

            var preview = CreateRect("TitlePreview", paper);
            preview.anchorMin = new Vector2(0.08f, 0.52f);
            preview.anchorMax = new Vector2(0.92f, 0.73f);
            _namePreview = preview.gameObject.AddComponent<DiaryTitleGraphic>();
            _namePreview.Configure(titleAlphabet, 14f, DayInk);

            var inputRect = CreateRect("NameInput", paper);
            inputRect.anchorMin = new Vector2(0.08f, 0.34f);
            inputRect.anchorMax = new Vector2(0.92f, 0.51f);
            var fieldImage = AddImage(inputRect, new Color32(222, 192, 151, 255));
            var textArea = CreateRect("TextArea", inputRect);
            textArea.offsetMin = new Vector2(12f, 4f);
            textArea.offsetMax = new Vector2(-12f, -4f);
            textArea.gameObject.AddComponent<RectMask2D>();
            var inputText = CreateText("Text", textArea, string.Empty, 44f, Ink, TextAlignmentOptions.MidlineLeft);
            var placeholder = CreateText("Placeholder", textArea, "Название...", 44f, FaintInk, TextAlignmentOptions.MidlineLeft);
            _nameInput = inputRect.gameObject.AddComponent<DiaryNameInputField>();
            _nameInput.targetGraphic = fieldImage;
            _nameInput.textViewport = textArea;
            _nameInput.textComponent = inputText;
            _nameInput.placeholder = placeholder;
            _nameInput.fontAsset = font;
            _nameInput.pointSize = 44f;
            _nameInput.lineType = TMP_InputField.LineType.SingleLine;
            _nameInput.characterLimit = DiaryLocalStore.MaximumNameLength;
            _nameInput.contentType = TMP_InputField.ContentType.Standard;
            _nameInput.richText = false;
            _nameInput.onFocusSelectAll = false;
            _nameInput.shouldActivateOnSelect = false;
            _nameInput.restoreOriginalTextOnEscape = false;
            _nameInput.shouldHideMobileInput = true;
            // Preserve the keyboard's casing while typing; normalize only the preview and saved name.
            _nameInput.onValidateInput += (_, __, character) => DiaryLocalStore.IsNameCharacter(character) ? character : '\0';
            _nameInput.onValueChanged.AddListener(UpdateNamePreview);
            _nameInput.onSubmit.AddListener(_ => ConfirmName());

            var counter = CreateRect("Counter", paper);
            counter.anchorMin = new Vector2(0.08f, 0.24f);
            counter.anchorMax = new Vector2(0.92f, 0.33f);
            _nameCounter = CreateText("Label", counter, "0/12", 30f, DayInk, TextAlignmentOptions.Center);
            var cancel = CreateRect("Cancel", paper);
            cancel.anchorMin = new Vector2(0.08f, 0.06f);
            cancel.anchorMax = new Vector2(0.47f, 0.22f);
            CreateNameButton(cancel, "ПОЗЖЕ", CloseNameDialog);
            var confirm = CreateRect("Confirm", paper);
            confirm.anchorMin = new Vector2(0.53f, 0.06f);
            confirm.anchorMax = new Vector2(0.92f, 0.22f);
            _confirmNameButton = CreateNameButton(confirm, "СОХРАНИТЬ", ConfirmName);
        }

        private Button CreateNameButton(RectTransform rect, string text, Action action)
        {
            var image = AddImage(rect, new Color32(211, 174, 130, 255));
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => action());
            CreateText("Label", rect, text, 34f, Ink, TextAlignmentOptions.Center);
            return button;
        }

        private void OpenNameDialog()
        {
            if (pageSurface == null || !pageSurface.IsOpen || _nameDialog.activeSelf)
            {
                return;
            }

            _input.DeactivateInputField(true);
            _namePromptShownThisVisit = true;
            pageSurface.NavigationBlocked = true;
            _nameDialog.SetActive(true);
            _nameInput.SetTextWithoutNotify(_store.HasName ? _store.DisplayName : string.Empty);
            UpdateNamePreview(_nameInput.text);
        }

        private void UpdateNamePreview(string value)
        {
            var filtered = DiaryLocalStore.FilterName(value);
            var title = filtered.Trim();
            _namePreview.SetTitle(title.Length > 0 ? title : DiaryLocalStore.DefaultName);
            _nameCounter.text = $"{filtered.Length}/{DiaryLocalStore.MaximumNameLength}";
            _confirmNameButton.interactable = title.Length > 0;
        }

        private void ConfirmName()
        {
            var value = _nameInput.touchScreenKeyboard?.text ?? _nameInput.text;
            if (!_nameDialog.activeSelf || !_store.SetName(value))
            {
                return;
            }

            _titleGraphic.SetTitle(_store.DisplayName);
            _dirty = true;
            SaveIfDirty();
            CloseNameDialog();
            _nextSync = Time.unscaledTime;
        }

        private void CloseNameDialog()
        {
            _nameInput.DeactivateInputField(true);
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _nameInput.gameObject)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            _nameDialog.SetActive(false);
            pageSurface.NavigationBlocked = false;
        }

        private void CreateDayList(RectTransform root)
        {
            var area = CreateRegion("DayList", root, 24, 100, 98, 710);
            AddImage(area, Invisible);
            var viewport = CreateRect("Viewport", area);
            viewport.gameObject.AddComponent<RectMask2D>();
            _dayContent = CreateRect("Content", viewport);
            _dayContent.anchorMin = new Vector2(0f, 1f);
            _dayContent.anchorMax = Vector2.one;
            _dayContent.pivot = new Vector2(0.5f, 1f);
            _dayContent.sizeDelta = Vector2.zero;
            _dayContent.anchoredPosition = Vector2.zero;
            _dayScroll = area.gameObject.AddComponent<ScrollRect>();
            _dayScroll.viewport = viewport;
            _dayScroll.content = _dayContent;
            _dayScroll.horizontal = false;
            _dayScroll.vertical = true;
            _dayScroll.movementType = ScrollRect.MovementType.Clamped;
            _dayScroll.scrollSensitivity = dayRowHeight;
        }

        private Scrollbar CreateScrollbar(RectTransform root)
        {
            var area = CreateRegion("EntryScrollbar", root, 345, 113, 363, 723);
            AddImage(area, Invisible);
            var track = CreateRect("Track", area);
            track.anchorMin = new Vector2(11f / 36f, 0f);
            track.anchorMax = new Vector2(25f / 36f, 1f);
            AddImage(track, ScrollTrackColor).raycastTarget = false;
            var slidingArea = CreateRect("SlidingArea", area);
            var handle = CreateRect("Handle", slidingArea);
            var handleImage = AddImage(handle, Invisible);
            var thumb = CreateRect("Thumb", handle);
            thumb.anchorMin = track.anchorMin;
            thumb.anchorMax = track.anchorMax;
            AddImage(thumb, ScrollThumbColor).raycastTarget = false;
            var scrollbar = area.gameObject.AddComponent<DiaryScrollbar>();
            scrollbar.ConfigureGestures(pageSurface);
            scrollbar.targetGraphic = handleImage;
            scrollbar.handleRect = handle;
            scrollbar.direction = Scrollbar.Direction.TopToBottom;
            scrollbar.transition = Selectable.Transition.None;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            scrollbar.size = DiaryInputField.IdleScrollbarSize;
            scrollbar.value = 0f;

            CreateScrollArrow(root, scrollbar, true);
            CreateScrollArrow(root, scrollbar, false);
            return scrollbar;
        }

        private void CreateScrollArrow(RectTransform root, Scrollbar scrollbar, bool up)
        {
            var area = up
                ? CreateRegion("ScrollArrowUp", root, 345, 96, 363, 111)
                : CreateRegion("ScrollArrowDown", root, 345, 725, 363, 740);
            var hitbox = AddImage(area, Invisible);
            var arrowRect = CreateRect("Arrow", area);
            arrowRect.anchorMin = new Vector2(11f / 36f, 4f / 15f);
            arrowRect.anchorMax = new Vector2(25f / 36f, 11f / 15f);
            if (!up)
            {
                arrowRect.localRotation = Quaternion.Euler(0f, 0f, 180f);
            }

            var image = AddImage(arrowRect, Color.white);
            image.sprite = scrollArrow;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = scrollArrow != null;

            var button = area.gameObject.AddComponent<Button>();
            button.targetGraphic = hitbox;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                var overflow = _input.textComponent.preferredHeight - _input.textViewport.rect.height;
                if (overflow > 1f)
                {
                    var step = entryFontSize * 2f / overflow;
                    scrollbar.value = Mathf.Clamp01(scrollbar.value + (up ? -step : step));
                }
            });
        }

        private TMP_Text CreateText(string name, RectTransform parent, string value, float size, Color color, TextAlignmentOptions alignment)
        {
            var rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.richText = false;
            text.raycastTarget = false;
            text.margin = Vector4.zero;
            return text;
        }

        private static Image AddImage(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static RectTransform CreateRegion(string name, RectTransform parent, float left, float top, float right, float bottom)
        {
            // Coordinates follow the source book artwork (384 x 768).
            var rect = CreateRect(name, parent);
            rect.anchorMin = new Vector2(left / 384f, 1f - bottom / 768f);
            rect.anchorMax = new Vector2(right / 384f, 1f - top / 768f);
            return rect;
        }

        private static RectTransform CreateRect(string name, RectTransform parent)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
