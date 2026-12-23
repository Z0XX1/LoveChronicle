using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace LoveChronicle.Api;

internal static class AdminEndpoints
{
    private const string Player = "wife";

    public static void MapManagement(this WebApplication app, string adminKey, bool enforceDeviceAccess)
    {
        var admin = app.MapGroup("/api/v1/admin/game");
        admin.AddEndpointFilter(async (context, next) =>
        {
            var request = context.HttpContext.Request;
            var supplied = request.Headers["X-Admin-Key"].ToString();
            var device = request.Headers["X-Device-Id"].ToString();
            var repository = context.HttpContext.RequestServices.GetRequiredService<CalendarRepository>();
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(adminKey)) ||
                !await repository.IsDeviceAuthorizedForProfileAsync(device, "admin", context.HttpContext.RequestAborted))
                return Results.Unauthorized();
            return await next(context);
        });

        admin.MapGet("/dashboard", async (AdminRepository repo, CalendarRepository calendar, AchievementRepository achievements, CancellationToken ct) =>
        {
            var state = await calendar.GetOrCreateStateAsync(Player, 240, ct);
            return Results.Ok(new AdminDashboard(true, await repo.GetEnvironmentAsync(Player, ct), await repo.GetDiaryAsync(Player, ct),
                await repo.GetDialoguesAsync(Player, false, ct), await repo.GetRunsAsync(Player, ct), await calendar.GetWelcomeDialogueAsync(Player, ct), state.RemainingDays,
                await achievements.SynchronizeAsync(Player, -1, [], ct), await achievements.SynchronizeAsync("admin", -1, [], ct)));
        });

        admin.MapPut("/achievements/reset/{profile}", async (string profile, AchievementRepository achievements, CancellationToken ct) =>
        {
            if (profile is not ("wife" or "admin")) return Results.BadRequest(new { error = "Некорректный профиль." });
            return Results.Ok(new AchievementSyncResponse(true, await achievements.ResetAsync(profile, ct)));
        });

        admin.MapPut("/achievements/{profile}/{id}", async (string profile, string id, AchievementUpdateRequest request,
            AchievementRepository achievements, CancellationToken ct) =>
        {
            if (profile is not ("wife" or "admin")) return Results.BadRequest(new { error = "Некорректный профиль." });
            if (!AchievementCatalog.Definitions.Any(definition => definition.Id == id))
                return Results.NotFound(new { error = "Достижение не найдено." });
            return Results.Ok(new AchievementSyncResponse(true, await achievements.SetUnlockedAsync(profile, id, request.Unlocked, ct)));
        });

        app.MapPost("/api/v1/achievements/sync", async (AchievementSyncRequest request, AchievementRepository achievements, CalendarRepository calendar, CancellationToken ct) =>
        {
            if (request.ProfileId is not ("wife" or "admin") || string.IsNullOrWhiteSpace(request.DeviceId) || request.DeviceId.Length > 64 ||
                request.Generation < 0 || (request.UnlockedIds?.Length ?? 0) > 10000)
                return Results.BadRequest(new { error = "Invalid achievement synchronization." });
            if ((enforceDeviceAccess || request.ProfileId == "admin") && !await calendar.IsDeviceAuthorizedForProfileAsync(request.DeviceId, request.ProfileId, ct))
                return Results.Unauthorized();
            return Results.Ok(new AchievementSyncResponse(true, await achievements.SynchronizeAsync(request.ProfileId, request.Generation, request.UnlockedIds ?? [], ct)));
        });

        admin.MapPut("/calendar", async (AdminCalendarUpdateRequest request, CalendarRepository calendar, CancellationToken ct) =>
        {
            if (request.RemainingDays is < 0 or > 10000) return Results.BadRequest(new { error = "Укажите число от 0 до 10000." });
            var state = await calendar.SetRemainingDaysAsync(Player, request.RemainingDays, "In-game admin menu", ct);
            return Results.Ok(new { success = true, state.RemainingDays });
        });

        admin.MapPut("/environment", async (EnvironmentOverride settings, AdminRepository repo, CancellationToken ct) =>
        {
            if (settings.Weather is < -1 or > 10 || settings.TimeOfDay is < -1 or > 2 || settings.Season is < -1 or > 2)
                return Results.BadRequest(new { error = "Некорректные настройки окружения." });
            return Results.Ok(await repo.SaveEnvironmentAsync(Player, settings, ct));
        });

        admin.MapPut("/diary/name", async (AdminDiaryName request, AdminRepository repo, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > 12 || request.Text != request.Text.Trim() ||
                !Regex.IsMatch(request.Text, "^[А-ЯЁ0-9 ]+$", RegexOptions.CultureInvariant))
                return Results.BadRequest(new { error = "Название должно содержать от 1 до 12 русских букв, цифр или пробелов." });
            return await repo.EditDiaryAsync(Player, null, request.Text, ct) ? Results.Ok(new { success = true }) : Results.NotFound();
        });

        admin.MapPut("/diary/entries/{date}", async (string date, AdminDiaryEntry request, AdminRepository repo, CancellationToken ct) =>
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-1));
            if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) || day > today ||
                request.Text is null || request.Text.Length > 50000 || request.Text.Contains('\0'))
                return Results.BadRequest(new { error = "Некорректная дата или текст записи." });
            return await repo.EditDiaryAsync(Player, day, request.Text, ct) ? Results.Ok(new { success = true }) : Results.NotFound();
        });

        admin.MapPut("/dialogues/{id}", async (string id, AuthoredDialogue dialogue, AdminRepository repo, CancellationToken ct) =>
        {
            if (id != dialogue.Id || !Guid.TryParse(id, out _)) return Results.BadRequest(new { error = "Некорректный ID." });
            var error = DialogueValidation.Validate(dialogue);
            if (error is not null) return Results.BadRequest(new { error });
            return await repo.SaveDialogueAsync(Player, dialogue, ct) ? Results.Ok(new { success = true })
                : Results.Conflict(new { error = "Опубликованный диалог уже существует. Создайте его копию для изменений." });
        });

        app.MapPost("/api/v1/game/sync", async (GameSyncRequest request, AdminRepository repo, CalendarRepository calendar, CancellationToken ct) =>
        {
            if (request.ProfileId is not ("wife" or "admin") || string.IsNullOrWhiteSpace(request.DeviceId) || request.DeviceId.Length > 64)
                return Results.BadRequest(new { error = "Invalid profile or device." });
            if (enforceDeviceAccess && !await calendar.IsDeviceAuthorizedForProfileAsync(request.DeviceId, request.ProfileId, ct))
                return Results.Unauthorized();
            var profile = request.ProfileId;
            var dialogues = await repo.GetDialoguesAsync(profile, true, ct);
            var byId = dialogues.ToDictionary(value => value.Id);
            var runs = request.Runs ?? [];
            if (runs.Length > 500 || runs.Any(run => run is null || run.DialogueId is null ||
                (byId.TryGetValue(run.DialogueId, out var script) && !DialogueValidation.IsValidRun(script, run))))
                return Results.BadRequest(new { error = "Invalid dialogue progress." });
            foreach (var run in runs.Where(run => byId.ContainsKey(run.DialogueId))) await repo.SaveRunAsync(profile, run, ct);
            if (request.Environment is { Weather: >= 0 and <= 10, TimeOfDay: 1 or 2, Season: 1 or 2 } report)
                await repo.ReportEnvironmentAsync(profile, report, ct);
            var environment = await repo.GetEnvironmentAsync(profile, ct);
            return Results.Ok(new GameSyncResponse(true, environment.Settings, dialogues, await repo.GetRunsAsync(profile, ct)));
        });
    }
}
