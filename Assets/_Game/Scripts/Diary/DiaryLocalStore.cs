using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using LoveChronicle.Calendar;
using UnityEngine;

namespace LoveChronicle.Diary
{
    [Serializable]
    public sealed class DiaryEntry
    {
        public string localDate;
        public string text;
        public string editId;
        public string editedAtUtc;
        public string baseEditId;
        public bool pending;
    }

    [Serializable]
    public sealed class DiaryState
    {
        public string startDate;
        public string latestAvailableDate;
        public DiaryName name;
        public List<DiaryEntry> entries = new List<DiaryEntry>();
    }

    [Serializable]
    public sealed class DiaryName
    {
        public string text;
        public string editId;
        public string editedAtUtc;
        public string baseEditId;
        public bool pending;
    }

    [Serializable]
    public class DiarySyncRequest
    {
        public string profileId;
        public string deviceId;
        public string startDate;
        public DiaryEntry[] entries;
    }

    [Serializable]
    public sealed class DiarySyncRequestWithName : DiarySyncRequest
    {
        public DiaryName name;
    }

    [Serializable]
    public sealed class DiarySyncResponse
    {
        public bool success;
        public string startDate;
        public DiaryEntry[] entries;
        public DiaryName name;
    }

    public sealed class DiaryLocalStore
    {
        public const int MaximumEntryLength = 50000;
        public const int MaximumNameLength = 12;
        public const string DefaultName = "ТВОЙ ДНЕВНИК";

        private static readonly string[] RussianMonths =
        {
            "янв.", "февр.", "мар.", "апр.", "мая", "июн.",
            "июл.", "авг.", "сент.", "окт.", "нояб.", "дек."
        };

        private readonly string _path;
        private int _previewDays;

        public DiaryState State { get; private set; }

        public DiaryLocalStore(string profileId) : this(profileId, Application.persistentDataPath)
        {
        }

        internal DiaryLocalStore(string profileId, string storageDirectory)
        {
            _path = Path.Combine(storageDirectory, "diary_" + profileId + "_v1.json");
            State = Read(_path) ?? Read(_path + ".tmp") ?? Read(_path + ".bak") ?? new DiaryState();
            State.entries = State.entries ?? new List<DiaryEntry>();
            State.entries.RemoveAll(entry => entry == null || !TryParseDate(entry.localDate, out _));
            RefreshAvailableDays();
        }

        public int AvailableDays => _previewDays > 0 ? _previewDays : StoredDayCount;

        private int StoredDayCount => (ParseDate(State.latestAvailableDate) - ParseDate(State.startDate)).Days + 1;

        public string CurrentAvailableDate => DateForDay(AvailableDays);

