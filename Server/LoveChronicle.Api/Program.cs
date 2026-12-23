using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LoveChronicle.Api;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

var connectionString = Environment.GetEnvironmentVariable("LOVECHRONICLE_DB")
    ?? "Host=127.0.0.1;Port=5432;Database=lovechronicle;Username=lovechronicle;Password=lovechronicle";
var adminKey = Environment.GetEnvironmentVariable("LOVECHRONICLE_ADMIN_KEY")
    ?? "change-me-before-hosting";
var enforceDeviceAccess = bool.TryParse(
    Environment.GetEnvironmentVariable("LOVECHRONICLE_ENFORCE_DEVICE_ACCESS"),
    out var parsedDeviceAccess) && parsedDeviceAccess;

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<CalendarRepository>();
builder.Services.AddSingleton<AdminRepository>();
builder.Services.AddSingleton<AchievementRepository>();

var app = builder.Build();
app.MapGameUpdates();
var repository = app.Services.GetRequiredService<CalendarRepository>();
await repository.InitializeAsync();
await app.Services.GetRequiredService<AdminRepository>().InitializeAsync();
await app.Services.GetRequiredService<AchievementRepository>().InitializeAsync();

if (adminKey == "change-me-before-hosting")
{
    app.Logger.LogWarning("LOVECHRONICLE_ADMIN_KEY uses the local-development default. Change it before hosting.");
}

if (!enforceDeviceAccess)
{
    app.Logger.LogWarning(
        "Device access enforcement is disabled. Device IDs are registered, but unapproved devices are not blocked yet.");
}

app.MapGet("/health", async (CalendarRepository repo, CancellationToken cancellationToken) =>
{
    var databaseUtc = await repo.GetDatabaseTimeAsync(cancellationToken);
    return Results.Ok(new
    {
        status = "ok",
        databaseUtc
    });
});

app.MapPost("/api/v1/devices/check", async (
    DeviceAccessRequest request,
    CalendarRepository repo,
    CancellationToken cancellationToken) =>
{
    if (!IsValidIdentifier(request.DeviceId) || !IsValidIdentifier(request.RequestedProfileId))
    {
        return Results.BadRequest(new { success = false, error = "Invalid deviceId or requestedProfileId." });
    }

    var device = await repo.CheckDeviceAccessAsync(
        request.DeviceId.Trim(),
        request.RequestedProfileId.Trim(),
        TrimOptional(request.Platform, 128),
        TrimOptional(request.AppVersion, 64),
        cancellationToken);
    return Results.Ok(new DeviceAccessResponse(
        true,
        device.DeviceId,
        device.Authorized,
        device.EffectiveProfileId));
});

app.MapPost("/api/v1/calendar/sync", async (
    CalendarSyncRequest request,
    CalendarRepository repo,
    CancellationToken cancellationToken) =>
{
    var validation = ValidateSyncRequest(request);
    if (validation.Error is not null)
    {
        return Results.BadRequest(new { success = false, error = validation.Error });
    }

    var secretValidation = ValidateSecretUnlocks(request.PendingSecretUnlocks);
    if (secretValidation.Error is not null)
    {
        return Results.BadRequest(new { success = false, error = secretValidation.Error });
    }

    ValidatedWelcomeDialogue? welcomeDialogue = null;
    if (request.WelcomeDialogue is not null &&
        (!string.IsNullOrEmpty(request.WelcomeDialogue.Outcome) ||
         !string.IsNullOrEmpty(request.WelcomeDialogue.CompletedAtUtc)))
    {
        var progress = request.WelcomeDialogue;
        if (progress.Outcome is not ("welcomed" or "offended") ||
            !DateTimeOffset.TryParse(progress.CompletedAtUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var completedAt))
        {
            return Results.BadRequest(new { success = false, error = "Invalid welcome dialogue progress." });
        }

        welcomeDialogue = new ValidatedWelcomeDialogue(progress.Outcome, completedAt);
    }

    if (enforceDeviceAccess && !await repo.IsDeviceAuthorizedForProfileAsync(
            request.DeviceId.Trim(),
            request.ProfileId.Trim(),
            cancellationToken))
    {
        return Results.Unauthorized();
    }

    var response = await repo.SynchronizeAsync(
        request.ProfileId.Trim(),
        request.DeviceId.Trim(),
        Math.Clamp(request.InitialRemainingDays, 0, 10000),
        validation.CheckIns,
        secretValidation.SecretUnlocks,
        welcomeDialogue,
        cancellationToken);
    return Results.Ok(response);
});

app.MapGet("/api/v1/calendar/{profileId}", async (
    string profileId,
    CalendarRepository repo,
    CancellationToken cancellationToken) =>
{
    if (!IsValidIdentifier(profileId))
    {
        return Results.BadRequest(new { success = false, error = "Invalid profileId." });
    }

    var state = await repo.GetOrCreateStateAsync(profileId, 240, cancellationToken);
    var secrets = await repo.GetSecretsAsync(profileId, cancellationToken);
    var welcomeDialogue = await repo.GetWelcomeDialogueAsync(profileId, cancellationToken);
    return Results.Ok(new CalendarSyncResponse(
        true,
        state.ProfileId,
        state.RemainingDays,
        state.Revision,
        state.LastCheckInLocalDate?.ToString("yyyy-MM-dd") ?? string.Empty,
        DateTimeOffset.UtcNow.ToString("O"),
        Array.Empty<string>(),
        secrets,
        Array.Empty<string>(),
        welcomeDialogue,
        state.CheckInCount));
});

