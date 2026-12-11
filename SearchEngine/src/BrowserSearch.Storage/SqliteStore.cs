using BrowserSearch.Core;
using Microsoft.Data.Sqlite;

namespace BrowserSearch.Storage;

/// <summary>SQLite storage for documents, the inverted index, the crawl queue and history.</summary>
public sealed class SqliteStore
{
    private readonly string _dbPath;

    public SqliteStore(string dbPath)
    {
        _dbPath = Path.GetFullPath(dbPath);
        var directory = Path.GetDirectoryName(_dbPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
    }

    /// <summary>Default: %LOCALAPPDATA%\BrowserSearch\search.db, overridable with BROWSERSEARCH_DB.</summary>
    public static string DefaultDbPath()
    {
        var overridePath = Environment.GetEnvironmentVariable("BROWSERSEARCH_DB");
        if (!string.IsNullOrWhiteSpace(overridePath))
            return Path.GetFullPath(overridePath);

        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BrowserSearch");
        return Path.Combine(folder, "search.db");
    }

    public string DatabasePath => _dbPath;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = Schema;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _dbPath,
            Pooling = true
        }.ToString());

        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText =
            "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000; PRAGMA synchronous=NORMAL;";
        await command.ExecuteNonQueryAsync(cancellationToken);
        return connection;
    }

    // ---------- queue ----------

    public async Task EnqueueAsync(string url, int depth = 0, int priority = 0, CancellationToken cancellationToken = default)
    {
        var canonical = UrlTools.Canonicalize(url);
        if (canonical is null)
            return;

        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO crawl_queue(url, host, depth, state, priority, attempts, run_after, created_at)
            VALUES($url, $host, $depth, 'pending', $priority, 0, $now, $now)
            ON CONFLICT(url) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$url", canonical);
        command.Parameters.AddWithValue("$host", UrlTools.HostOf(canonical));
        command.Parameters.AddWithValue("$depth", depth);
        command.Parameters.AddWithValue("$priority", priority);
        command.Parameters.AddWithValue("$now", Now());
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<CrawlJob?> DequeueAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE crawl_queue
            SET state = 'running', attempts = attempts + 1
            WHERE id = (
                SELECT id FROM crawl_queue
                WHERE state = 'pending' AND run_after <= $now
                ORDER BY priority DESC, id ASC
                LIMIT 1)
            RETURNING id, url, host, depth, attempts;
            """;
        command.Parameters.AddWithValue("$now", Now());

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new CrawlJob(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetInt32(3),
            reader.GetInt32(4));
    }

    public async Task CompleteJobAsync(long jobId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE crawl_queue SET state = 'done', last_error = NULL WHERE id = $id;";
        command.Parameters.AddWithValue("$id", jobId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task SkipJobAsync(long jobId, string reason, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE crawl_queue SET state = 'skipped', last_error = $reason WHERE id = $id;";
        command.Parameters.AddWithValue("$id", jobId);
        command.Parameters.AddWithValue("$reason", reason);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task FailJobAsync(long jobId, string error, int maxAttempts = 3, TimeSpan? retryDelay = null, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE crawl_queue
            SET state = CASE WHEN attempts >= $max THEN 'failed' ELSE 'pending' END,
                run_after = $next,
                last_error = $error
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", jobId);
        command.Parameters.AddWithValue("$max", maxAttempts);
        command.Parameters.AddWithValue("$next", Before(DateTimeOffset.UtcNow.Add(retryDelay ?? TimeSpan.FromSeconds(10))));
        command.Parameters.AddWithValue("$error", error.Length > 500 ? error[..500] : error);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task ResetRunningJobsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE crawl_queue SET state = 'pending' WHERE state = 'running';";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> CountQueueAsync(string state, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM crawl_queue WHERE state = $state;";
        command.Parameters.AddWithValue("$state", state);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<(long Id, string Url, string Host, int Depth, string State, int Attempts, string? LastError)>> GetQueueAsync(
        string? state,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, url, host, depth, state, attempts, last_error
            FROM crawl_queue
            WHERE $state IS NULL OR state = $state
            ORDER BY id DESC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$state", (object?)state ?? DBNull.Value);
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 500));

        var result = new List<(long, string, string, int, string, int, string?)>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add((
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt32(3),
                reader.GetString(4),
                reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetString(6)));
        }

        return result;
    }

    public async Task ClearQueueAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM crawl_queue;";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // ---------- settings ----------

    public async Task<string?> GetSettingAsync(string key, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM settings WHERE key = $key;";
        command.Parameters.AddWithValue("$key", key);
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    public async Task SetSettingAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO settings(key, value) VALUES($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // ---------- sites ----------

    public async Task AddSiteAsync(SiteRecord site, CancellationToken cancellationToken = default)
    {
        var host = site.Host.Trim().ToLowerInvariant();
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO sites(host, enabled, max_depth, max_pages, crawl_delay_ms)
            VALUES($host, $enabled, $depth, $pages, $delay)
            ON CONFLICT(host) DO UPDATE SET
                enabled = excluded.enabled,
                max_depth = excluded.max_depth,
                max_pages = excluded.max_pages,
                crawl_delay_ms = excluded.crawl_delay_ms;
            """;
        command.Parameters.AddWithValue("$host", host);
        command.Parameters.AddWithValue("$enabled", site.Enabled ? 1 : 0);
        command.Parameters.AddWithValue("$depth", site.MaxDepth);
        command.Parameters.AddWithValue("$pages", site.MaxPages);
        command.Parameters.AddWithValue("$delay", site.CrawlDelayMs);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SiteRecord>> ListSitesAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT host, enabled, max_depth, max_pages, crawl_delay_ms FROM sites ORDER BY host;";
        var result = new List<SiteRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new SiteRecord(
                reader.GetString(0),
                reader.GetInt32(1) != 0,
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetInt32(4)));
        }
        return result;
    }

    public async Task<bool> RemoveSiteAsync(string host, bool deleteDocuments, CancellationToken cancellationToken = default)
    {
        var normalized = host.Trim().ToLowerInvariant();
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = (SqliteTransaction)transaction;
            command.CommandText = "DELETE FROM sites WHERE host = $host;";
            command.Parameters.AddWithValue("$host", normalized);
            if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
                return false;
        }

        if (deleteDocuments)
            await DeleteHostDocumentsAsync(connection, (SqliteTransaction)transaction, normalized, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static async Task DeleteHostDocumentsAsync(SqliteConnection connection, SqliteTransaction transaction, string host, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM postings WHERE doc_id IN (SELECT id FROM documents WHERE host = $host);
            DELETE FROM simhash_buckets WHERE doc_id IN (SELECT id FROM documents WHERE host = $host);
            DELETE FROM document_text WHERE doc_id IN (SELECT id FROM documents WHERE host = $host);
            DELETE FROM documents WHERE host = $host;
            UPDATE terms SET doc_count = (SELECT COUNT(*) FROM postings WHERE postings.term_id = terms.term_id);
            DELETE FROM terms WHERE doc_count = 0;
            """;
        command.Parameters.AddWithValue("$host", host);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // ---------- documents ----------

    public async Task<long> CountDocumentsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM documents WHERE is_deleted = 0;";
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
    }

    public async Task<long> CountHostDocumentsAsync(string host, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM documents WHERE host = $host AND is_deleted = 0;";
        command.Parameters.AddWithValue("$host", host.ToLowerInvariant());
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
    }

    public async Task<SaveDocumentResult> SaveDocumentAsync(
        StoredDocument document,
        string contentHash,
        ulong simHash,
        IReadOnlyDictionary<string, FieldTerm> terms,
        int titleLength,
        int urlLength,
        int descriptionLength,
        int bodyLength,
        TimeSpan nextCheck,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var url = document.Url;

        long? existingId = null;
        string? existingHash = null;
        await using (var find = connection.CreateCommand())
        {
            find.Transaction = transaction;
            find.CommandText = "SELECT id, content_hash FROM documents WHERE url = $url;";
            find.Parameters.AddWithValue("$url", url);
            await using var reader = await find.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                existingId = reader.GetInt64(0);
                existingHash = reader.GetString(1);
            }
        }

        if (existingId is not null && existingHash == contentHash)
        {
            await using var touch = connection.CreateCommand();
            touch.Transaction = transaction;
            touch.CommandText = """
                UPDATE documents
                SET fetched_at = $fetched, indexed_at = $indexed, next_check_at = $next, http_status = $status
                WHERE id = $id;
                """;
            touch.Parameters.AddWithValue("$id", existingId.Value);
            touch.Parameters.AddWithValue("$fetched", Iso(document.FetchedAt));
            touch.Parameters.AddWithValue("$indexed", Iso(now));
            touch.Parameters.AddWithValue("$next", Iso(now.Add(nextCheck)));
            touch.Parameters.AddWithValue("$status", document.HttpStatus);
            await touch.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new SaveDocumentResult(existingId.Value, false, false);
        }

        var duplicateId = await FindNearDuplicateAsync(connection, transaction, simHash, existingId, cancellationToken);
        if (duplicateId is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return new SaveDocumentResult(duplicateId.Value, false, true);
        }

        long docId;
        if (existingId is not null)
        {
            docId = existingId.Value;
            await using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE documents SET
                    title = $title, description = $desc, lang = $lang, content_hash = $hash,
                    simhash = $simhash, http_status = $status, size_bytes = $size,
                    fetched_at = $fetched, indexed_at = $indexed, next_check_at = $next, is_deleted = 0
                WHERE id = $id;
                """;
            AddDocumentParameters(update, document, contentHash, simHash);
            update.Parameters.AddWithValue("$indexed", Iso(now));
            update.Parameters.AddWithValue("$next", Iso(now.Add(nextCheck)));
            update.Parameters.AddWithValue("$id", docId);
            await update.ExecuteNonQueryAsync(cancellationToken);

            await using var cleanup = connection.CreateCommand();
            cleanup.Transaction = transaction;
            cleanup.CommandText = """
                DELETE FROM postings WHERE doc_id = $id;
                DELETE FROM simhash_buckets WHERE doc_id = $id;
                """;
            cleanup.Parameters.AddWithValue("$id", docId);
            await cleanup.ExecuteNonQueryAsync(cancellationToken);
        }
        else
        {
            await using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO documents(url, host, title, description, lang, content_hash, simhash,
                    http_status, size_bytes, fetched_at, indexed_at, next_check_at, is_deleted)
                VALUES($url, $host, $title, $desc, $lang, $hash, $simhash, $status, $size,
                    $fetched, $indexed, $next, 0);
                """;
            AddDocumentParameters(insert, document, contentHash, simHash);
            insert.Parameters.AddWithValue("$indexed", Iso(now));
            insert.Parameters.AddWithValue("$next", Iso(now.Add(nextCheck)));
            await insert.ExecuteNonQueryAsync(cancellationToken);
            await using var lastId = connection.CreateCommand();
            lastId.Transaction = transaction;
            lastId.CommandText = "SELECT last_insert_rowid();";
            docId = Convert.ToInt64(await lastId.ExecuteScalarAsync(cancellationToken));
        }

        await using (var text = connection.CreateCommand())
        {
            text.Transaction = transaction;
            text.CommandText = """
                INSERT INTO document_text(doc_id, body, body_len, title_len, url_len, desc_len)
                VALUES($id, $body, $bodyLen, $titleLen, $urlLen, $descLen)
                ON CONFLICT(doc_id) DO UPDATE SET
                    body = excluded.body, body_len = excluded.body_len,
                    title_len = excluded.title_len, url_len = excluded.url_len,
                    desc_len = excluded.desc_len;
                """;
            text.Parameters.AddWithValue("$id", docId);
            text.Parameters.AddWithValue("$body", document.Body);
            text.Parameters.AddWithValue("$bodyLen", bodyLength);
            text.Parameters.AddWithValue("$titleLen", titleLength);
            text.Parameters.AddWithValue("$urlLen", urlLength);
            text.Parameters.AddWithValue("$descLen", descriptionLength);
            await text.ExecuteNonQueryAsync(cancellationToken);
        }

        await InsertSimHashBucketsAsync(connection, transaction, docId, simHash, cancellationToken);
        await InsertPostingsAsync(connection, transaction, docId, terms, cancellationToken);
        await InsertHistoryAsync(connection, transaction, url, "indexed", document.HttpStatus, 0, null, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return new SaveDocumentResult(docId, true, false);
    }

    private static void AddDocumentParameters(SqliteCommand command, StoredDocument document, string contentHash, ulong simHash)
    {
        command.Parameters.AddWithValue("$url", document.Url);
        command.Parameters.AddWithValue("$host", document.Host);
        command.Parameters.AddWithValue("$title", document.Title);
        command.Parameters.AddWithValue("$desc", document.Description);
        command.Parameters.AddWithValue("$lang", document.Language);
        command.Parameters.AddWithValue("$hash", contentHash);
        command.Parameters.AddWithValue("$simhash", unchecked((long)simHash));
        command.Parameters.AddWithValue("$status", document.HttpStatus);
        command.Parameters.AddWithValue("$size", document.Body.Length);
        command.Parameters.AddWithValue("$fetched", Iso(document.FetchedAt));
    }

    private static async Task<long?> FindNearDuplicateAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        ulong simHash,
        long? excludeId,
        CancellationToken cancellationToken)
    {
        var buckets = new[]
        {
            (long)(simHash & 0xFFFF),
            (long)((simHash >> 16) & 0xFFFF),
            (long)((simHash >> 32) & 0xFFFF),
            (long)((simHash >> 48) & 0xFFFF)
        };

        var candidates = new List<long>();
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                SELECT doc_id FROM simhash_buckets
                WHERE bucket IN ($b0, $b1, $b2, $b3)
                GROUP BY doc_id
                LIMIT 1000;
                """;
            for (var i = 0; i < buckets.Length; i++)
                command.Parameters.AddWithValue("$b" + i, buckets[i]);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                candidates.Add(reader.GetInt64(0));
        }

        if (candidates.Count == 0)
            return null;

        await using var lookup = connection.CreateCommand();
        lookup.Transaction = transaction;
        lookup.CommandText = "SELECT id, simhash FROM documents WHERE id = $id AND is_deleted = 0;";
        var idParameter = lookup.Parameters.Add("$id", SqliteType.Integer);

        foreach (var candidate in candidates)
        {
            if (candidate == excludeId)
                continue;

            idParameter.Value = candidate;
            await using var reader = await lookup.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
                continue;

            var other = unchecked((ulong)reader.GetInt64(1));
            if (System.Numerics.BitOperations.PopCount(other ^ simHash) <= 3)
                return candidate;
        }

        return null;
    }

    private static async Task InsertSimHashBucketsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long docId,
        ulong simHash,
        CancellationToken cancellationToken)
    {
        var buckets = new[]
        {
            (long)(simHash & 0xFFFF),
            (long)((simHash >> 16) & 0xFFFF),
            (long)((simHash >> 32) & 0xFFFF),
            (long)((simHash >> 48) & 0xFFFF)
        };

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT OR IGNORE INTO simhash_buckets(doc_id, bucket) VALUES($id, $bucket);";
        var idParameter = command.Parameters.Add("$id", SqliteType.Integer);
        var bucketParameter = command.Parameters.Add("$bucket", SqliteType.Integer);

        foreach (var bucket in buckets)
        {
            idParameter.Value = docId;
            bucketParameter.Value = bucket;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task InsertPostingsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long docId,
        IReadOnlyDictionary<string, FieldTerm> terms,
        CancellationToken cancellationToken)
    {
        if (terms.Count == 0)
            return;

        var termIds = new List<long>(terms.Count);

        await using var upsert = connection.CreateCommand();
        upsert.Transaction = transaction;
        upsert.CommandText = "INSERT INTO terms(term, doc_count) VALUES($term, 0) ON CONFLICT(term) DO NOTHING;";
        upsert.Parameters.Add("$term", SqliteType.Text);

        await using var select = connection.CreateCommand();
        select.Transaction = transaction;
        select.CommandText = "SELECT term_id FROM terms WHERE term = $term;";
        select.Parameters.Add("$term", SqliteType.Text);

        await using var posting = connection.CreateCommand();
        posting.Transaction = transaction;
        posting.CommandText = """
            INSERT INTO postings(term_id, doc_id, tf_title, tf_url, tf_desc, tf_body)
            VALUES($termId, $docId, $title, $url, $desc, $body)
            ON CONFLICT(term_id, doc_id) DO UPDATE SET
                tf_title = excluded.tf_title, tf_url = excluded.tf_url,
                tf_desc = excluded.tf_desc, tf_body = excluded.tf_body;
            """;
        posting.Parameters.Add("$termId", SqliteType.Integer);
        posting.Parameters.Add("$docId", SqliteType.Integer);
        posting.Parameters.Add("$title", SqliteType.Integer);
        posting.Parameters.Add("$url", SqliteType.Integer);
        posting.Parameters.Add("$desc", SqliteType.Integer);
        posting.Parameters.Add("$body", SqliteType.Integer);

        foreach (var (term, counts) in terms)
        {
            upsert.Parameters["$term"].Value = term;
            await upsert.ExecuteNonQueryAsync(cancellationToken);

            select.Parameters["$term"].Value = term;
            var termId = Convert.ToInt64(await select.ExecuteScalarAsync(cancellationToken));
            termIds.Add(termId);

            posting.Parameters["$termId"].Value = termId;
            posting.Parameters["$docId"].Value = docId;
            posting.Parameters["$title"].Value = counts.Title;
            posting.Parameters["$url"].Value = counts.Url;
            posting.Parameters["$desc"].Value = counts.Description;
            posting.Parameters["$body"].Value = counts.Body;
            await posting.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var bump = connection.CreateCommand();
        bump.Transaction = transaction;
        bump.CommandText = "UPDATE terms SET doc_count = doc_count + 1 WHERE term_id = $termId;";
        bump.Parameters.Add("$termId", SqliteType.Integer);
        foreach (var termId in termIds)
        {
            bump.Parameters["$termId"].Value = termId;
            await bump.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    /// <summary>Postings for one term; used by ranking and by tests.</summary>
    public async Task<IReadOnlyList<(long DocumentId, FieldTerm TermFrequency, string Url)>> GetPostingsAsync(string term, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.doc_id, p.tf_title, p.tf_url, p.tf_desc, p.tf_body, d.url
            FROM postings p
            JOIN terms t ON t.term_id = p.term_id
            JOIN documents d ON d.id = p.doc_id
            WHERE t.term = $term AND d.is_deleted = 0
            ORDER BY p.doc_id;
            """;
        command.Parameters.AddWithValue("$term", term);

        var result = new List<(long, FieldTerm, string)>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add((
                reader.GetInt64(0),
                new FieldTerm(reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4)),
                reader.GetString(5)));
        }

        return result;
    }

    public async Task<long> CountTermsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM terms;";
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
    }

    // ---------- search ----------

    public async Task<IndexStatistics> GetIndexStatisticsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*),
                   COALESCE(AVG(COALESCE(t.title_len, 0)), 0),
                   COALESCE(AVG(COALESCE(t.url_len, 0)), 0),
                   COALESCE(AVG(COALESCE(t.desc_len, 0)), 0),
                   COALESCE(AVG(COALESCE(t.body_len, 0)), 0)
            FROM documents d
            LEFT JOIN document_text t ON t.doc_id = d.id
            WHERE d.is_deleted = 0;
            """;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return new IndexStatistics(0, 0, 0, 0, 0);

        return new IndexStatistics(
            reader.GetInt64(0),
            reader.GetDouble(1),
            reader.GetDouble(2),
            reader.GetDouble(3),
            reader.GetDouble(4));
    }

    /// <summary>Postings for one term, live documents only. DocumentFrequency is the count.</summary>
    public async Task<IReadOnlyList<(long DocumentId, FieldTerm TermFrequency)>> GetLivePostingsAsync(string term, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.doc_id, p.tf_title, p.tf_url, p.tf_desc, p.tf_body
            FROM postings p
            JOIN terms t ON t.term_id = p.term_id
            JOIN documents d ON d.id = p.doc_id
            WHERE t.term = $term AND d.is_deleted = 0
            ORDER BY p.doc_id;
            """;
        command.Parameters.AddWithValue("$term", term);

        var result = new List<(long, FieldTerm)>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add((
                reader.GetInt64(0),
                new FieldTerm(reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4))));
        }

        return result;
    }

    /// <summary>Document length in tokens, used for BM25 length normalization.</summary>
    public async Task<IReadOnlyDictionary<long, int>> GetDocumentLengthsAsync(IReadOnlyCollection<long> documentIds, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<long, int>();
        if (documentIds.Count == 0)
            return result;

        await using var connection = await OpenAsync(cancellationToken);
        foreach (var chunk in Chunk(documentIds))
        {
            await using var command = connection.CreateCommand();
            var names = new List<string>(chunk.Count);
            for (var i = 0; i < chunk.Count; i++)
            {
                var name = "$id" + i;
                names.Add(name);
                command.Parameters.AddWithValue(name, chunk[i]);
            }

            command.CommandText = $"""
                SELECT d.id, COALESCE(t.body_len, 0)
                FROM documents d
                LEFT JOIN document_text t ON t.doc_id = d.id
                WHERE d.id IN ({string.Join(", ", names)});
                """;

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                result[reader.GetInt64(0)] = reader.GetInt32(1);
        }

        return result;
    }

    /// <summary>Document rows for search results. Body preview is optional and short.</summary>
    public async Task<IReadOnlyList<SearchDocument>> GetSearchDocumentsAsync(
        IReadOnlyCollection<long> documentIds,
        bool includeBodyPreview = false,
        CancellationToken cancellationToken = default)
    {
        var result = new List<SearchDocument>();
        if (documentIds.Count == 0)
            return result;

        var bodyColumn = includeBodyPreview ? "COALESCE(substr(t.body, 1, 4000), '')" : "''";
        await using var connection = await OpenAsync(cancellationToken);

        foreach (var chunk in Chunk(documentIds))
        {
            await using var command = connection.CreateCommand();
            var names = new List<string>(chunk.Count);
            for (var i = 0; i < chunk.Count; i++)
            {
                var name = "$id" + i;
                names.Add(name);
                command.Parameters.AddWithValue(name, chunk[i]);
            }

            command.CommandText = $"""
                SELECT d.id, d.url, d.title, d.description, d.host, d.lang, d.indexed_at, {bodyColumn}
                FROM documents d
                LEFT JOIN document_text t ON t.doc_id = d.id
                WHERE d.id IN ({string.Join(", ", names)}) AND d.is_deleted = 0;
                """;

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                result.Add(new SearchDocument(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    DateTimeOffset.Parse(reader.GetString(6), System.Globalization.CultureInfo.InvariantCulture),
                    reader.GetString(7)));
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<TermEntry>> GetDictionaryAsync(int limit = 100_000, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT term, doc_count FROM terms WHERE doc_count > 0 ORDER BY doc_count DESC, term LIMIT $limit;";
        command.Parameters.AddWithValue("$limit", Math.Max(1, limit));

        var result = new List<TermEntry>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            result.Add(new TermEntry(reader.GetString(0), reader.GetInt32(1)));

        return result;
    }

    public async Task<IReadOnlyList<(string Host, long Documents)>> GetHostDocumentCountsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT host, COUNT(*) AS c
            FROM documents
            WHERE is_deleted = 0
            GROUP BY host
            ORDER BY c DESC, host;
            """;

        var result = new List<(string, long)>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            result.Add((reader.GetString(0), reader.GetInt64(1)));

        return result;
    }

    public async Task<string?> GetLastIndexedAtAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT MAX(indexed_at) FROM documents WHERE is_deleted = 0;";
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    private static IEnumerable<IReadOnlyList<long>> Chunk(IReadOnlyCollection<long> values, int size = 500)
    {
        var buffer = new List<long>(size);
        foreach (var value in values)
        {
            buffer.Add(value);
            if (buffer.Count < size)
                continue;
            yield return buffer;
            buffer = new List<long>(size);
        }

        if (buffer.Count > 0)
            yield return buffer;
    }

    // ---------- history ----------

    public async Task InsertHistoryAsync(string url, string @event, int httpStatus, long durationMs, string? message, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await InsertHistoryAsync(connection, null, url, @event, httpStatus, durationMs, message, cancellationToken);
    }

    private static async Task InsertHistoryAsync(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string url,
        string @event,
        int httpStatus,
        long durationMs,
        string? message,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO crawl_history(url, event, http_status, duration_ms, at, message)
            VALUES($url, $event, $status, $duration, $at, $message);
            """;
        command.Parameters.AddWithValue("$url", url);
        command.Parameters.AddWithValue("$event", @event);
        command.Parameters.AddWithValue("$status", httpStatus);
        command.Parameters.AddWithValue("$duration", durationMs);
        command.Parameters.AddWithValue("$at", Now());
        command.Parameters.AddWithValue("$message", (object?)message ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> RecentHistoryAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT at, event, http_status, url, message FROM crawl_history ORDER BY id DESC LIMIT $limit;";
        command.Parameters.AddWithValue("$limit", limit);

        var result = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var message = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);
            result.Add($"{reader.GetString(0)} {reader.GetString(1)} {reader.GetInt32(2)} {reader.GetString(3)} {message}");
        }
        return result;
    }

    private static string Now() => Iso(DateTimeOffset.UtcNow);

    private static string Iso(DateTimeOffset value) => value.ToUniversalTime().ToString("O");

    private static string Before(DateTimeOffset value) => Iso(value);

    public const string Schema = """
        CREATE TABLE IF NOT EXISTS sites(
            host TEXT PRIMARY KEY,
            enabled INTEGER NOT NULL DEFAULT 1,
            max_depth INTEGER NOT NULL DEFAULT 2,
            max_pages INTEGER NOT NULL DEFAULT 200,
            crawl_delay_ms INTEGER NOT NULL DEFAULT 1000,
            last_crawl_at TEXT NULL,
            notes TEXT NULL);

        CREATE TABLE IF NOT EXISTS documents(
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            url TEXT NOT NULL UNIQUE,
            host TEXT NOT NULL,
            title TEXT NOT NULL DEFAULT '',
            description TEXT NOT NULL DEFAULT '',
            lang TEXT NOT NULL DEFAULT 'unknown',
            content_hash TEXT NOT NULL,
            simhash INTEGER NOT NULL DEFAULT 0,
            http_status INTEGER NOT NULL DEFAULT 0,
            size_bytes INTEGER NOT NULL DEFAULT 0,
            fetched_at TEXT NOT NULL,
            indexed_at TEXT NOT NULL,
            next_check_at TEXT NOT NULL,
            is_deleted INTEGER NOT NULL DEFAULT 0);

        CREATE INDEX IF NOT EXISTS ix_documents_host ON documents(host);
        CREATE INDEX IF NOT EXISTS ix_documents_hash ON documents(content_hash);

        CREATE TABLE IF NOT EXISTS document_text(
            doc_id INTEGER PRIMARY KEY REFERENCES documents(id) ON DELETE CASCADE,
            body TEXT NOT NULL DEFAULT '',
            body_len INTEGER NOT NULL DEFAULT 0,
            title_len INTEGER NOT NULL DEFAULT 0,
            url_len INTEGER NOT NULL DEFAULT 0,
            desc_len INTEGER NOT NULL DEFAULT 0);

        CREATE TABLE IF NOT EXISTS terms(
            term_id INTEGER PRIMARY KEY AUTOINCREMENT,
            term TEXT NOT NULL UNIQUE,
            doc_count INTEGER NOT NULL DEFAULT 0);

        CREATE TABLE IF NOT EXISTS postings(
            term_id INTEGER NOT NULL REFERENCES terms(term_id) ON DELETE CASCADE,
            doc_id INTEGER NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
            tf_title INTEGER NOT NULL DEFAULT 0,
            tf_url INTEGER NOT NULL DEFAULT 0,
            tf_desc INTEGER NOT NULL DEFAULT 0,
            tf_body INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY(term_id, doc_id));

        CREATE INDEX IF NOT EXISTS ix_postings_doc ON postings(doc_id);

        CREATE TABLE IF NOT EXISTS simhash_buckets(
            doc_id INTEGER NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
            bucket INTEGER NOT NULL,
            PRIMARY KEY(doc_id, bucket));

        CREATE INDEX IF NOT EXISTS ix_simhash_bucket ON simhash_buckets(bucket);

        CREATE TABLE IF NOT EXISTS crawl_queue(
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            url TEXT NOT NULL,
            host TEXT NOT NULL,
            depth INTEGER NOT NULL DEFAULT 0,
            state TEXT NOT NULL DEFAULT 'pending',
            priority INTEGER NOT NULL DEFAULT 0,
            attempts INTEGER NOT NULL DEFAULT 0,
            last_error TEXT NULL,
            run_after TEXT NOT NULL,
            created_at TEXT NOT NULL);

        CREATE INDEX IF NOT EXISTS ix_queue_state ON crawl_queue(state, run_after);
        CREATE UNIQUE INDEX IF NOT EXISTS ix_queue_url ON crawl_queue(url);

        CREATE TABLE IF NOT EXISTS crawl_history(
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            url TEXT NOT NULL,
            event TEXT NOT NULL,
            http_status INTEGER NOT NULL DEFAULT 0,
            duration_ms INTEGER NOT NULL DEFAULT 0,
            at TEXT NOT NULL,
            message TEXT NULL);

        CREATE INDEX IF NOT EXISTS ix_history_at ON crawl_history(at);

        CREATE TABLE IF NOT EXISTS settings(
            key TEXT PRIMARY KEY,
            value TEXT NOT NULL);
        """;
}
