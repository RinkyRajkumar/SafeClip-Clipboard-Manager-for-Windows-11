using System.Data;
using Microsoft.Data.Sqlite;
using SafeClip.Models;

namespace SafeClip.Data;

public sealed class SqliteClipRepository : IClipRepository
{
    private readonly string _databasePath;
    private readonly string _connectionString;

    public SqliteClipRepository(string databasePath)
    {
        _databasePath = databasePath;
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = false,
            ForeignKeys = true
        }.ToString();
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await CreateSchemaAsync(cancellationToken);
        }
        catch (SqliteException)
        {
            RecoverCorruptedDatabase();
            await CreateSchemaAsync(cancellationToken);
        }
    }

    public async Task<ClipItem> AddOrTouchAsync(
        ClipItem clip,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using var find = connection.CreateCommand();
        find.Transaction = (SqliteTransaction)transaction;
        find.CommandText = "SELECT id FROM clips WHERE hash = $hash LIMIT 1;";
        find.Parameters.AddWithValue("$hash", clip.Hash);
        var existing = await find.ExecuteScalarAsync(cancellationToken);

        if (existing is not null and not DBNull)
        {
            clip.Id = Convert.ToInt64(existing);
            clip.LastUsedAt = DateTime.UtcNow;

            await using var update = connection.CreateCommand();
            update.Transaction = (SqliteTransaction)transaction;
            update.CommandText =
                """
                UPDATE clips
                SET last_used_at = $last_used_at,
                    use_count = use_count + 1,
                    risk_level = $risk_level,
                    risk_reasons = $risk_reasons
                WHERE id = $id;
                """;
            update.Parameters.AddWithValue("$last_used_at", ToDbDate(clip.LastUsedAt.Value));
            update.Parameters.AddWithValue("$risk_level", (int)clip.RiskLevel);
            update.Parameters.AddWithValue("$risk_reasons", clip.RiskReasons);
            update.Parameters.AddWithValue("$id", clip.Id);
            await update.ExecuteNonQueryAsync(cancellationToken);
        }
        else
        {
            await using var insert = connection.CreateCommand();
            insert.Transaction = (SqliteTransaction)transaction;
            insert.CommandText =
                """
                INSERT INTO clips (
                    content_type, text_content, html_content, file_paths, image_path,
                    source_app, title, hash, risk_level, risk_reasons, is_pinned,
                    is_favorite, created_at, last_used_at, use_count
                )
                VALUES (
                    $content_type, $text_content, $html_content, $file_paths, $image_path,
                    $source_app, $title, $hash, $risk_level, $risk_reasons, $is_pinned,
                    $is_favorite, $created_at, $last_used_at, $use_count
                );
                SELECT last_insert_rowid();
                """;
            AddClipParameters(insert, clip);
            clip.Id = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
        return clip;
    }

    public async Task<IReadOnlyList<ClipItem>> GetClipsAsync(
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT id, content_type, text_content, html_content, file_paths, image_path,
                   source_app, title, hash, risk_level, risk_reasons, is_pinned,
                   is_favorite, created_at, last_used_at, use_count
            FROM clips
            WHERE ($search = '' OR text_content LIKE $search_like ESCAPE '\')
            ORDER BY is_pinned DESC, COALESCE(last_used_at, created_at) DESC
            LIMIT 5000;
            """;

        var normalizedSearch = search?.Trim() ?? string.Empty;
        command.Parameters.AddWithValue("$search", normalizedSearch);
        command.Parameters.AddWithValue(
            "$search_like",
            $"%{normalizedSearch.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%");

        var clips = new List<ClipItem>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            clips.Add(ReadClip(reader));
        }

        return clips;
    }

    public Task MarkUsedAsync(long id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            """
            UPDATE clips
            SET last_used_at = $now, use_count = use_count + 1
            WHERE id = $id;
            """,
            command =>
            {
                command.Parameters.AddWithValue("$now", ToDbDate(DateTime.UtcNow));
                command.Parameters.AddWithValue("$id", id);
            },
            cancellationToken);

    public Task SetPinnedAsync(long id, bool isPinned, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            "UPDATE clips SET is_pinned = $is_pinned WHERE id = $id;",
            command =>
            {
                command.Parameters.AddWithValue("$is_pinned", isPinned ? 1 : 0);
                command.Parameters.AddWithValue("$id", id);
            },
            cancellationToken);

    public Task DeleteAsync(long id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            "DELETE FROM clips WHERE id = $id;",
            command => command.Parameters.AddWithValue("$id", id),
            cancellationToken);

    public Task ClearUnpinnedAsync(CancellationToken cancellationToken = default) =>
        ExecuteAsync("DELETE FROM clips WHERE is_pinned = 0;", null, cancellationToken);

    public Task ClearAllAsync(CancellationToken cancellationToken = default) =>
        ExecuteAsync("DELETE FROM clips;", null, cancellationToken);

    public Task PruneAsync(int maxHistoryItems, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            """
            DELETE FROM clips
            WHERE is_pinned = 0
              AND id NOT IN (
                  SELECT id
                  FROM clips
                  WHERE is_pinned = 0
                  ORDER BY COALESCE(last_used_at, created_at) DESC
                  LIMIT $limit
              );
            """,
            command => command.Parameters.AddWithValue("$limit", Math.Clamp(maxHistoryItems, 10, 10000)),
            cancellationToken);

    public Task DeleteOlderThanAsync(int days, CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            """
            DELETE FROM clips
            WHERE is_pinned = 0 AND created_at < $cutoff;
            """,
            command => command.Parameters.AddWithValue(
                "$cutoff",
                ToDbDate(DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, 3650)))),
            cancellationToken);

    public async Task<string?> GetSettingAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM settings WHERE key = $key;";
        command.Parameters.AddWithValue("$key", key);
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    public Task SaveSettingAsync(
        string key,
        string value,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            """
            INSERT INTO settings (key, value)
            VALUES ($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """,
            command =>
            {
                command.Parameters.AddWithValue("$key", key);
                command.Parameters.AddWithValue("$value", value);
            },
            cancellationToken);

    public async Task<IReadOnlySet<string>> GetIgnoredPatternsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT pattern FROM ignored_patterns;";

        var patterns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            patterns.Add(reader.GetString(0));
        }

        return patterns;
    }

    public Task AddIgnoredPatternAsync(
        string patternId,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            """
            INSERT OR IGNORE INTO ignored_patterns (pattern, created_at)
            VALUES ($pattern, $created_at);
            """,
            command =>
            {
                command.Parameters.AddWithValue("$pattern", patternId);
                command.Parameters.AddWithValue("$created_at", ToDbDate(DateTime.UtcNow));
            },
            cancellationToken);

    private async Task CreateSchemaAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;

            CREATE TABLE IF NOT EXISTS clips (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                content_type INTEGER NOT NULL,
                text_content TEXT NOT NULL,
                html_content TEXT NULL,
                file_paths TEXT NULL,
                image_path TEXT NULL,
                source_app TEXT NULL,
                title TEXT NULL,
                hash TEXT NOT NULL UNIQUE,
                risk_level INTEGER NOT NULL DEFAULT 0,
                risk_reasons TEXT NOT NULL DEFAULT '[]',
                is_pinned INTEGER NOT NULL DEFAULT 0,
                is_favorite INTEGER NOT NULL DEFAULT 0,
                created_at TEXT NOT NULL,
                last_used_at TEXT NULL,
                use_count INTEGER NOT NULL DEFAULT 1
            );

            CREATE TABLE IF NOT EXISTS settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS ignored_patterns (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                pattern TEXT NOT NULL UNIQUE,
                created_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_clips_created_at ON clips(created_at DESC);
            CREATE INDEX IF NOT EXISTS ix_clips_risk_level ON clips(risk_level);
            CREATE INDEX IF NOT EXISTS ix_clips_is_pinned ON clips(is_pinned);
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task ExecuteAsync(
        string sql,
        Action<SqliteCommand>? configure,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        configure?.Invoke(command);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static void AddClipParameters(SqliteCommand command, ClipItem clip)
    {
        command.Parameters.AddWithValue("$content_type", (int)clip.ContentType);
        command.Parameters.AddWithValue("$text_content", clip.TextContent);
        command.Parameters.AddWithValue("$html_content", DbValue(clip.HtmlContent));
        command.Parameters.AddWithValue("$file_paths", DbValue(clip.FilePaths));
        command.Parameters.AddWithValue("$image_path", DbValue(clip.ImagePath));
        command.Parameters.AddWithValue("$source_app", DbValue(clip.SourceApp));
        command.Parameters.AddWithValue("$title", DbValue(clip.Title));
        command.Parameters.AddWithValue("$hash", clip.Hash);
        command.Parameters.AddWithValue("$risk_level", (int)clip.RiskLevel);
        command.Parameters.AddWithValue("$risk_reasons", clip.RiskReasons);
        command.Parameters.AddWithValue("$is_pinned", clip.IsPinned ? 1 : 0);
        command.Parameters.AddWithValue("$is_favorite", clip.IsFavorite ? 1 : 0);
        command.Parameters.AddWithValue("$created_at", ToDbDate(clip.CreatedAt));
        command.Parameters.AddWithValue(
            "$last_used_at",
            clip.LastUsedAt.HasValue ? ToDbDate(clip.LastUsedAt.Value) : DBNull.Value);
        command.Parameters.AddWithValue("$use_count", clip.UseCount);
    }

    private static ClipItem ReadClip(SqliteDataReader reader) =>
        new()
        {
            Id = reader.GetInt64(0),
            ContentType = (ContentType)reader.GetInt32(1),
            TextContent = reader.GetString(2),
            HtmlContent = NullableString(reader, 3),
            FilePaths = NullableString(reader, 4),
            ImagePath = NullableString(reader, 5),
            SourceApp = NullableString(reader, 6),
            Title = NullableString(reader, 7),
            Hash = reader.GetString(8),
            RiskLevel = (RiskLevel)reader.GetInt32(9),
            RiskReasons = reader.GetString(10),
            IsPinned = reader.GetInt32(11) != 0,
            IsFavorite = reader.GetInt32(12) != 0,
            CreatedAt = FromDbDate(reader.GetString(13)),
            LastUsedAt = reader.IsDBNull(14) ? null : FromDbDate(reader.GetString(14)),
            UseCount = reader.GetInt32(15)
        };

    private static object DbValue(string? value) =>
        string.IsNullOrEmpty(value) ? DBNull.Value : value;

    private static string? NullableString(IDataRecord reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static string ToDbDate(DateTime date) =>
        date.ToUniversalTime().ToString("O");

    private static DateTime FromDbDate(string date) =>
        DateTime.Parse(date, null, System.Globalization.DateTimeStyles.RoundtripKind);

    private void RecoverCorruptedDatabase()
    {
        if (!File.Exists(_databasePath))
        {
            return;
        }

        var backupPath = string.Concat(
            _databasePath,
            ".corrupt-",
            DateTime.UtcNow.ToString("yyyyMMddHHmmss"));
        File.Move(_databasePath, backupPath, overwrite: false);

        foreach (var suffix in new[] { "-wal", "-shm" })
        {
            var sidecar = _databasePath + suffix;
            if (File.Exists(sidecar))
            {
                File.Move(sidecar, backupPath + suffix, overwrite: false);
            }
        }
    }
}