        public string DateForDay(int day) => ParseDate(State.startDate).AddDays(day - 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        internal void EnsurePreviewDays(int count)
        {
            if (count > StoredDayCount)
            {
                State.startDate = ParseDate(State.latestAvailableDate).AddDays(1 - count).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            _previewDays = Math.Max(0, count);
        }

        public bool CanEdit(string date)
        {
            return CanEdit(date, GameDayClock.CurrentDayId);
        }

        internal bool CanEdit(string date, string today)
        {
            return date == CurrentAvailableDate && (_previewDays > 0 || date == today);
        }

        public bool RefreshAvailableDays()
        {
            return RefreshAvailableDays(GameDayClock.CurrentDayId);
        }

        internal bool RefreshAvailableDays(string today)
        {
            var previousStart = State.startDate;
            var previousLatest = State.latestAvailableDate;
            if (!TryParseDate(State.startDate, out _))
            {
                State.startDate = today;
            }

            if (!TryParseDate(State.latestAvailableDate, out _) || string.CompareOrdinal(today, State.latestAvailableDate) > 0)
            {
                State.latestAvailableDate = today;
            }

            if (string.CompareOrdinal(State.startDate, State.latestAvailableDate) > 0)
            {
                State.latestAvailableDate = State.startDate;
            }

            return previousStart != State.startDate || previousLatest != State.latestAvailableDate;
        }

        public string GetText(string date) => FindEntry(date)?.text ?? string.Empty;

        internal string GetAdminRevision(string date) => FindEntry(date)?.baseEditId;

        public bool HasName => State.name != null && !string.IsNullOrWhiteSpace(State.name.text);

        public string DisplayName => HasName ? State.name.text : DefaultName;

        public static bool IsNameCharacter(char character)
        {
            return character == ' ' || character == 'Ё' || character == 'ё' ||
                   (character >= 'А' && character <= 'я') || (character >= '0' && character <= '9');
        }

        public static string FilterName(string value)
        {
            return new string((value ?? string.Empty).Where(IsNameCharacter).Take(MaximumNameLength).ToArray()).ToUpperInvariant();
        }

        public bool SetName(string value)
        {
            var name = FilterName(value).Trim();
            if (name.Length == 0)
            {
                return false;
            }

            if (HasName && State.name.text == name)
            {
                return true;
            }

            var now = DateTimeOffset.UtcNow;
            if (State.name != null && DateTimeOffset.TryParse(State.name.editedAtUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out var previous) && now <= previous)
            {
                now = previous.AddTicks(10);
            }

            State.name = new DiaryName
            {
                text = name,
                editId = Guid.NewGuid().ToString("N"),
                editedAtUtc = now.ToString("O", CultureInfo.InvariantCulture),
                baseEditId = State.name?.baseEditId,
                pending = true
            };
            return true;
        }

        public DiaryName PendingName()
        {
            var name = State.name;
            return name != null && name.pending ? new DiaryName
            {
                text = name.text,
                editId = name.editId,
                editedAtUtc = name.editedAtUtc,
                baseEditId = name.baseEditId
            } : null;
        }

        public bool SetText(string date, string text)
        {
            var now = DateTimeOffset.UtcNow;
            if (!CanEdit(date, GameDayClock.GetDayId(now)))
            {
                return false;
            }

            text = text ?? string.Empty;
            var entry = FindEntry(date);
            if ((entry?.text ?? string.Empty) == text)
            {
                return true;
            }

            if (entry == null)
            {
                entry = new DiaryEntry { localDate = date };
                State.entries.Add(entry);
            }

            if (DateTimeOffset.TryParse(entry.editedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var previous) && now <= previous)
            {
                now = previous.AddTicks(10);
            }

            entry.text = text;
            entry.editedAtUtc = now.ToString("O", CultureInfo.InvariantCulture);
            entry.editId = Guid.NewGuid().ToString("N");
            entry.pending = true;
            return true;
        }

        public DiaryEntry[] PendingEntries()
        {
            return State.entries.Where(entry => entry.pending).Take(100).Select(entry => new DiaryEntry
            {
                localDate = entry.localDate,
                text = entry.text,
                editId = entry.editId,
                editedAtUtc = entry.editedAtUtc,
                baseEditId = entry.baseEditId
            }).ToArray();
        }

        public void Merge(DiarySyncResponse response, DiaryEntry[] sent, DiaryName sentName = null)
        {
            if (TryParseDate(response.startDate, out _) && string.CompareOrdinal(response.startDate, State.startDate) < 0)
            {
                State.startDate = response.startDate;
            }

            var sentIds = new HashSet<string>(sent.Select(entry => entry.editId));
            foreach (var remote in response.entries ?? Array.Empty<DiaryEntry>())
            {
                if (remote == null || !TryParseDate(remote.localDate, out _))
                {
                    continue;
                }

                var current = FindEntry(remote.localDate);
                var adminChanged = !string.IsNullOrEmpty(remote.baseEditId) && current?.baseEditId != remote.baseEditId;
                if (!adminChanged && current != null && current.pending && !sentIds.Contains(current.editId) && current.editId != remote.editId)
                {
                    // Edits made after the request started must remain queued.
                    continue;
                }

                remote.pending = false;
                if (current != null)
                {
                    State.entries.Remove(current);
                }

                State.entries.Add(remote);
                if (string.CompareOrdinal(remote.localDate, State.latestAvailableDate) > 0)
                {
                    State.latestAvailableDate = remote.localDate;
                }
            }

            var remoteName = response.name;
            if (remoteName != null && !string.IsNullOrWhiteSpace(remoteName.text) && FilterName(remoteName.text).Trim() == remoteName.text)
            {
                var currentName = State.name;
                var adminChanged = !string.IsNullOrEmpty(remoteName.baseEditId) && currentName?.baseEditId != remoteName.baseEditId;
                if (adminChanged || currentName == null || !currentName.pending || currentName.editId == sentName?.editId || currentName.editId == remoteName.editId)
                {
                    remoteName.pending = false;
                    State.name = remoteName;
                }
            }

            RefreshAvailableDays();
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            var temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(State), new UTF8Encoding(false));
            if (File.Exists(_path))
            {
                File.Copy(_path, _path + ".bak", true);
                File.Delete(_path);
            }

            File.Move(temporary, _path);
        }

        private static DiaryState Read(string path)
        {
            try
            {
                return File.Exists(path) ? JsonUtility.FromJson<DiaryState>(File.ReadAllText(path, Encoding.UTF8)) : null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("LoveChronicle could not read the local diary: " + exception.Message);
                return null;
            }
        }

        private DiaryEntry FindEntry(string date) => State.entries.Find(entry => entry.localDate == date);

        public static string FormatDate(string date)
        {
            var value = ParseDate(date);
            return string.Format(CultureInfo.InvariantCulture, "{0} {1} {2}", value.Day, RussianMonths[value.Month - 1], value.Year);
        }

        private static DateTime ParseDate(string date) => DateTime.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        private static bool TryParseDate(string date, out DateTime value) =>
            DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }
}