app.MapPost("/api/v1/diary/sync", async (
    DiarySyncRequest request,
    CalendarRepository repo,
    CancellationToken cancellationToken) =>
{
    if (!IsValidIdentifier(request.ProfileId) || !IsValidIdentifier(request.DeviceId) ||
        !DateOnly.TryParseExact(request.StartDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var startDate))
    {
        return Results.BadRequest(new { success = false, error = "Invalid diary profile, device or start date." });
    }

    if (enforceDeviceAccess && !await repo.IsDeviceAuthorizedForProfileAsync(request.DeviceId, request.ProfileId, cancellationToken))
    {
        return Results.Unauthorized();
    }

    var pending = request.Entries ?? [];
    if (pending.Count > 100)
    {
        return Results.BadRequest(new { success = false, error = "A maximum of 100 diary entries can be synchronized at once." });
    }

    var validated = new List<ValidatedDiaryEntry>(pending.Count);
    foreach (var entry in pending)
    {
        if (entry is null || entry.Text is null || entry.Text.Length > 50000 || entry.Text.Contains('\0') ||
            !DateOnly.TryParseExact(entry.LocalDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var localDate) ||
            localDate < startDate || !Guid.TryParse(entry.EditId, out _) ||
            !DateTimeOffset.TryParse(entry.EditedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var editedAtUtc))
        {
            return Results.BadRequest(new { success = false, error = "Invalid diary entry." });
        }

        validated.Add(new ValidatedDiaryEntry(localDate, entry.Text, entry.EditId, editedAtUtc, entry.BaseEditId));
    }

    ValidatedDiaryName? name = null;
    // Unity serializes an unassigned nested DTO as an empty object in some builds.
    // Such an object represents an unchanged name, so entries can still be synchronized.
    if (request.Name is not null && !(string.IsNullOrEmpty(request.Name.Text) &&
        string.IsNullOrEmpty(request.Name.EditId) && string.IsNullOrEmpty(request.Name.EditedAtUtc) &&
        string.IsNullOrEmpty(request.Name.BaseEditId)))
    {
        var text = request.Name.Text;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 12 || text != text.Trim() ||
            !Regex.IsMatch(text, "^[А-ЯЁ0-9 ]+$", RegexOptions.CultureInvariant) ||
            !Guid.TryParse(request.Name.EditId, out _) ||
            !DateTimeOffset.TryParse(request.Name.EditedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var nameEditedAt))
        {
            return Results.BadRequest(new { success = false, error = "Invalid diary name." });
        }

        name = new ValidatedDiaryName(text, request.Name.EditId, nameEditedAt, request.Name.BaseEditId);
    }

    return Results.Ok(await repo.SynchronizeDiaryAsync(request.ProfileId, startDate, validated, name, cancellationToken));
});

app.MapPut("/api/v1/admin/calendar/{profileId}", async (
    string profileId,
    AdminCalendarUpdateRequest request,
    HttpRequest httpRequest,
    CalendarRepository repo,
    CancellationToken cancellationToken) =>
{
    if (!HasValidAdminKey(httpRequest, adminKey))
    {
        return Results.Unauthorized();
    }

    if (!IsValidIdentifier(profileId))
    {
        return Results.BadRequest(new { success = false, error = "Invalid profileId." });
    }

    if (request.RemainingDays is < 0 or > 10000)
    {
        return Results.BadRequest(new { success = false, error = "remainingDays must be between 0 and 10000." });
    }

    var state = await repo.SetRemainingDaysAsync(
        profileId,
        request.RemainingDays,
        request.Note,
        cancellationToken);
    var secrets = await repo.GetSecretsAsync(profileId, cancellationToken);
    return Results.Ok(new CalendarSyncResponse(
        true,
        state.ProfileId,
        state.RemainingDays,
        state.Revision,
        state.LastCheckInLocalDate?.ToString("yyyy-MM-dd") ?? string.Empty,
        DateTimeOffset.UtcNow.ToString("O"),
        Array.Empty<string>(),
        secrets,
        Array.Empty<string>(),
        CheckInCount: state.CheckInCount));
});

app.MapPut("/api/v1/admin/secrets/{profileId}/{secretId}", async (
    string profileId,
    string secretId,
    AdminSecretUpdateRequest request,
    HttpRequest httpRequest,
    CalendarRepository repo,
    CancellationToken cancellationToken) =>
{
    if (!HasValidAdminKey(httpRequest, adminKey))
    {
        return Results.Unauthorized();
    }

    if (!IsValidIdentifier(profileId) || !IsValidIdentifier(secretId))
    {
        return Results.BadRequest(new { success = false, error = "Invalid profileId or secretId." });
    }

    var secret = await repo.SetSecretStateAsync(
        profileId,
        secretId,
        request.IsUnlocked,
        request.Note,
        cancellationToken);
    return Results.Ok(new { success = true, profileId, secret });
});

