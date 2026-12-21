using System.Data;
using Npgsql;

namespace LoveChronicle.Api;

public sealed record AchievementRevocation(string Id, long Generation);
public sealed record AchievementSnapshot(long Generation, AchievementDefinition[] Definitions, string[] UnlockedIds,
    long ResetGeneration, AchievementRevocation[] Revocations);
public sealed record AchievementSyncRequest(string ProfileId, string DeviceId, long Generation, string[]? UnlockedIds);
public sealed record AchievementSyncResponse(bool Success, AchievementSnapshot Achievements);
public sealed record AchievementUpdateRequest(bool Unlocked);

public sealed class AchievementRepository(NpgsqlDataSource dataSource)
{
    private static readonly string[] ClientAchievements = ["welcome_dialogue", "first_check_in"];
    private sealed record ProfileState(long Generation, long ResetGeneration, DateTime? ResetAt);
    private sealed record Revocation(long Generation, DateTime ResetAt);

    public async Task InitializeAsync()
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS achievement_profiles (
                profile_id text PRIMARY KEY, generation bigint NOT NULL DEFAULT 0,
                reset_at timestamptz NULL
            );
            ALTER TABLE achievement_profiles ADD COLUMN IF NOT EXISTS reset_generation bigint;
            UPDATE achievement_profiles SET reset_generation=CASE WHEN reset_at IS NULL THEN 0 ELSE generation END
                WHERE reset_generation IS NULL;
            ALTER TABLE achievement_profiles ALTER COLUMN reset_generation SET DEFAULT 0;
            ALTER TABLE achievement_profiles ALTER COLUMN reset_generation SET NOT NULL;
            CREATE TABLE IF NOT EXISTS achievement_unlocks (
                profile_id text NOT NULL REFERENCES achievement_profiles(profile_id),
                achievement_id text NOT NULL,
                unlocked_at timestamptz NOT NULL DEFAULT now(), PRIMARY KEY (profile_id, achievement_id)
            );
            CREATE TABLE IF NOT EXISTS achievement_revocations (
                profile_id text NOT NULL REFERENCES achievement_profiles(profile_id), achievement_id text NOT NULL,
                generation bigint NOT NULL, reset_at timestamptz NOT NULL, PRIMARY KEY (profile_id,achievement_id)
            );
            """;
        await using var command = dataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    // The profile row serializes sync and reset. Claims from older generations are ignored.
    public async Task<AchievementSnapshot> SynchronizeAsync(string profile, long generation, string[] claims, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await LockProfileAsync(connection, transaction, profile, ct);
        var current = await ReadProfileAsync(connection, transaction, profile, ct);
        var revocations = await ReadRevocationsAsync(connection, transaction, profile, ct);
        var unlocked = await ReadUnlockedAsync(connection, transaction, profile, ct);
        var previous = unlocked.ToHashSet(StringComparer.Ordinal);
        if (generation >= current.ResetGeneration && generation <= current.Generation)
            unlocked.UnionWith(claims.Intersect(ClientAchievements).Where(id =>
                !revocations.TryGetValue(id, out var revoked) || generation >= revoked.Generation));

        // Each revoked achievement starts counting again from its own reset date.
        var lockedRules = AchievementCatalog.Rules.Where(rule => !unlocked.Contains(rule.Definition.Id))
            .GroupBy(rule => revocations.TryGetValue(rule.Definition.Id, out var revoked) ? revoked.ResetAt : current.ResetAt);
        foreach (var group in lockedRules)
        {
            var facts = await ReadFactsAsync(connection, transaction, profile, group.Key, ct);
            foreach (var rule in group)
                if (rule.IsMet(facts)) unlocked.Add(rule.Definition.Id);
        }

        var newlyUnlocked = unlocked.Except(previous).ToArray();
        if (newlyUnlocked.Length > 0)
        {
            await using var command = new NpgsqlCommand("""
                INSERT INTO achievement_unlocks (profile_id,achievement_id)
                SELECT @profile,id FROM unnest(@ids) AS ids(id) ON CONFLICT DO NOTHING;
                """, connection, transaction);
            command.Parameters.AddWithValue("profile", profile);
            command.Parameters.AddWithValue("ids", newlyUnlocked);
            await command.ExecuteNonQueryAsync(ct);
        }

        await transaction.CommitAsync(ct);
        return Snapshot(current, unlocked, revocations);
    }

    public async Task<AchievementSnapshot> ResetAsync(string profile, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await LockProfileAsync(connection, transaction, profile, ct);
        await using var command = new NpgsqlCommand("""
            DELETE FROM achievement_unlocks WHERE profile_id=@profile;
            DELETE FROM achievement_revocations WHERE profile_id=@profile;
            UPDATE achievement_profiles SET generation=generation+1,reset_generation=generation+1,reset_at=clock_timestamp() WHERE profile_id=@profile;
            """, connection, transaction);
        command.Parameters.AddWithValue("profile", profile);
        await command.ExecuteNonQueryAsync(ct);
        var current = await ReadProfileAsync(connection, transaction, profile, ct);
        await transaction.CommitAsync(ct);
        return Snapshot(current, [], []);
    }

    public async Task<AchievementSnapshot> SetUnlockedAsync(string profile, string achievementId, bool grant, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await LockProfileAsync(connection, transaction, profile, ct);
        var unlocked = await ReadUnlockedAsync(connection, transaction, profile, ct);
        if (grant ? unlocked.Add(achievementId) : unlocked.Remove(achievementId))
        {
            var sql = grant ? """
                UPDATE achievement_profiles SET generation=generation+1 WHERE profile_id=@profile;
                INSERT INTO achievement_unlocks (profile_id,achievement_id) VALUES (@profile,@id);
                """ : """
                UPDATE achievement_profiles SET generation=generation+1 WHERE profile_id=@profile;
                DELETE FROM achievement_unlocks WHERE profile_id=@profile AND achievement_id=@id;
                INSERT INTO achievement_revocations (profile_id,achievement_id,generation,reset_at)
                SELECT profile_id,@id,generation,clock_timestamp() FROM achievement_profiles WHERE profile_id=@profile
                ON CONFLICT (profile_id,achievement_id) DO UPDATE SET generation=EXCLUDED.generation,reset_at=EXCLUDED.reset_at;
                """;
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("profile", profile);
            command.Parameters.AddWithValue("id", achievementId);
            await command.ExecuteNonQueryAsync(ct);
        }
        var current = await ReadProfileAsync(connection, transaction, profile, ct);
        var revocations = await ReadRevocationsAsync(connection, transaction, profile, ct);
        await transaction.CommitAsync(ct);
        return Snapshot(current, unlocked, revocations);
    }

    private static async Task LockProfileAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string profile, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO achievement_profiles (profile_id) VALUES (@profile) ON CONFLICT DO NOTHING;
            SELECT generation FROM achievement_profiles WHERE profile_id=@profile FOR UPDATE;
            """, connection, transaction);
        command.Parameters.AddWithValue("profile", profile);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<ProfileState> ReadProfileAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string profile, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT generation,reset_generation,reset_at FROM achievement_profiles WHERE profile_id=@profile", connection, transaction);
        command.Parameters.AddWithValue("profile", profile);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return new ProfileState(reader.GetInt64(0), reader.GetInt64(1), reader.IsDBNull(2) ? null : reader.GetDateTime(2));
    }

    private static async Task<Dictionary<string, Revocation>> ReadRevocationsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string profile, CancellationToken ct)
    {
        var revocations = new Dictionary<string, Revocation>(StringComparer.Ordinal);
        await using var command = new NpgsqlCommand("SELECT achievement_id,generation,reset_at FROM achievement_revocations WHERE profile_id=@profile", connection, transaction);
        command.Parameters.AddWithValue("profile", profile);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) revocations.Add(reader.GetString(0), new Revocation(reader.GetInt64(1), reader.GetDateTime(2)));
        return revocations;
    }

    private static async Task<HashSet<string>> ReadUnlockedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string profile, CancellationToken ct)
    {
        var unlocked = new HashSet<string>(StringComparer.Ordinal);
        await using var command = new NpgsqlCommand("SELECT achievement_id FROM achievement_unlocks WHERE profile_id=@profile", connection, transaction);
        command.Parameters.AddWithValue("profile", profile);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) unlocked.Add(reader.GetString(0));
        return unlocked;
    }

    private static async Task<AchievementFacts> ReadFactsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        string profile, DateTime? resetAt, CancellationToken ct)
    {
        // Ignore gameplay that predates the applicable achievement reset.
        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (SELECT 1 FROM welcome_dialogue_progress w
                WHERE w.profile_id=@profile AND (@reset IS NULL OR w.completed_at>@reset)),
                (SELECT count(*) FROM calendar_check_ins c
                WHERE c.profile_id=@profile AND (@reset IS NULL OR c.client_created_at>@reset)),
                (SELECT count(*) FROM diary_entries e
                WHERE e.profile_id=@profile AND btrim(e.entry_text)<>'' AND (@reset IS NULL OR e.edited_at>@reset)),
                ARRAY(SELECT r.dialogue_id::text FROM dialogue_runs r
                WHERE r.profile_id=@profile AND (r.progress::jsonb->>'completed')::boolean
                AND (@reset IS NULL OR r.updated_at>@reset)),
                (SELECT count(*) FROM calendar_secrets s
                WHERE s.profile_id=@profile AND s.is_unlocked AND (@reset IS NULL OR s.unlocked_at>@reset));
            """, connection, transaction);
        command.Parameters.AddWithValue("profile", profile);
        command.Parameters.AddWithValue("reset", NpgsqlTypes.NpgsqlDbType.TimestampTz, (object?)resetAt ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return new AchievementFacts(reader.GetBoolean(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetFieldValue<string[]>(3), reader.GetInt64(4));
    }

    private static AchievementSnapshot Snapshot(ProfileState profile, HashSet<string> unlocked, Dictionary<string, Revocation> revocations) =>
        new(profile.Generation, AchievementCatalog.Definitions, AchievementCatalog.Definitions.Where(definition => unlocked.Contains(definition.Id)).Select(definition => definition.Id).ToArray(),
            profile.ResetGeneration, revocations.OrderBy(item => item.Key, StringComparer.Ordinal).Select(item => new AchievementRevocation(item.Key, item.Value.Generation)).ToArray());
}
