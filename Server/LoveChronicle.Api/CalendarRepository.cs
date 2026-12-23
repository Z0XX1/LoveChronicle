using System.Data;
using Npgsql;

namespace LoveChronicle.Api;

public sealed class CalendarRepository(NpgsqlDataSource dataSource)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS device_registry (
                device_id text PRIMARY KEY,
                requested_profile_id text NOT NULL,
                assigned_profile_id text NULL,
                is_enabled boolean NOT NULL DEFAULT false,
                platform text NULL,
                app_version text NULL,
                first_seen_at timestamptz NOT NULL DEFAULT now(),
                last_seen_at timestamptz NOT NULL DEFAULT now(),
                updated_at timestamptz NOT NULL DEFAULT now()
            );

            CREATE TABLE IF NOT EXISTS device_admin_changes (
                id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                device_id text NOT NULL,
                previous_profile_id text NULL,
                new_profile_id text NOT NULL,
                previous_is_enabled boolean NULL,
                new_is_enabled boolean NOT NULL,
                note text NULL,
                changed_at timestamptz NOT NULL DEFAULT now()
            );

            CREATE TABLE IF NOT EXISTS calendar_state (
                profile_id text PRIMARY KEY,
                remaining_days integer NOT NULL CHECK (remaining_days >= 0),
                revision bigint NOT NULL DEFAULT 0 CHECK (revision >= 0),
                last_check_in_local_date date NULL,
                updated_at timestamptz NOT NULL DEFAULT now()
            );

            CREATE TABLE IF NOT EXISTS calendar_check_ins (
                event_id uuid PRIMARY KEY,
                profile_id text NOT NULL REFERENCES calendar_state(profile_id) ON DELETE CASCADE,
                device_id text NOT NULL,
                local_date date NOT NULL,
                client_created_at timestamptz NOT NULL,
                received_at timestamptz NOT NULL DEFAULT now(),
                UNIQUE (profile_id, local_date)
            );

            CREATE INDEX IF NOT EXISTS calendar_check_ins_profile_received_idx
                ON calendar_check_ins(profile_id, received_at DESC);

            CREATE TABLE IF NOT EXISTS calendar_secret_unlocks (
                event_id uuid PRIMARY KEY,
                profile_id text NOT NULL REFERENCES calendar_state(profile_id) ON DELETE CASCADE,
                device_id text NOT NULL,
                secret_id text NOT NULL,
                client_created_at timestamptz NOT NULL,
                received_at timestamptz NOT NULL DEFAULT now()
            );

            CREATE INDEX IF NOT EXISTS calendar_secret_unlocks_profile_received_idx
                ON calendar_secret_unlocks(profile_id, received_at DESC);

            CREATE TABLE IF NOT EXISTS calendar_secrets (
                profile_id text NOT NULL REFERENCES calendar_state(profile_id) ON DELETE CASCADE,
                secret_id text NOT NULL,
                is_unlocked boolean NOT NULL DEFAULT false,
                unlocked_at timestamptz NULL,
                updated_at timestamptz NOT NULL DEFAULT now(),
                PRIMARY KEY (profile_id, secret_id)
            );

            CREATE TABLE IF NOT EXISTS calendar_admin_changes (
                id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                profile_id text NOT NULL,
                previous_remaining_days integer NULL,
                new_remaining_days integer NOT NULL,
                note text NULL,
                changed_at timestamptz NOT NULL DEFAULT now()
            );

            CREATE TABLE IF NOT EXISTS calendar_admin_secret_changes (
                id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                profile_id text NOT NULL,
                secret_id text NOT NULL,
                previous_is_unlocked boolean NULL,
                new_is_unlocked boolean NOT NULL,
                note text NULL,
                changed_at timestamptz NOT NULL DEFAULT now()
            );

            CREATE TABLE IF NOT EXISTS diary_state (
                profile_id text PRIMARY KEY,
                start_date date NOT NULL
            );

            CREATE TABLE IF NOT EXISTS diary_names (
                profile_id text PRIMARY KEY REFERENCES diary_state(profile_id) ON DELETE CASCADE,
                title text NOT NULL CHECK (char_length(title) BETWEEN 1 AND 12),
                edit_id text NOT NULL,
                edited_at timestamptz NOT NULL
            );

            CREATE TABLE IF NOT EXISTS diary_entries (
                profile_id text NOT NULL REFERENCES diary_state(profile_id) ON DELETE CASCADE,
                local_date date NOT NULL,
                entry_text text NOT NULL,
                edit_id text NOT NULL,
                edited_at timestamptz NOT NULL,
                PRIMARY KEY (profile_id, local_date)
            );

            CREATE TABLE IF NOT EXISTS welcome_dialogue_progress (
                profile_id text PRIMARY KEY REFERENCES calendar_state(profile_id) ON DELETE CASCADE,
                outcome text NOT NULL CHECK (outcome IN ('welcomed', 'offended')),
                completed_at timestamptz NOT NULL
            );

            ALTER TABLE diary_names ADD COLUMN IF NOT EXISTS admin_edit_id text NULL;
            ALTER TABLE diary_entries ADD COLUMN IF NOT EXISTS admin_edit_id text NULL;

            -- Migrate the old default countdown while preserving recorded days and manual overrides.
            WITH counts AS (
                SELECT s.profile_id, count(c.event_id)::integer AS check_ins
                FROM calendar_state s LEFT JOIN calendar_check_ins c ON c.profile_id=s.profile_id
                GROUP BY s.profile_id
            )
            UPDATE calendar_state s SET remaining_days=GREATEST(0,240-counts.check_ins),
                revision=s.revision+1, updated_at=now()
            FROM counts WHERE s.profile_id=counts.profile_id
                AND s.remaining_days=365-counts.check_ins AND s.remaining_days>0
                AND NOT EXISTS (SELECT 1 FROM calendar_admin_changes a WHERE a.profile_id=s.profile_id);
            """;

        await using var command = dataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<DiarySyncResponse> SynchronizeDiaryAsync(
        string profileId,
        DateOnly startDate,
        IReadOnlyList<ValidatedDiaryEntry> entries,
        ValidatedDiaryName? name,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        const string stateSql = """
            INSERT INTO diary_state (profile_id, start_date) VALUES (@profileId, @startDate)
            ON CONFLICT (profile_id) DO UPDATE
            SET start_date = LEAST(diary_state.start_date, EXCLUDED.start_date)
            RETURNING start_date;
            """;
        await using var stateCommand = new NpgsqlCommand(stateSql, connection, transaction);
        stateCommand.Parameters.AddWithValue("profileId", profileId);
        stateCommand.Parameters.AddWithValue("startDate", startDate);
        DateOnly savedStartDate;
        await using (var reader = await stateCommand.ExecuteReaderAsync(cancellationToken))
        {
            await reader.ReadAsync(cancellationToken);
            savedStartDate = reader.GetFieldValue<DateOnly>(0);
        }

        if (name is not null)
        {
            const string nameSql = """
                INSERT INTO diary_names (profile_id, title, edit_id, edited_at)
                VALUES (@profileId, @title, @editId, @editedAt)
                ON CONFLICT (profile_id) DO UPDATE
                SET title = EXCLUDED.title, edit_id = EXCLUDED.edit_id, edited_at = EXCLUDED.edited_at
                WHERE (EXCLUDED.edited_at, EXCLUDED.edit_id) > (diary_names.edited_at, diary_names.edit_id)
                  AND (diary_names.admin_edit_id IS NULL OR @baseEditId = diary_names.admin_edit_id);
                """;
            await using var command = new NpgsqlCommand(nameSql, connection, transaction);
            command.Parameters.AddWithValue("profileId", profileId);
            command.Parameters.AddWithValue("title", name.Text);
            command.Parameters.AddWithValue("editId", name.EditId);
            command.Parameters.AddWithValue("editedAt", name.EditedAtUtc.ToUniversalTime());
            command.Parameters.AddWithValue("baseEditId", name.BaseEditId ?? "");
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var entry in entries.OrderBy(entry => entry.LocalDate))
        {
            const string entrySql = """
                INSERT INTO diary_entries (profile_id, local_date, entry_text, edit_id, edited_at)
                VALUES (@profileId, @localDate, @entryText, @editId, @editedAt)
                ON CONFLICT (profile_id, local_date) DO UPDATE
                SET entry_text = EXCLUDED.entry_text,
                    edit_id = EXCLUDED.edit_id,
                    edited_at = EXCLUDED.edited_at
                WHERE (EXCLUDED.edited_at, EXCLUDED.edit_id) > (diary_entries.edited_at, diary_entries.edit_id)
                  AND (diary_entries.admin_edit_id IS NULL OR @baseEditId = diary_entries.admin_edit_id);
                """;
            await using var command = new NpgsqlCommand(entrySql, connection, transaction);
            command.Parameters.AddWithValue("profileId", profileId);
            command.Parameters.AddWithValue("localDate", entry.LocalDate);
            command.Parameters.AddWithValue("entryText", entry.Text);
            command.Parameters.AddWithValue("editId", entry.EditId);
            command.Parameters.AddWithValue("editedAt", entry.EditedAtUtc.ToUniversalTime());
            command.Parameters.AddWithValue("baseEditId", entry.BaseEditId ?? "");
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        const string readSql = """
            SELECT local_date, entry_text, edit_id, edited_at, admin_edit_id
            FROM diary_entries WHERE profile_id = @profileId ORDER BY local_date;
            """;
        var savedEntries = new List<DiaryEntryRequest>();
        await using (var command = new NpgsqlCommand(readSql, connection, transaction))
        {
            command.Parameters.AddWithValue("profileId", profileId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                savedEntries.Add(new DiaryEntryRequest(
                    reader.GetFieldValue<DateOnly>(0).ToString("yyyy-MM-dd"),
                    reader.GetString(1),
                    reader.GetString(2),
                    ToDateTimeOffset(reader.GetDateTime(3)).ToString("O"), reader.IsDBNull(4) ? null : reader.GetString(4)));
            }
        }

        DiaryNameRequest? savedName = null;
        const string readNameSql = "SELECT title, edit_id, edited_at, admin_edit_id FROM diary_names WHERE profile_id = @profileId;";
        await using (var command = new NpgsqlCommand(readNameSql, connection, transaction))
        {
            command.Parameters.AddWithValue("profileId", profileId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                savedName = new DiaryNameRequest(reader.GetString(0), reader.GetString(1), ToDateTimeOffset(reader.GetDateTime(2)).ToString("O"), reader.IsDBNull(3) ? null : reader.GetString(3));
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new DiarySyncResponse(true, savedStartDate.ToString("yyyy-MM-dd"), savedEntries, savedName);
    }

    public async Task<CalendarSyncResponse> SynchronizeAsync(
        string profileId,
        string deviceId,
        int initialRemainingDays,
        IReadOnlyList<ValidatedCheckIn> pendingCheckIns,
        IReadOnlyList<ValidatedSecretUnlock> pendingSecretUnlocks,
        ValidatedWelcomeDialogue? welcomeDialogue,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        await EnsureProfileAsync(connection, transaction, profileId, initialRemainingDays, cancellationToken);

        var acknowledged = new List<string>(pendingCheckIns.Count);
        var appliedCount = 0;
        var acknowledgedSecrets = new List<string>(pendingSecretUnlocks.Count);
        var appliedSecretCount = 0;

        foreach (var checkIn in pendingCheckIns.OrderBy(item => item.CreatedAtUtc))
        {
            const string insertSql = """
                INSERT INTO calendar_check_ins (
                    event_id,
                    profile_id,
                    device_id,
                    local_date,
                    client_created_at)
                VALUES (
                    @eventId,
                    @profileId,
                    @deviceId,
                    @localDate,
                    @createdAtUtc)
                ON CONFLICT DO NOTHING
                RETURNING event_id;
                """;

            await using var insertCommand = new NpgsqlCommand(insertSql, connection, transaction);
            insertCommand.Parameters.AddWithValue("eventId", checkIn.EventId);
            insertCommand.Parameters.AddWithValue("profileId", profileId);
            insertCommand.Parameters.AddWithValue("deviceId", deviceId);
            insertCommand.Parameters.AddWithValue("localDate", checkIn.LocalDate);
            insertCommand.Parameters.AddWithValue("createdAtUtc", checkIn.CreatedAtUtc);

            var inserted = await insertCommand.ExecuteScalarAsync(cancellationToken) is not null;
            if (inserted)
            {
                appliedCount++;
            }

            // A duplicate event or a second event for the same local day is fully processed too.
            acknowledged.Add(checkIn.OriginalEventId);
        }

        foreach (var secretUnlock in pendingSecretUnlocks.OrderBy(item => item.CreatedAtUtc))
        {
            const string insertEventSql = """
                INSERT INTO calendar_secret_unlocks (
                    event_id,
                    profile_id,
                    device_id,
                    secret_id,
                    client_created_at)
                VALUES (
                    @eventId,
                    @profileId,
                    @deviceId,
                    @secretId,
                    @createdAtUtc)
                ON CONFLICT DO NOTHING
                RETURNING event_id;
                """;

            await using var insertEventCommand = new NpgsqlCommand(insertEventSql, connection, transaction);
            insertEventCommand.Parameters.AddWithValue("eventId", secretUnlock.EventId);
            insertEventCommand.Parameters.AddWithValue("profileId", profileId);
            insertEventCommand.Parameters.AddWithValue("deviceId", deviceId);
            insertEventCommand.Parameters.AddWithValue("secretId", secretUnlock.SecretId);
            insertEventCommand.Parameters.AddWithValue("createdAtUtc", secretUnlock.CreatedAtUtc);

            var inserted = await insertEventCommand.ExecuteScalarAsync(cancellationToken) is not null;
            if (inserted)
            {
                const string unlockSql = """
                    INSERT INTO calendar_secrets (
                        profile_id,
                        secret_id,
                        is_unlocked,
                        unlocked_at)
                    VALUES (
                        @profileId,
                        @secretId,
                        true,
                        @unlockedAtUtc)
                    ON CONFLICT (profile_id, secret_id) DO UPDATE
                    SET is_unlocked = true,
                        unlocked_at = COALESCE(calendar_secrets.unlocked_at, EXCLUDED.unlocked_at),
                        updated_at = now();
                    """;

                await using var unlockCommand = new NpgsqlCommand(unlockSql, connection, transaction);
                unlockCommand.Parameters.AddWithValue("profileId", profileId);
                unlockCommand.Parameters.AddWithValue("secretId", secretUnlock.SecretId);
                unlockCommand.Parameters.AddWithValue("unlockedAtUtc", secretUnlock.CreatedAtUtc);
                await unlockCommand.ExecuteNonQueryAsync(cancellationToken);
                appliedSecretCount++;
            }

            acknowledgedSecrets.Add(secretUnlock.OriginalEventId);
        }

        if (appliedCount > 0)
        {
            const string updateSql = """
                UPDATE calendar_state
                SET remaining_days = GREATEST(0, remaining_days - @appliedCount),
                    revision = revision + @appliedCount,
                    last_check_in_local_date = (
                        SELECT MAX(local_date)
                        FROM calendar_check_ins
                        WHERE profile_id = @profileId),
                    updated_at = now()
                WHERE profile_id = @profileId;
                """;

            await using var updateCommand = new NpgsqlCommand(updateSql, connection, transaction);
            updateCommand.Parameters.AddWithValue("appliedCount", appliedCount);
            updateCommand.Parameters.AddWithValue("profileId", profileId);
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (appliedSecretCount > 0)
        {
            const string updateRevisionSql = """
                UPDATE calendar_state
                SET revision = revision + @appliedSecretCount,
                    updated_at = now()
                WHERE profile_id = @profileId;
                """;

            await using var updateRevisionCommand = new NpgsqlCommand(updateRevisionSql, connection, transaction);
            updateRevisionCommand.Parameters.AddWithValue("appliedSecretCount", appliedSecretCount);
            updateRevisionCommand.Parameters.AddWithValue("profileId", profileId);
            await updateRevisionCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (welcomeDialogue is not null)
        {
            const string dialogueSql = """
                INSERT INTO welcome_dialogue_progress (profile_id, outcome, completed_at)
                VALUES (@profileId, @outcome, @completedAt)
                ON CONFLICT (profile_id) DO UPDATE
                SET outcome = EXCLUDED.outcome, completed_at = EXCLUDED.completed_at
                WHERE (EXCLUDED.completed_at, EXCLUDED.outcome) <
                      (welcome_dialogue_progress.completed_at, welcome_dialogue_progress.outcome);
                """;
            await using var command = new NpgsqlCommand(dialogueSql, connection, transaction);
            command.Parameters.AddWithValue("profileId", profileId);
            command.Parameters.AddWithValue("outcome", welcomeDialogue.Outcome);
            command.Parameters.AddWithValue("completedAt", welcomeDialogue.CompletedAtUtc.ToUniversalTime());
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        var state = await ReadStateForUpdateAsync(connection, transaction, profileId, cancellationToken);
        var secrets = await ReadSecretsAsync(connection, transaction, profileId, cancellationToken);
        var savedWelcomeDialogue = await ReadWelcomeDialogueAsync(connection, transaction, profileId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToSyncResponse(state, acknowledged, secrets, acknowledgedSecrets) with { WelcomeDialogue = savedWelcomeDialogue };
    }

    public async Task<WelcomeDialogueProgress?> GetWelcomeDialogueAsync(string profileId, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await ReadWelcomeDialogueAsync(connection, null, profileId, cancellationToken);
    }

    private static async Task<WelcomeDialogueProgress?> ReadWelcomeDialogueAsync(NpgsqlConnection connection,
        NpgsqlTransaction? transaction, string profileId, CancellationToken cancellationToken)
    {
        const string sql = "SELECT outcome, completed_at FROM welcome_dialogue_progress WHERE profile_id = @profileId;";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("profileId", profileId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new WelcomeDialogueProgress(reader.GetString(0), ToDateTimeOffset(reader.GetDateTime(1)).ToString("O"))
            : null;
    }

    public async Task<CalendarState> GetOrCreateStateAsync(
        string profileId,
        int initialRemainingDays,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await EnsureProfileAsync(connection, transaction, profileId, initialRemainingDays, cancellationToken);
        var state = await ReadStateAsync(connection, transaction, profileId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return state;
    }

    public async Task<IReadOnlyList<SecretProgress>> GetSecretsAsync(
        string profileId,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var secrets = await ReadSecretsAsync(connection, transaction, profileId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return secrets;
    }

    public async Task<CalendarState> SetRemainingDaysAsync(
        string profileId,
        int remainingDays,
        string? note,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        await EnsureProfileAsync(connection, transaction, profileId, remainingDays, cancellationToken);
        var previousState = await ReadStateForUpdateAsync(connection, transaction, profileId, cancellationToken);

        const string updateSql = """
            UPDATE calendar_state
            SET remaining_days = @remainingDays,
                revision = revision + 1,
                updated_at = now()
            WHERE profile_id = @profileId;
            """;
        await using (var updateCommand = new NpgsqlCommand(updateSql, connection, transaction))
        {
            updateCommand.Parameters.AddWithValue("remainingDays", remainingDays);
            updateCommand.Parameters.AddWithValue("profileId", profileId);
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        const string auditSql = """
            INSERT INTO calendar_admin_changes (
                profile_id,
                previous_remaining_days,
                new_remaining_days,
                note)
            VALUES (@profileId, @previousRemainingDays, @newRemainingDays, @note);
            """;
        await using (var auditCommand = new NpgsqlCommand(auditSql, connection, transaction))
        {
            auditCommand.Parameters.AddWithValue("profileId", profileId);
            auditCommand.Parameters.AddWithValue("previousRemainingDays", previousState.RemainingDays);
            auditCommand.Parameters.AddWithValue("newRemainingDays", remainingDays);
            auditCommand.Parameters.AddWithValue("note", (object?)note ?? DBNull.Value);
            await auditCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var updatedState = await ReadStateForUpdateAsync(connection, transaction, profileId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return updatedState;
    }

    public async Task<SecretProgress> SetSecretStateAsync(
        string profileId,
        string secretId,
        bool isUnlocked,
        string? note,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        await EnsureProfileAsync(connection, transaction, profileId, 240, cancellationToken);

        const string previousSql = """
            SELECT is_unlocked
            FROM calendar_secrets
            WHERE profile_id = @profileId AND secret_id = @secretId
            FOR UPDATE;
            """;
        bool? previousValue;
        await using (var previousCommand = new NpgsqlCommand(previousSql, connection, transaction))
        {
            previousCommand.Parameters.AddWithValue("profileId", profileId);
            previousCommand.Parameters.AddWithValue("secretId", secretId);
            var value = await previousCommand.ExecuteScalarAsync(cancellationToken);
            previousValue = value is null ? null : (bool)value;
        }

        const string upsertSql = """
            INSERT INTO calendar_secrets (
                profile_id,
                secret_id,
                is_unlocked,
                unlocked_at)
            VALUES (
                @profileId,
                @secretId,
                @isUnlocked,
                CASE WHEN @isUnlocked THEN now() ELSE NULL END)
            ON CONFLICT (profile_id, secret_id) DO UPDATE
            SET is_unlocked = EXCLUDED.is_unlocked,
                unlocked_at = CASE
                    WHEN EXCLUDED.is_unlocked THEN COALESCE(calendar_secrets.unlocked_at, now())
                    ELSE NULL
                END,
                updated_at = now();
            """;
        await using (var upsertCommand = new NpgsqlCommand(upsertSql, connection, transaction))
        {
            upsertCommand.Parameters.AddWithValue("profileId", profileId);
            upsertCommand.Parameters.AddWithValue("secretId", secretId);
            upsertCommand.Parameters.AddWithValue("isUnlocked", isUnlocked);
            await upsertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        const string auditSql = """
            INSERT INTO calendar_admin_secret_changes (
                profile_id,
                secret_id,
                previous_is_unlocked,
                new_is_unlocked,
                note)
            VALUES (
                @profileId,
                @secretId,
                @previousIsUnlocked,
                @newIsUnlocked,
                @note);
            """;
        await using (var auditCommand = new NpgsqlCommand(auditSql, connection, transaction))
        {
            auditCommand.Parameters.AddWithValue("profileId", profileId);
            auditCommand.Parameters.AddWithValue("secretId", secretId);
            auditCommand.Parameters.AddWithValue("previousIsUnlocked", (object?)previousValue ?? DBNull.Value);
            auditCommand.Parameters.AddWithValue("newIsUnlocked", isUnlocked);
            auditCommand.Parameters.AddWithValue("note", (object?)note ?? DBNull.Value);
            await auditCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        const string revisionSql = """
            UPDATE calendar_state
            SET revision = revision + 1,
                updated_at = now()
            WHERE profile_id = @profileId;
            """;
        await using (var revisionCommand = new NpgsqlCommand(revisionSql, connection, transaction))
        {
            revisionCommand.Parameters.AddWithValue("profileId", profileId);
            await revisionCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var secrets = await ReadSecretsAsync(connection, transaction, profileId, cancellationToken);
        var updatedSecret = secrets.Single(item =>
            string.Equals(item.SecretId, secretId, StringComparison.OrdinalIgnoreCase));
        await transaction.CommitAsync(cancellationToken);
        return updatedSecret;
    }

    public async Task<DateTimeOffset> GetDatabaseTimeAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("SELECT now();");
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value switch
        {
            DateTimeOffset dateTimeOffset => dateTimeOffset,
            DateTime dateTime => new DateTimeOffset(
                dateTime.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
                    : dateTime.ToUniversalTime()),
            _ => DateTimeOffset.UtcNow
        };
    }

    public async Task<DeviceAccessState> CheckDeviceAccessAsync(
        string deviceId,
        string requestedProfileId,
        string? platform,
        string? appVersion,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO device_registry (
                device_id,
                requested_profile_id,
                platform,
                app_version)
            VALUES (
                @deviceId,
                @requestedProfileId,
                @platform,
                @appVersion)
            ON CONFLICT (device_id) DO UPDATE
            SET requested_profile_id = EXCLUDED.requested_profile_id,
                platform = EXCLUDED.platform,
                app_version = EXCLUDED.app_version,
                last_seen_at = now(),
                updated_at = now()
            RETURNING
                device_id,
                requested_profile_id,
                assigned_profile_id,
                is_enabled,
                first_seen_at,
                last_seen_at;
            """;

        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("deviceId", deviceId);
        command.Parameters.AddWithValue("requestedProfileId", requestedProfileId);
        command.Parameters.AddWithValue("platform", (object?)platform ?? DBNull.Value);
        command.Parameters.AddWithValue("appVersion", (object?)appVersion ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return ReadDeviceAccessState(reader);
    }

    public async Task<bool> IsDeviceAuthorizedForProfileAsync(
        string deviceId,
        string profileId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM device_registry
                WHERE device_id = @deviceId
                  AND assigned_profile_id = @profileId
                  AND is_enabled = true);
            """;

        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("deviceId", deviceId);
        command.Parameters.AddWithValue("profileId", profileId);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    public async Task<DeviceAccessState> SetDeviceAccessAsync(
        string deviceId,
        string profileId,
        bool isEnabled,
        string? note,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        string? previousProfileId = null;
        bool? previousIsEnabled = null;
        const string previousSql = """
            SELECT assigned_profile_id, is_enabled
            FROM device_registry
            WHERE device_id = @deviceId
            FOR UPDATE;
            """;
        await using (var previousCommand = new NpgsqlCommand(previousSql, connection, transaction))
        {
            previousCommand.Parameters.AddWithValue("deviceId", deviceId);
            await using var reader = await previousCommand.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                previousProfileId = reader.IsDBNull(0) ? null : reader.GetString(0);
                previousIsEnabled = reader.GetBoolean(1);
            }
        }

        const string upsertSql = """
            INSERT INTO device_registry (
                device_id,
                requested_profile_id,
                assigned_profile_id,
                is_enabled)
            VALUES (
                @deviceId,
                @profileId,
                @profileId,
                @isEnabled)
            ON CONFLICT (device_id) DO UPDATE
            SET assigned_profile_id = EXCLUDED.assigned_profile_id,
                is_enabled = EXCLUDED.is_enabled,
                updated_at = now();
            """;
        await using (var upsertCommand = new NpgsqlCommand(upsertSql, connection, transaction))
        {
            upsertCommand.Parameters.AddWithValue("deviceId", deviceId);
            upsertCommand.Parameters.AddWithValue("profileId", profileId);
            upsertCommand.Parameters.AddWithValue("isEnabled", isEnabled);
            await upsertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        const string auditSql = """
            INSERT INTO device_admin_changes (
                device_id,
                previous_profile_id,
                new_profile_id,
                previous_is_enabled,
                new_is_enabled,
                note)
            VALUES (
                @deviceId,
                @previousProfileId,
                @newProfileId,
                @previousIsEnabled,
                @newIsEnabled,
                @note);
            """;
        await using (var auditCommand = new NpgsqlCommand(auditSql, connection, transaction))
        {
            auditCommand.Parameters.AddWithValue("deviceId", deviceId);
            auditCommand.Parameters.AddWithValue("previousProfileId", (object?)previousProfileId ?? DBNull.Value);
            auditCommand.Parameters.AddWithValue("newProfileId", profileId);
            auditCommand.Parameters.AddWithValue("previousIsEnabled", (object?)previousIsEnabled ?? DBNull.Value);
            auditCommand.Parameters.AddWithValue("newIsEnabled", isEnabled);
            auditCommand.Parameters.AddWithValue("note", (object?)note ?? DBNull.Value);
            await auditCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        const string readSql = """
            SELECT
                device_id,
                requested_profile_id,
                assigned_profile_id,
                is_enabled,
                first_seen_at,
                last_seen_at
            FROM device_registry
            WHERE device_id = @deviceId;
            """;
        DeviceAccessState result;
        await using (var readCommand = new NpgsqlCommand(readSql, connection, transaction))
        {
            readCommand.Parameters.AddWithValue("deviceId", deviceId);
            await using var reader = await readCommand.ExecuteReaderAsync(cancellationToken);
            await reader.ReadAsync(cancellationToken);
            result = ReadDeviceAccessState(reader);
        }

        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private static async Task EnsureProfileAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string profileId,
        int initialRemainingDays,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO calendar_state (profile_id, remaining_days)
            VALUES (@profileId, @initialRemainingDays)
            ON CONFLICT (profile_id) DO NOTHING;
            """;
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("profileId", profileId);
        command.Parameters.AddWithValue("initialRemainingDays", initialRemainingDays);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<CalendarState> ReadStateAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string profileId,
        CancellationToken cancellationToken)
    {
        return await ReadStateInternalAsync(connection, transaction, profileId, false, cancellationToken);
    }

    private static async Task<CalendarState> ReadStateForUpdateAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string profileId,
        CancellationToken cancellationToken)
    {
        return await ReadStateInternalAsync(connection, transaction, profileId, true, cancellationToken);
    }

    private static async Task<CalendarState> ReadStateInternalAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string profileId,
        bool forUpdate,
        CancellationToken cancellationToken)
    {
        var sql = """
            SELECT profile_id, remaining_days, revision, last_check_in_local_date, updated_at,
                (SELECT count(*) FROM calendar_check_ins WHERE profile_id = @profileId)
            FROM calendar_state
            WHERE profile_id = @profileId
            """ + (forUpdate ? " FOR UPDATE;" : ";");

        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("profileId", profileId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Calendar profile was not created.");
        }

        return new CalendarState(
            reader.GetString(0),
            reader.GetInt32(1),
            reader.GetInt64(2),
            reader.IsDBNull(3) ? null : reader.GetFieldValue<DateOnly>(3),
            ToDateTimeOffset(reader.GetDateTime(4)),
            checked((int)reader.GetInt64(5)));
    }

    private static async Task<IReadOnlyList<SecretProgress>> ReadSecretsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string profileId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT secret_id, is_unlocked, unlocked_at
            FROM calendar_secrets
            WHERE profile_id = @profileId
            ORDER BY secret_id;
            """;

        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("profileId", profileId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var secrets = new List<SecretProgress>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var unlockedAtUtc = reader.IsDBNull(2)
                ? string.Empty
                : ToDateTimeOffset(reader.GetDateTime(2)).ToString("O");
            secrets.Add(new SecretProgress(
                reader.GetString(0),
                reader.GetBoolean(1),
                unlockedAtUtc));
        }

        return secrets;
    }

    private static CalendarSyncResponse ToSyncResponse(
        CalendarState state,
        IReadOnlyCollection<string> acknowledgedEventIds,
        IReadOnlyCollection<SecretProgress> secrets,
        IReadOnlyCollection<string> acknowledgedSecretEventIds)
    {
        return new CalendarSyncResponse(
            true,
            state.ProfileId,
            state.RemainingDays,
            state.Revision,
            state.LastCheckInLocalDate?.ToString("yyyy-MM-dd") ?? string.Empty,
            DateTimeOffset.UtcNow.ToString("O"),
            acknowledgedEventIds,
            secrets,
            acknowledgedSecretEventIds,
            CheckInCount: state.CheckInCount);
    }

    private static DateTimeOffset ToDateTimeOffset(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value.ToUniversalTime();
        return new DateTimeOffset(utc);
    }

    private static DeviceAccessState ReadDeviceAccessState(NpgsqlDataReader reader)
    {
        return new DeviceAccessState(
            reader.GetString(0),
            reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.GetBoolean(3),
            ToDateTimeOffset(reader.GetDateTime(4)),
            ToDateTimeOffset(reader.GetDateTime(5)));
    }
}