app.MapPut("/api/v1/admin/devices/{deviceId}", async (
    string deviceId,
    AdminDeviceUpdateRequest request,
    HttpRequest httpRequest,
    CalendarRepository repo,
    CancellationToken cancellationToken) =>
{
    if (!HasValidAdminKey(httpRequest, adminKey))
    {
        return Results.Unauthorized();
    }

    if (!IsValidIdentifier(deviceId) || !IsValidIdentifier(request.ProfileId))
    {
        return Results.BadRequest(new { success = false, error = "Invalid deviceId or profileId." });
    }

    var device = await repo.SetDeviceAccessAsync(
        deviceId.Trim(),
        request.ProfileId.Trim(),
        request.IsEnabled,
        TrimOptional(request.Note, 500),
        cancellationToken);
    return Results.Ok(new DeviceAccessResponse(
        true,
        device.DeviceId,
        device.Authorized,
        device.EffectiveProfileId));
});

app.MapManagement(adminKey, enforceDeviceAccess);
app.Run();

static (string? Error, IReadOnlyList<ValidatedCheckIn> CheckIns) ValidateSyncRequest(CalendarSyncRequest request)
{
    if (!IsValidIdentifier(request.ProfileId))
    {
        return ("Invalid profileId.", Array.Empty<ValidatedCheckIn>());
    }

    if (!IsValidIdentifier(request.DeviceId))
    {
        return ("Invalid deviceId.", Array.Empty<ValidatedCheckIn>());
    }

    if (request.InitialRemainingDays is < 0 or > 10000)
    {
        return ("initialRemainingDays must be between 0 and 10000.", Array.Empty<ValidatedCheckIn>());
    }

    var pending = request.PendingCheckIns ?? [];
    if (pending.Count > 512)
    {
        return ("A maximum of 512 pending check-ins can be synchronized at once.", Array.Empty<ValidatedCheckIn>());
    }

    var validated = new List<ValidatedCheckIn>(pending.Count);
    foreach (var item in pending)
    {
        if (!Guid.TryParse(item.EventId, out var eventId))
        {
            return ("Invalid check-in eventId.", Array.Empty<ValidatedCheckIn>());
        }

        if (!DateOnly.TryParseExact(item.LocalDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var localDate))
        {
            return ("Invalid check-in localDate.", Array.Empty<ValidatedCheckIn>());
        }

        if (!DateTimeOffset.TryParse(item.CreatedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var createdAtUtc))
        {
            return ("Invalid check-in createdAtUtc.", Array.Empty<ValidatedCheckIn>());
        }

        validated.Add(new ValidatedCheckIn(eventId, item.EventId, localDate, createdAtUtc));
    }

    return (null, validated);
}

static (string? Error, IReadOnlyList<ValidatedSecretUnlock> SecretUnlocks) ValidateSecretUnlocks(
    IReadOnlyCollection<PendingSecretUnlockRequest>? pendingSecretUnlocks)
{
    var pending = pendingSecretUnlocks ?? [];
    if (pending.Count > 512)
    {
        return ("A maximum of 512 pending secret unlocks can be synchronized at once.", Array.Empty<ValidatedSecretUnlock>());
    }

    var validated = new List<ValidatedSecretUnlock>(pending.Count);
    foreach (var item in pending)
    {
        if (!Guid.TryParse(item.EventId, out var eventId))
        {
            return ("Invalid secret unlock eventId.", Array.Empty<ValidatedSecretUnlock>());
        }

        if (!IsValidIdentifier(item.SecretId))
        {
            return ("Invalid secretId.", Array.Empty<ValidatedSecretUnlock>());
        }

        if (!DateTimeOffset.TryParse(item.CreatedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var createdAtUtc))
        {
            return ("Invalid secret unlock createdAtUtc.", Array.Empty<ValidatedSecretUnlock>());
        }

        validated.Add(new ValidatedSecretUnlock(
            eventId,
            item.EventId,
            item.SecretId.Trim(),
            createdAtUtc));
    }

    return (null, validated);
}

static bool IsValidIdentifier(string? value)
{
    return !string.IsNullOrWhiteSpace(value) &&
           Regex.IsMatch(value, "^[a-zA-Z0-9_-]{1,64}$", RegexOptions.CultureInvariant);
}

static bool HasValidAdminKey(HttpRequest request, string expectedKey)
{
    if (!request.Headers.TryGetValue("X-Admin-Key", out var suppliedValues))
    {
        return false;
    }

    var suppliedKey = suppliedValues.ToString();
    var expectedBytes = Encoding.UTF8.GetBytes(expectedKey);
    var suppliedBytes = Encoding.UTF8.GetBytes(suppliedKey);
    return expectedBytes.Length == suppliedBytes.Length &&
           CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
}

static string? TrimOptional(string? value, int maximumLength)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return null;
    }

    var trimmed = value.Trim();
    return trimmed.Length <= maximumLength ? trimmed : trimmed[..maximumLength];
}
