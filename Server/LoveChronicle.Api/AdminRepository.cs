using System.Data;
using System.Text.Json;
using Npgsql;

namespace LoveChronicle.Api;

public sealed class AdminRepository(NpgsqlDataSource dataSource)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task InitializeAsync()
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS environment_overrides (
                profile_id text PRIMARY KEY, weather integer NOT NULL, time_of_day integer NOT NULL,
                season integer NOT NULL, revision bigint NOT NULL DEFAULT 1
            );
            CREATE TABLE IF NOT EXISTS environment_reports (
                profile_id text PRIMARY KEY, weather integer NOT NULL, time_of_day integer NOT NULL,
                season integer NOT NULL, reported_at timestamptz NOT NULL DEFAULT now()
            );
            CREATE TABLE IF NOT EXISTS authored_dialogues (
                profile_id text NOT NULL, id uuid NOT NULL, title text NOT NULL, script text NOT NULL,
                published boolean NOT NULL DEFAULT false, created_at timestamptz NOT NULL DEFAULT now(),
                updated_at timestamptz NOT NULL DEFAULT now(), PRIMARY KEY (profile_id, id)
            );
            CREATE TABLE IF NOT EXISTS dialogue_runs (
                profile_id text NOT NULL, dialogue_id uuid NOT NULL, progress text NOT NULL,
                step_count integer NOT NULL, updated_at timestamptz NOT NULL DEFAULT now(),
                PRIMARY KEY (profile_id, dialogue_id), FOREIGN KEY (profile_id, dialogue_id)
                    REFERENCES authored_dialogues(profile_id, id)
            );
            """;
        await using var command = dataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<EnvironmentOverride> SaveEnvironmentAsync(string profile, EnvironmentOverride settings, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO environment_overrides (profile_id, weather, time_of_day, season)
            VALUES (@profile, @weather, @time, @season)
            ON CONFLICT (profile_id) DO UPDATE SET weather = EXCLUDED.weather, time_of_day = EXCLUDED.time_of_day,
                season = EXCLUDED.season, revision = environment_overrides.revision + 1
            RETURNING revision;
            """;
        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("profile", profile);
        command.Parameters.AddWithValue("weather", settings.Weather);
        command.Parameters.AddWithValue("time", settings.TimeOfDay);
        command.Parameters.AddWithValue("season", settings.Season);
        return settings with { Revision = (long)(await command.ExecuteScalarAsync(ct))! };
    }

    public async Task<EnvironmentStatus> GetEnvironmentAsync(string profile, CancellationToken ct)
    {
        var settings = new EnvironmentOverride();
        await using (var command = dataSource.CreateCommand("SELECT weather,time_of_day,season,revision FROM environment_overrides WHERE profile_id=@profile"))
        {
            command.Parameters.AddWithValue("profile", profile);
            await using var reader = await command.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct)) settings = new EnvironmentOverride(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt64(3));
        }
        await using var report = dataSource.CreateCommand("SELECT weather,time_of_day,season,reported_at FROM environment_reports WHERE profile_id=@profile");
        report.Parameters.AddWithValue("profile", profile);
        await using var current = await report.ExecuteReaderAsync(ct);
        return await current.ReadAsync(ct)
            ? new EnvironmentStatus(settings, new EnvironmentReport(current.GetInt32(0), current.GetInt32(1), current.GetInt32(2)), current.GetDateTime(3).ToUniversalTime().ToString("O"))
            : new EnvironmentStatus(settings, null, "");
    }

    public async Task ReportEnvironmentAsync(string profile, EnvironmentReport report, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO environment_reports (profile_id,weather,time_of_day,season) VALUES (@profile,@weather,@time,@season)
            ON CONFLICT (profile_id) DO UPDATE SET weather=EXCLUDED.weather,time_of_day=EXCLUDED.time_of_day,
                season=EXCLUDED.season,reported_at=now();
            """;
        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("profile", profile);
        command.Parameters.AddWithValue("weather", report.Weather);
        command.Parameters.AddWithValue("time", report.TimeOfDay);
        command.Parameters.AddWithValue("season", report.Season);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<DiarySyncResponse?> GetDiaryAsync(string profile, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await using var state = new NpgsqlCommand("SELECT start_date FROM diary_state WHERE profile_id=@profile", connection, transaction);
        state.Parameters.AddWithValue("profile", profile);
        if (await state.ExecuteScalarAsync(ct) is not DateOnly start) return null;
        var entries = new List<DiaryEntryRequest>();
        await using (var command = new NpgsqlCommand("SELECT local_date,entry_text,edit_id,edited_at FROM diary_entries WHERE profile_id=@profile ORDER BY local_date", connection, transaction))
        {
            command.Parameters.AddWithValue("profile", profile);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct)) entries.Add(new DiaryEntryRequest(reader.GetFieldValue<DateOnly>(0).ToString("yyyy-MM-dd"), reader.GetString(1), reader.GetString(2), reader.GetDateTime(3).ToUniversalTime().ToString("O")));
        }
        DiaryNameRequest? name = null;
        await using (var command = new NpgsqlCommand("SELECT title,edit_id,edited_at FROM diary_names WHERE profile_id=@profile", connection, transaction))
        {
            command.Parameters.AddWithValue("profile", profile);
            await using var reader = await command.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct)) name = new DiaryNameRequest(reader.GetString(0), reader.GetString(1), reader.GetDateTime(2).ToUniversalTime().ToString("O"));
        }
        await transaction.CommitAsync(ct);
        return new DiarySyncResponse(true, start.ToString("yyyy-MM-dd"), entries, name);
    }

    public async Task<bool> EditDiaryAsync(string profile, DateOnly? date, string text, CancellationToken ct)
    {
        var sql = date.HasValue ? """
            INSERT INTO diary_entries (profile_id,local_date,entry_text,edit_id,edited_at,admin_edit_id)
            SELECT profile_id,@date,@text,@edit,clock_timestamp(),@edit FROM diary_state WHERE profile_id=@profile AND start_date<=@date
            ON CONFLICT (profile_id,local_date) DO UPDATE SET entry_text=EXCLUDED.entry_text,edit_id=EXCLUDED.edit_id,
                edited_at=GREATEST(EXCLUDED.edited_at,diary_entries.edited_at+interval '1 microsecond'),admin_edit_id=@edit;
            """ : """
            INSERT INTO diary_names (profile_id,title,edit_id,edited_at,admin_edit_id)
            SELECT profile_id,@text,@edit,clock_timestamp(),@edit FROM diary_state WHERE profile_id=@profile
            ON CONFLICT (profile_id) DO UPDATE SET title=EXCLUDED.title,edit_id=EXCLUDED.edit_id,
                edited_at=GREATEST(EXCLUDED.edited_at,diary_names.edited_at+interval '1 microsecond'),admin_edit_id=@edit;
            """;
        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("profile", profile);
        command.Parameters.AddWithValue("text", text);
        command.Parameters.AddWithValue("edit", Guid.NewGuid().ToString("N"));
        if (date.HasValue) command.Parameters.AddWithValue("date", date.Value);
        return await command.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<AuthoredDialogue[]> GetDialoguesAsync(string profile, bool publishedOnly, CancellationToken ct)
    {
        const string sql = "SELECT script,published,created_at,updated_at FROM authored_dialogues WHERE profile_id=@profile AND (NOT @published OR published) ORDER BY created_at,id";
        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("profile", profile);
        command.Parameters.AddWithValue("published", publishedOnly);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var result = new List<AuthoredDialogue>();
        while (await reader.ReadAsync(ct))
        {
            var script = JsonSerializer.Deserialize<AuthoredDialogue>(reader.GetString(0), Json)!;
            result.Add(script with { Published = reader.GetBoolean(1), CreatedAtUtc = reader.GetDateTime(2).ToUniversalTime().ToString("O"), UpdatedAtUtc = reader.GetDateTime(3).ToUniversalTime().ToString("O") });
        }
        return result.ToArray();
    }

    public async Task<bool> SaveDialogueAsync(string profile, AuthoredDialogue dialogue, CancellationToken ct)
    {
        // Published scripts stay immutable so offline progress and the answer history always refer to the same script.
        const string sql = """
            INSERT INTO authored_dialogues (profile_id,id,title,script,published) VALUES (@profile,@id,@title,@script,@published)
            ON CONFLICT (profile_id,id) DO UPDATE SET title=EXCLUDED.title,script=EXCLUDED.script,
                published=EXCLUDED.published,updated_at=now() WHERE NOT authored_dialogues.published;
            """;
        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("profile", profile);
        command.Parameters.AddWithValue("id", Guid.Parse(dialogue.Id));
        command.Parameters.AddWithValue("title", dialogue.Title);
        command.Parameters.AddWithValue("script", JsonSerializer.Serialize(dialogue, Json));
        command.Parameters.AddWithValue("published", dialogue.Published);
        return await command.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<DialogueRun[]> GetRunsAsync(string profile, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand("SELECT progress FROM dialogue_runs WHERE profile_id=@profile ORDER BY updated_at");
        command.Parameters.AddWithValue("profile", profile);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var result = new List<DialogueRun>();
        while (await reader.ReadAsync(ct)) result.Add(JsonSerializer.Deserialize<DialogueRun>(reader.GetString(0), Json)!);
        return result.ToArray();
    }

    public async Task SaveRunAsync(string profile, DialogueRun run, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO dialogue_runs (profile_id,dialogue_id,progress,step_count) VALUES (@profile,@id,@progress,@steps)
            ON CONFLICT (profile_id,dialogue_id) DO UPDATE SET progress=EXCLUDED.progress,step_count=EXCLUDED.step_count,updated_at=now()
            WHERE EXCLUDED.step_count>dialogue_runs.step_count;
            """;
        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("profile", profile);
        command.Parameters.AddWithValue("id", Guid.Parse(run.DialogueId));
        command.Parameters.AddWithValue("progress", JsonSerializer.Serialize(run, Json));
        command.Parameters.AddWithValue("steps", run.StepCount);
        await command.ExecuteNonQueryAsync(ct);
    }
}
