using System;
using System.Collections.Generic;
using LoveChronicle.UI;

namespace LoveChronicle.Calendar
{
    [Serializable]
    public sealed class PendingCalendarCheckIn
    {
        public string eventId;
        public string localDate;
        public string createdAtUtc;
    }

    [Serializable]
    public sealed class UnlockedSecret
    {
        public string secretId;
        public string unlockedAtUtc;
    }

    [Serializable]
    public sealed class PendingSecretUnlock
    {
        public string eventId;
        public string secretId;
        public string createdAtUtc;
    }

    [Serializable]
    public sealed class SecretProgress
    {
        public string secretId;
        public bool isUnlocked;
        public string unlockedAtUtc;
    }

    [Serializable]
    public sealed class CalendarLocalState
    {
        public int schemaVersion = 4;
        public string profileId;
        public string deviceId;
        public int remainingDays;
        public int confirmedCheckInCount;
        public string lastConfirmedCheckInLocalDate;
        public long serverRevision;
        public string lastMarkedLocalDate;
        public string lastSuccessfulSyncUtc;
        public List<PendingCalendarCheckIn> pendingCheckIns = new List<PendingCalendarCheckIn>();
        public List<UnlockedSecret> unlockedSecrets = new List<UnlockedSecret>();
        public List<PendingSecretUnlock> pendingSecretUnlocks = new List<PendingSecretUnlock>();
    }

    [Serializable]
    public sealed class CalendarSyncRequest
    {
        public string profileId;
        public string deviceId;
        public int initialRemainingDays;
        public long clientRevision;
        public List<PendingCalendarCheckIn> pendingCheckIns = new List<PendingCalendarCheckIn>();
        public List<PendingSecretUnlock> pendingSecretUnlocks = new List<PendingSecretUnlock>();
        public WelcomeDialogueProgress welcomeDialogue;
    }

    [Serializable]
    public sealed class CalendarSyncResponse
    {
        public bool success;
        public string profileId;
        public int remainingDays;
        public int checkInCount;
        public long revision;
        public string lastCheckInLocalDate;
        public string serverUtc;
        public string[] acknowledgedEventIds;
        public SecretProgress[] secrets;
        public string[] acknowledgedSecretEventIds;
        public WelcomeDialogueProgress welcomeDialogue;
    }

    public sealed class CalendarSyncResult
    {
        public bool IsSuccess { get; private set; }
        public string Error { get; private set; }
        public CalendarSyncResponse Response { get; private set; }

        public static CalendarSyncResult Success(CalendarSyncResponse response)
        {
            return new CalendarSyncResult
            {
                IsSuccess = true,
                Response = response,
                Error = string.Empty
            };
        }

        public static CalendarSyncResult Failure(string error)
        {
            return new CalendarSyncResult
            {
                IsSuccess = false,
                Response = null,
                Error = error ?? "Unknown synchronization error."
            };
        }
    }
}
