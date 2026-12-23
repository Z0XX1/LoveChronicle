namespace LoveChronicle.Api;

public sealed record PendingCheckInRequest(
    string EventId,
    string LocalDate,
    string CreatedAtUtc);

public sealed record PendingSecretUnlockRequest(
    string EventId,
    string SecretId,
    string CreatedAtUtc);

public sealed record DiarySyncRequest(
    string ProfileId,
    string DeviceId,
    string StartDate,
    List<DiaryEntryRequest>? Entries,
    DiaryNameRequest? Name = null);

public sealed record DiaryNameRequest(string Text, string EditId, string EditedAtUtc, string? BaseEditId = null);

public sealed record ValidatedDiaryName(string Text, string EditId, DateTimeOffset EditedAtUtc, string? BaseEditId = null);

public sealed record DiaryEntryRequest(
    string LocalDate,
    string Text,
    string EditId,
    string EditedAtUtc,
    string? BaseEditId = null);

public sealed record ValidatedDiaryEntry(DateOnly LocalDate, string Text, string EditId, DateTimeOffset EditedAtUtc, string? BaseEditId = null);

public sealed record DiarySyncResponse(bool Success, string StartDate, IReadOnlyList<DiaryEntryRequest> Entries, DiaryNameRequest? Name);

public sealed record CalendarSyncRequest(
    string ProfileId,
    string DeviceId,
    int InitialRemainingDays,
    long ClientRevision,
    List<PendingCheckInRequest>? PendingCheckIns,
    List<PendingSecretUnlockRequest>? PendingSecretUnlocks,
    WelcomeDialogueProgress? WelcomeDialogue = null);

public sealed record CalendarSyncResponse(
    bool Success,
    string ProfileId,
    int RemainingDays,
    long Revision,
    string LastCheckInLocalDate,
    string ServerUtc,
    IReadOnlyCollection<string> AcknowledgedEventIds,
    IReadOnlyCollection<SecretProgress> Secrets,
    IReadOnlyCollection<string> AcknowledgedSecretEventIds,
    WelcomeDialogueProgress? WelcomeDialogue = null,
    int CheckInCount = 0);

public sealed record WelcomeDialogueProgress(string Outcome, string CompletedAtUtc);

public sealed record ValidatedWelcomeDialogue(string Outcome, DateTimeOffset CompletedAtUtc);

public sealed record SecretProgress(
    string SecretId,
    bool IsUnlocked,
    string UnlockedAtUtc);

public sealed record AdminCalendarUpdateRequest(
    int RemainingDays,
    string? Note);

public sealed record AdminSecretUpdateRequest(
    bool IsUnlocked,
    string? Note);

public sealed record DeviceAccessRequest(
    string DeviceId,
    string RequestedProfileId,
    string? Platform,
    string? AppVersion);

public sealed record DeviceAccessResponse(
    bool Success,
    string DeviceId,
    bool Authorized,
    string ProfileId);

public sealed record AdminDeviceUpdateRequest(
    string ProfileId,
    bool IsEnabled,
    string? Note);

public sealed record DeviceAccessState(
    string DeviceId,
    string RequestedProfileId,
    string? AssignedProfileId,
    bool IsEnabled,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt)
{
    public bool Authorized => IsEnabled && !string.IsNullOrWhiteSpace(AssignedProfileId);

    public string EffectiveProfileId => Authorized
        ? AssignedProfileId!
        : RequestedProfileId;
}

public sealed record CalendarState(
    string ProfileId,
    int RemainingDays,
    long Revision,
    DateOnly? LastCheckInLocalDate,
    DateTimeOffset UpdatedAt,
    int CheckInCount = 0);

public sealed record ValidatedCheckIn(
    Guid EventId,
    string OriginalEventId,
    DateOnly LocalDate,
    DateTimeOffset CreatedAtUtc);

public sealed record ValidatedSecretUnlock(
    Guid EventId,
    string OriginalEventId,
    string SecretId,
    DateTimeOffset CreatedAtUtc);
