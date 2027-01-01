using System.Text.Json;
using IdeaForgeMCP.Server.Application.Changes;
using Npgsql;
using NpgsqlTypes;

namespace IdeaForgeMCP.Server.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL-backed preview storage. The conditional UPDATE in TryConsumeAsync
/// is the concurrency boundary that guarantees one successful consumer.
/// </summary>
public sealed class PostgresIdeaChangePreviewStore(NpgsqlDataSource dataSource) :
    IIdeaChangePreviewStore,
    IHostedService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("""
            CREATE TABLE IF NOT EXISTS idea_change_previews (
                preview_id uuid PRIMARY KEY,
                preview_hash varchar(64) NOT NULL,
                expires_at timestamptz NOT NULL,
                consumed_at timestamptz NULL,
                preview_json jsonb NOT NULL,
                CONSTRAINT ck_idea_change_previews_expiry
                    CHECK (expires_at > '-infinity'::timestamptz)
            );
            CREATE INDEX IF NOT EXISTS ix_idea_change_previews_expiry
                ON idea_change_previews (expires_at)
                WHERE consumed_at IS NULL;
            """);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task SaveAsync(
        IdeaChangePreview preview,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (preview.PreviewId == Guid.Empty ||
            string.IsNullOrWhiteSpace(preview.PreviewHash) ||
            preview.PreviewHash.Length != 64 ||
            preview.ExpiresAt <= preview.CreatedAt)
        {
            throw new ArgumentException("The preview is invalid and cannot be persisted.", nameof(preview));
        }

        var json = JsonSerializer.Serialize(preview, JsonOptions);
        await using var command = dataSource.CreateCommand("""
            INSERT INTO idea_change_previews
                (preview_id, preview_hash, expires_at, preview_json)
            VALUES
                (@preview_id, @preview_hash, @expires_at, @preview_json);
            """);

        command.Parameters.AddWithValue("preview_id", NpgsqlDbType.Uuid, preview.PreviewId);
        command.Parameters.AddWithValue("preview_hash", NpgsqlDbType.Varchar, preview.PreviewHash);
        command.Parameters.AddWithValue("expires_at", NpgsqlDbType.TimestampTz, preview.ExpiresAt);
        command.Parameters.AddWithValue("preview_json", NpgsqlDbType.Jsonb, json);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IdeaChangePreview?> GetAsync(
        Guid previewId,
        CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("""
            SELECT preview_json
            FROM idea_change_previews
            WHERE preview_id = @preview_id
              AND consumed_at IS NULL
              AND expires_at > now();
            """);
        command.Parameters.AddWithValue("preview_id", NpgsqlDbType.Uuid, previewId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var json = reader.GetString(0);
        return JsonSerializer.Deserialize<IdeaChangePreview>(json, JsonOptions)
            ?? throw new InvalidOperationException("The stored idea change preview could not be deserialised.");
    }

    public async Task<bool> TryConsumeAsync(
        Guid previewId,
        string previewHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(previewHash))
        {
            return false;
        }

        await using var command = dataSource.CreateCommand("""
            UPDATE idea_change_previews
            SET consumed_at = @now
            WHERE preview_id = @preview_id
              AND preview_hash = @preview_hash
              AND expires_at > @now
              AND consumed_at IS NULL
            RETURNING preview_id;
            """);

        command.Parameters.AddWithValue("preview_id", NpgsqlDbType.Uuid, previewId);
        command.Parameters.AddWithValue("preview_hash", NpgsqlDbType.Varchar, previewHash);
        command.Parameters.AddWithValue("now", NpgsqlDbType.TimestampTz, now);

        var consumedId = await command.ExecuteScalarAsync(cancellationToken);
        return consumedId is Guid;
    }
}
