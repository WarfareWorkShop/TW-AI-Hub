using System.Runtime.InteropServices;
using System.Text;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Zero-dependency SQLite store backed by Windows built-in winsqlite3.dll.
// Uses explicit UTF-8 marshaling for paths and text so accented characters work reliably.
public sealed class SqliteMemoryStore : ICampaignMemoryStore, IDisposable
{
    private const string DllName = "winsqlite3.dll";
    private const int SqliteOk = 0;
    private const int SqliteRow = 100;
    private const int SqliteDone = 101;
    private const int SqliteOpenReadWrite = 0x00000002;
    private const int SqliteOpenCreate = 0x00000004;
    private const int SqliteOpenFullMutex = 0x00010000;
    private static readonly IntPtr SqliteTransient = new(-1);

    private readonly Lock _gate = new();
    private readonly int _maxEntriesPerFaction;
    private IntPtr _db;
    private bool _disposed;

    public SqliteMemoryStore(string databasePath, int maxEntriesPerFaction = 64)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxEntriesPerFaction);

        DatabasePath = Path.GetFullPath(databasePath);
        _maxEntriesPerFaction = maxEntriesPerFaction;

        var dir = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var pathBytes = ToNullTerminatedUtf8(DatabasePath);
        var rc = NativeMethods.sqlite3_open_v2(
            pathBytes,
            out _db,
            SqliteOpenReadWrite | SqliteOpenCreate | SqliteOpenFullMutex,
            IntPtr.Zero);

        if (rc != SqliteOk)
        {
            var err = ReadError(_db);
            if (_db != IntPtr.Zero)
            {
                _ = NativeMethods.sqlite3_close(_db);
                _db = IntPtr.Zero;
            }

            throw new IOException($"No se pudo abrir la base de datos SQLite '{DatabasePath}' ({rc}): {err}");
        }

        InitializeSchema();
    }

    public string DatabasePath { get; }

    public static bool IsAvailable() =>
        OperatingSystem.IsWindows() &&
        File.Exists(Path.Combine(Environment.SystemDirectory, DllName));

    public void Record(FactionMemoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.CampaignId);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.FactionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Summary);

        lock (_gate)
        {
            ThrowIfDisposed();
            const string insertSql = """
                INSERT INTO faction_memories (game, campaign_id, faction_id, turn, summary, recorded_utc)
                VALUES (?, ?, ?, ?, ?, ?);
                """;
            using (var stmt = Prepare(insertSql))
            {
                BindText(stmt, 1, entry.Game.ToString());
                BindText(stmt, 2, entry.CampaignId);
                BindText(stmt, 3, entry.FactionId);
                BindInt64(stmt, 4, entry.Turn);
                BindText(stmt, 5, entry.Summary);
                BindText(stmt, 6, entry.RecordedUtc.UtcDateTime.ToString("O"));
                StepDone(stmt);
            }

            const string pruneSql = """
                DELETE FROM faction_memories
                WHERE id IN (
                    SELECT id FROM faction_memories
                    WHERE game = ? AND campaign_id = ? AND lower(faction_id) = lower(?)
                    ORDER BY turn DESC, recorded_utc DESC, id DESC
                    LIMIT -1 OFFSET ?
                );
                """;
            using (var prune = Prepare(pruneSql))
            {
                BindText(prune, 1, entry.Game.ToString());
                BindText(prune, 2, entry.CampaignId);
                BindText(prune, 3, entry.FactionId);
                BindInt64(prune, 4, _maxEntriesPerFaction);
                StepDone(prune);
            }
        }
    }

    public IReadOnlyList<FactionMemoryEntry> GetRecent(GameId game, string campaignId, string factionId, int limit = 8)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = """
                SELECT game, campaign_id, faction_id, turn, summary, recorded_utc
                FROM faction_memories
                WHERE game = ? AND campaign_id = ? AND lower(faction_id) = lower(?)
                ORDER BY turn DESC, recorded_utc DESC, id DESC
                LIMIT ?;
                """;
            var list = new List<FactionMemoryEntry>();
            using var stmt = Prepare(sql);
            BindText(stmt, 1, game.ToString());
            BindText(stmt, 2, campaignId);
            BindText(stmt, 3, factionId);
            BindInt64(stmt, 4, limit);

            while (true)
            {
                var rc = NativeMethods.sqlite3_step(stmt);
                if (rc == SqliteDone)
                {
                    break;
                }

                if (rc != SqliteRow)
                {
                    throw new IOException($"Error leyendo memorias SQLite ({rc}): {ReadError(_db)}");
                }

                var parsedGame = Enum.Parse<GameId>(GetText(stmt, 0));
                var camp = GetText(stmt, 1);
                var fac = GetText(stmt, 2);
                var turn = (int)NativeMethods.sqlite3_column_int64(stmt, 3);
                var summary = GetText(stmt, 4);
                var recorded = DateTimeOffset.Parse(GetText(stmt, 5), System.Globalization.CultureInfo.InvariantCulture);
                list.Add(new FactionMemoryEntry(camp, parsedGame, fac, turn, summary, recorded));
            }

            list.Reverse();
            return list;
        }
    }

    public void RecordAudit(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = """
                INSERT OR REPLACE INTO audit_log
                (id, timestamp_utc, game, campaign_id, faction_id, event_type, status, error_code, provider_id, model_id, input_tokens, output_tokens, summary)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?);
                """;
            using var stmt = Prepare(sql);
            BindText(stmt, 1, entry.Id);
            BindText(stmt, 2, entry.TimestampUtc.UtcDateTime.ToString("O"));
            BindText(stmt, 3, entry.Game.ToString());
            BindText(stmt, 4, entry.CampaignId);
            BindText(stmt, 5, entry.FactionId);
            BindText(stmt, 6, entry.EventType);
            BindText(stmt, 7, entry.Status);
            BindNullableText(stmt, 8, entry.ErrorCode);
            BindNullableText(stmt, 9, entry.ProviderId);
            BindNullableText(stmt, 10, entry.ModelId);
            BindNullableInt64(stmt, 11, entry.InputTokens);
            BindNullableInt64(stmt, 12, entry.OutputTokens);
            BindText(stmt, 13, SecretRedactor.Redact(entry.Summary));
            StepDone(stmt);
        }
    }

    public IReadOnlyList<AuditEntry> GetRecentAudit(int limit = 25)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = """
                SELECT id, timestamp_utc, game, campaign_id, faction_id, event_type, status, error_code, provider_id, model_id, input_tokens, output_tokens, summary
                FROM audit_log
                ORDER BY timestamp_utc DESC
                LIMIT ?;
                """;
            var list = new List<AuditEntry>();
            using var stmt = Prepare(sql);
            BindInt64(stmt, 1, limit);

            while (true)
            {
                var rc = NativeMethods.sqlite3_step(stmt);
                if (rc == SqliteDone)
                {
                    break;
                }

                if (rc != SqliteRow)
                {
                    throw new IOException($"Error leyendo auditoría SQLite ({rc}): {ReadError(_db)}");
                }

                list.Add(new AuditEntry(
                    GetText(stmt, 0),
                    DateTimeOffset.Parse(GetText(stmt, 1), System.Globalization.CultureInfo.InvariantCulture),
                    Enum.Parse<GameId>(GetText(stmt, 2)),
                    GetText(stmt, 3),
                    GetText(stmt, 4),
                    GetText(stmt, 5),
                    GetText(stmt, 6),
                    GetNullableText(stmt, 7),
                    GetNullableText(stmt, 8),
                    GetNullableText(stmt, 9),
                    GetNullableInt64(stmt, 10),
                    GetNullableInt64(stmt, 11),
                    GetText(stmt, 12)));
            }

            return list;
        }
    }

    public TokenUsageSummary GetCampaignTokenUsage(GameId game, string campaignId)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = """
                SELECT
                    COALESCE(SUM(input_tokens), 0),
                    COALESCE(SUM(output_tokens), 0),
                    COALESCE(SUM(CASE WHEN input_tokens IS NULL OR output_tokens IS NULL THEN 1 ELSE 0 END), 0),
                    COUNT(*)
                FROM audit_log
                WHERE game = ? AND campaign_id = ? AND status = 'Ok';
                """;
            using var stmt = Prepare(sql);
            BindText(stmt, 1, game.ToString());
            BindText(stmt, 2, campaignId);

            var rc = NativeMethods.sqlite3_step(stmt);
            if (rc != SqliteRow)
            {
                return new TokenUsageSummary(0, 0, 0, 0);
            }

            return new TokenUsageSummary(
                NativeMethods.sqlite3_column_int64(stmt, 0),
                NativeMethods.sqlite3_column_int64(stmt, 1),
                (int)NativeMethods.sqlite3_column_int64(stmt, 2),
                (int)NativeMethods.sqlite3_column_int64(stmt, 3));
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_db != IntPtr.Zero)
            {
                _ = NativeMethods.sqlite3_close(_db);
                _db = IntPtr.Zero;
            }
        }
    }

    private void InitializeSchema()
    {
        ExecuteNonQuery("PRAGMA journal_mode=WAL;");
        ExecuteNonQuery("""
            CREATE TABLE IF NOT EXISTS faction_memories (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                game TEXT NOT NULL,
                campaign_id TEXT NOT NULL,
                faction_id TEXT NOT NULL,
                turn INTEGER NOT NULL,
                summary TEXT NOT NULL,
                recorded_utc TEXT NOT NULL
            );
            """);
        ExecuteNonQuery("""
            CREATE INDEX IF NOT EXISTS idx_memories_lookup
            ON faction_memories (game, campaign_id, faction_id, turn, recorded_utc);
            """);
        ExecuteNonQuery("""
            CREATE TABLE IF NOT EXISTS audit_log (
                id TEXT PRIMARY KEY,
                timestamp_utc TEXT NOT NULL,
                game TEXT NOT NULL,
                campaign_id TEXT NOT NULL,
                faction_id TEXT NOT NULL,
                event_type TEXT NOT NULL,
                status TEXT NOT NULL,
                error_code TEXT NULL,
                provider_id TEXT NULL,
                model_id TEXT NULL,
                input_tokens INTEGER NULL,
                output_tokens INTEGER NULL,
                summary TEXT NOT NULL
            );
            """);
        ExecuteNonQuery("""
            CREATE INDEX IF NOT EXISTS idx_audit_campaign
            ON audit_log (game, campaign_id, status);
            """);
        ExecuteNonQuery("""
            CREATE TABLE IF NOT EXISTS diplomatic_promises (
                id TEXT PRIMARY KEY,
                game TEXT NOT NULL,
                campaign_id TEXT NOT NULL,
                from_faction TEXT NOT NULL,
                to_faction TEXT NOT NULL,
                kind TEXT NOT NULL,
                promised_turn INTEGER NOT NULL,
                expires_turn INTEGER NOT NULL,
                status TEXT NOT NULL,
                summary TEXT NOT NULL,
                updated_utc TEXT NOT NULL
            );
            """);
        ExecuteNonQuery("""
            CREATE TABLE IF NOT EXISTS faction_inbox (
                id TEXT PRIMARY KEY,
                game TEXT NOT NULL,
                campaign_id TEXT NOT NULL,
                sender_faction TEXT NOT NULL,
                recipient_faction TEXT NOT NULL,
                turn INTEGER NOT NULL,
                kind TEXT NOT NULL,
                subject TEXT NOT NULL,
                body TEXT NOT NULL,
                status TEXT NOT NULL,
                created_utc TEXT NOT NULL
            );
            """);
        ExecuteNonQuery("""
            CREATE TABLE IF NOT EXISTS strategic_plans (
                game TEXT NOT NULL,
                campaign_id TEXT NOT NULL,
                faction_id TEXT NOT NULL,
                stance TEXT NOT NULL,
                objective TEXT NOT NULL,
                milestones_json TEXT NOT NULL,
                created_turn INTEGER NOT NULL,
                next_review_turn INTEGER NOT NULL,
                needs_replan INTEGER NOT NULL,
                replan_reason TEXT NULL,
                updated_utc TEXT NOT NULL,
                PRIMARY KEY (game, campaign_id, faction_id)
            );
            """);
        ExecuteNonQuery("""
            CREATE TABLE IF NOT EXISTS console_history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                timestamp_utc TEXT NOT NULL,
                command_text TEXT NOT NULL,
                success INTEGER NOT NULL,
                output_text TEXT NOT NULL
            );
            """);
        ExecuteNonQuery("""
            CREATE TABLE IF NOT EXISTS battle_debug_log (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                timestamp_utc TEXT NOT NULL,
                game TEXT NOT NULL,
                event_id TEXT NOT NULL,
                event_type TEXT NOT NULL,
                role TEXT NOT NULL,
                faction_id TEXT NOT NULL,
                directive_code TEXT NOT NULL,
                spoke_aloud INTEGER NOT NULL,
                narrative TEXT NOT NULL
            );
            """);
    }

    public void SavePromise(DiplomaticPromise promise)
    {
        ArgumentNullException.ThrowIfNull(promise);
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = """
                INSERT OR REPLACE INTO diplomatic_promises
                (id, game, campaign_id, from_faction, to_faction, kind, promised_turn, expires_turn, status, summary, updated_utc)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?);
                """;
            using var stmt = Prepare(sql);
            BindText(stmt, 1, promise.Id);
            BindText(stmt, 2, promise.Game.ToString());
            BindText(stmt, 3, promise.CampaignId);
            BindText(stmt, 4, promise.FromFaction);
            BindText(stmt, 5, promise.ToFaction);
            BindText(stmt, 6, promise.Kind.ToString());
            BindInt64(stmt, 7, promise.PromisedTurn);
            BindInt64(stmt, 8, promise.ExpiresTurn);
            BindText(stmt, 9, promise.Status.ToString());
            BindText(stmt, 10, promise.Summary);
            BindText(stmt, 11, promise.UpdatedUtc.UtcDateTime.ToString("O"));
            StepDone(stmt);
        }
    }

    public IReadOnlyList<DiplomaticPromise> GetPromises(GameId game, string campaignId, string? factionFilter = null)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sqlAll = """
                SELECT id, game, campaign_id, from_faction, to_faction, kind, promised_turn, expires_turn, status, summary, updated_utc
                FROM diplomatic_promises
                WHERE game = ? AND campaign_id = ?
                ORDER BY updated_utc DESC;
                """;
            const string sqlFaction = """
                SELECT id, game, campaign_id, from_faction, to_faction, kind, promised_turn, expires_turn, status, summary, updated_utc
                FROM diplomatic_promises
                WHERE game = ? AND campaign_id = ? AND (lower(from_faction) = lower(?) OR lower(to_faction) = lower(?))
                ORDER BY updated_utc DESC;
                """;
            var list = new List<DiplomaticPromise>();
            using var stmt = Prepare(string.IsNullOrWhiteSpace(factionFilter) ? sqlAll : sqlFaction);
            BindText(stmt, 1, game.ToString());
            BindText(stmt, 2, campaignId);
            if (!string.IsNullOrWhiteSpace(factionFilter))
            {
                BindText(stmt, 3, factionFilter);
                BindText(stmt, 4, factionFilter);
            }

            while (true)
            {
                var rc = NativeMethods.sqlite3_step(stmt);
                if (rc == SqliteDone) break;
                if (rc != SqliteRow) throw new IOException($"Error leyendo promesas SQLite ({rc}): {ReadError(_db)}");
                list.Add(new DiplomaticPromise(
                    GetText(stmt, 0),
                    Enum.Parse<GameId>(GetText(stmt, 1)),
                    GetText(stmt, 2),
                    GetText(stmt, 3),
                    GetText(stmt, 4),
                    Enum.Parse<PromiseKind>(GetText(stmt, 5)),
                    (int)NativeMethods.sqlite3_column_int64(stmt, 6),
                    (int)NativeMethods.sqlite3_column_int64(stmt, 7),
                    Enum.Parse<PromiseStatus>(GetText(stmt, 8)),
                    GetText(stmt, 9),
                    DateTimeOffset.Parse(GetText(stmt, 10), System.Globalization.CultureInfo.InvariantCulture)));
            }

            return list;
        }
    }

    public void SaveInboxMessage(FactionInboxMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = """
                INSERT OR REPLACE INTO faction_inbox
                (id, game, campaign_id, sender_faction, recipient_faction, turn, kind, subject, body, status, created_utc)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?);
                """;
            using var stmt = Prepare(sql);
            BindText(stmt, 1, message.Id);
            BindText(stmt, 2, message.Game.ToString());
            BindText(stmt, 3, message.CampaignId);
            BindText(stmt, 4, message.SenderFaction);
            BindText(stmt, 5, message.RecipientFaction);
            BindInt64(stmt, 6, message.Turn);
            BindText(stmt, 7, message.Kind.ToString());
            BindText(stmt, 8, message.Subject);
            BindText(stmt, 9, message.Body);
            BindText(stmt, 10, message.Status.ToString());
            BindText(stmt, 11, message.CreatedUtc.UtcDateTime.ToString("O"));
            StepDone(stmt);
        }
    }

    public IReadOnlyList<FactionInboxMessage> GetInboxMessages(GameId game, string? campaignId = null, int limit = 50)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            var sql = string.IsNullOrWhiteSpace(campaignId)
                ? "SELECT id, game, campaign_id, sender_faction, recipient_faction, turn, kind, subject, body, status, created_utc FROM faction_inbox WHERE game = ? ORDER BY created_utc DESC LIMIT ?;"
                : "SELECT id, game, campaign_id, sender_faction, recipient_faction, turn, kind, subject, body, status, created_utc FROM faction_inbox WHERE game = ? AND campaign_id = ? ORDER BY created_utc DESC LIMIT ?;";
            using var stmt = Prepare(sql);
            BindText(stmt, 1, game.ToString());
            if (string.IsNullOrWhiteSpace(campaignId))
            {
                BindInt64(stmt, 2, limit);
            }
            else
            {
                BindText(stmt, 2, campaignId);
                BindInt64(stmt, 3, limit);
            }

            var list = new List<FactionInboxMessage>();
            while (true)
            {
                var rc = NativeMethods.sqlite3_step(stmt);
                if (rc == SqliteDone) break;
                if (rc != SqliteRow) throw new IOException($"Error leyendo buzón SQLite ({rc}): {ReadError(_db)}");
                list.Add(new FactionInboxMessage(
                    GetText(stmt, 0),
                    Enum.Parse<GameId>(GetText(stmt, 1)),
                    GetText(stmt, 2),
                    GetText(stmt, 3),
                    GetText(stmt, 4),
                    (int)NativeMethods.sqlite3_column_int64(stmt, 5),
                    Enum.Parse<InboxMessageKind>(GetText(stmt, 6)),
                    GetText(stmt, 7),
                    GetText(stmt, 8),
                    Enum.Parse<InboxStatus>(GetText(stmt, 9)),
                    DateTimeOffset.Parse(GetText(stmt, 10), System.Globalization.CultureInfo.InvariantCulture)));
            }

            return list;
        }
    }

    public void UpdateInboxStatus(string messageId, InboxStatus status)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            using var stmt = Prepare("UPDATE faction_inbox SET status = ? WHERE id = ?;");
            BindText(stmt, 1, status.ToString());
            BindText(stmt, 2, messageId);
            StepDone(stmt);
        }
    }

    public void SaveStrategicPlan(StrategicPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = """
                INSERT OR REPLACE INTO strategic_plans
                (game, campaign_id, faction_id, stance, objective, milestones_json, created_turn, next_review_turn, needs_replan, replan_reason, updated_utc)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?);
                """;
            using var stmt = Prepare(sql);
            BindText(stmt, 1, plan.Game.ToString());
            BindText(stmt, 2, plan.CampaignId);
            BindText(stmt, 3, plan.FactionId);
            BindText(stmt, 4, plan.Stance);
            BindText(stmt, 5, plan.Objective);
            BindText(stmt, 6, System.Text.Json.JsonSerializer.Serialize(plan.Milestones));
            BindInt64(stmt, 7, plan.CreatedTurn);
            BindInt64(stmt, 8, plan.NextReviewTurn);
            BindInt64(stmt, 9, plan.NeedsReplan ? 1 : 0);
            BindNullableText(stmt, 10, plan.ReplanReason);
            BindText(stmt, 11, plan.UpdatedUtc.UtcDateTime.ToString("O"));
            StepDone(stmt);
        }
    }

    public StrategicPlan? GetStrategicPlan(GameId game, string campaignId, string factionId)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = """
                SELECT campaign_id, game, faction_id, stance, objective, milestones_json, created_turn, next_review_turn, needs_replan, replan_reason, updated_utc
                FROM strategic_plans
                WHERE game = ? AND campaign_id = ? AND lower(faction_id) = lower(?)
                LIMIT 1;
                """;
            using var stmt = Prepare(sql);
            BindText(stmt, 1, game.ToString());
            BindText(stmt, 2, campaignId);
            BindText(stmt, 3, factionId);

            if (NativeMethods.sqlite3_step(stmt) != SqliteRow)
            {
                return null;
            }

            var milestones = System.Text.Json.JsonSerializer.Deserialize<List<string>>(GetText(stmt, 5)) ?? [];
            return new StrategicPlan(
                GetText(stmt, 0),
                Enum.Parse<GameId>(GetText(stmt, 1)),
                GetText(stmt, 2),
                GetText(stmt, 3),
                GetText(stmt, 4),
                milestones,
                (int)NativeMethods.sqlite3_column_int64(stmt, 6),
                (int)NativeMethods.sqlite3_column_int64(stmt, 7),
                NativeMethods.sqlite3_column_int64(stmt, 8) != 0,
                GetNullableText(stmt, 9),
                DateTimeOffset.Parse(GetText(stmt, 10), System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    public IReadOnlyList<StrategicPlan> GetStrategicPlans(GameId game, string? campaignId = null)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            var sql = string.IsNullOrWhiteSpace(campaignId)
                ? "SELECT campaign_id, game, faction_id, stance, objective, milestones_json, created_turn, next_review_turn, needs_replan, replan_reason, updated_utc FROM strategic_plans WHERE game = ? ORDER BY updated_utc DESC;"
                : "SELECT campaign_id, game, faction_id, stance, objective, milestones_json, created_turn, next_review_turn, needs_replan, replan_reason, updated_utc FROM strategic_plans WHERE game = ? AND campaign_id = ? ORDER BY updated_utc DESC;";
            using var stmt = Prepare(sql);
            BindText(stmt, 1, game.ToString());
            if (!string.IsNullOrWhiteSpace(campaignId))
            {
                BindText(stmt, 2, campaignId);
            }

            var list = new List<StrategicPlan>();
            while (true)
            {
                var rc = NativeMethods.sqlite3_step(stmt);
                if (rc == SqliteDone) break;
                if (rc != SqliteRow) throw new IOException($"Error leyendo planes SQLite ({rc}): {ReadError(_db)}");
                var milestones = System.Text.Json.JsonSerializer.Deserialize<List<string>>(GetText(stmt, 5)) ?? [];
                list.Add(new StrategicPlan(
                    GetText(stmt, 0),
                    Enum.Parse<GameId>(GetText(stmt, 1)),
                    GetText(stmt, 2),
                    GetText(stmt, 3),
                    GetText(stmt, 4),
                    milestones,
                    (int)NativeMethods.sqlite3_column_int64(stmt, 6),
                    (int)NativeMethods.sqlite3_column_int64(stmt, 7),
                    NativeMethods.sqlite3_column_int64(stmt, 8) != 0,
                    GetNullableText(stmt, 9),
                    DateTimeOffset.Parse(GetText(stmt, 10), System.Globalization.CultureInfo.InvariantCulture)));
            }

            return list;
        }
    }

    public void RecordConsoleCommand(DateTimeOffset timestampUtc, string commandText, bool success, string outputText)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = "INSERT INTO console_history (timestamp_utc, command_text, success, output_text) VALUES (?, ?, ?, ?);";
            using var stmt = Prepare(sql);
            BindText(stmt, 1, timestampUtc.UtcDateTime.ToString("O"));
            BindText(stmt, 2, SecretRedactor.Redact(commandText));
            BindInt64(stmt, 3, success ? 1 : 0);
            BindText(stmt, 4, SecretRedactor.Redact(outputText));
            StepDone(stmt);
        }
    }

    public IReadOnlyList<(DateTimeOffset TimestampUtc, string Command, bool Success, string Output)> GetConsoleHistory(int limit = 30)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            using var stmt = Prepare("SELECT timestamp_utc, command_text, success, output_text FROM console_history ORDER BY id DESC LIMIT ?;");
            BindInt64(stmt, 1, limit);
            var list = new List<(DateTimeOffset, string, bool, string)>();
            while (true)
            {
                var rc = NativeMethods.sqlite3_step(stmt);
                if (rc == SqliteDone) break;
                if (rc != SqliteRow) throw new IOException($"Error leyendo historial consola ({rc}): {ReadError(_db)}");
                list.Add((
                    DateTimeOffset.Parse(GetText(stmt, 0), System.Globalization.CultureInfo.InvariantCulture),
                    GetText(stmt, 1),
                    NativeMethods.sqlite3_column_int64(stmt, 2) != 0,
                    GetText(stmt, 3)));
            }

            return list;
        }
    }

    public void RecordBattleDebug(GameId game, BattleDirectiveResult result, string eventType)
    {
        ArgumentNullException.ThrowIfNull(result);
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = """
                INSERT INTO battle_debug_log
                (timestamp_utc, game, event_id, event_type, role, faction_id, directive_code, spoke_aloud, narrative)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?);
                """;
            using var stmt = Prepare(sql);
            BindText(stmt, 1, result.TimestampUtc.UtcDateTime.ToString("O"));
            BindText(stmt, 2, game.ToString());
            BindText(stmt, 3, result.EventId);
            BindText(stmt, 4, eventType);
            BindText(stmt, 5, result.Role.ToString());
            BindText(stmt, 6, result.FactionId);
            BindText(stmt, 7, result.DirectiveCode);
            BindInt64(stmt, 8, result.ShouldSpeakAloud ? 1 : 0);
            BindText(stmt, 9, SecretRedactor.Redact(result.NarrativeText));
            StepDone(stmt);
        }
    }

    public IReadOnlyList<(DateTimeOffset TimestampUtc, string EventType, AiAlignmentRole Role, string FactionId, string Directive, bool SpokeAloud, string Narrative)> GetBattleDebugLog(GameId game, int limit = 40)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            const string sql = """
                SELECT timestamp_utc, event_type, role, faction_id, directive_code, spoke_aloud, narrative
                FROM battle_debug_log
                WHERE game = ?
                ORDER BY id DESC
                LIMIT ?;
                """;
            using var stmt = Prepare(sql);
            BindText(stmt, 1, game.ToString());
            BindInt64(stmt, 2, limit);

            var list = new List<(DateTimeOffset, string, AiAlignmentRole, string, string, bool, string)>();
            while (true)
            {
                var rc = NativeMethods.sqlite3_step(stmt);
                if (rc == SqliteDone) break;
                if (rc != SqliteRow) throw new IOException($"Error leyendo battle_debug_log ({rc}): {ReadError(_db)}");
                list.Add((
                    DateTimeOffset.Parse(GetText(stmt, 0), System.Globalization.CultureInfo.InvariantCulture),
                    GetText(stmt, 1),
                    Enum.Parse<AiAlignmentRole>(GetText(stmt, 2)),
                    GetText(stmt, 3),
                    GetText(stmt, 4),
                    NativeMethods.sqlite3_column_int64(stmt, 5) != 0,
                    GetText(stmt, 6)));
            }

            return list;
        }
    }

    private void ExecuteNonQuery(string sql)
    {
        using var stmt = Prepare(sql);
        StepDone(stmt);
    }

    private StatementHandle Prepare(string sql)
    {
        var bytes = ToNullTerminatedUtf8(sql);
        var rc = NativeMethods.sqlite3_prepare_v2(_db, bytes, bytes.Length - 1, out var stmt, IntPtr.Zero);
        if (rc != SqliteOk)
        {
            throw new IOException($"Error preparando consulta SQLite ({rc}): {ReadError(_db)}");
        }

        return new StatementHandle(stmt);
    }

    private void StepDone(StatementHandle stmt)
    {
        var rc = NativeMethods.sqlite3_step(stmt);
        if (rc != SqliteDone && rc != SqliteRow)
        {
            throw new IOException($"Error ejecutando sentencia SQLite ({rc}): {ReadError(_db)}");
        }
    }

    private void BindText(StatementHandle stmt, int index, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        var rc = NativeMethods.sqlite3_bind_text(stmt, index, bytes, bytes.Length, SqliteTransient);
        if (rc != SqliteOk)
        {
            throw new IOException($"Error vinculando texto SQLite ({rc}): {ReadError(_db)}");
        }
    }

    private void BindNullableText(StatementHandle stmt, int index, string? value)
    {
        if (value is null)
        {
            _ = NativeMethods.sqlite3_bind_null(stmt, index);
            return;
        }

        BindText(stmt, index, value);
    }

    private void BindInt64(StatementHandle stmt, int index, long value)
    {
        var rc = NativeMethods.sqlite3_bind_int64(stmt, index, value);
        if (rc != SqliteOk)
        {
            throw new IOException($"Error vinculando entero SQLite ({rc}): {ReadError(_db)}");
        }
    }

    private void BindNullableInt64(StatementHandle stmt, int index, long? value)
    {
        if (value is null)
        {
            _ = NativeMethods.sqlite3_bind_null(stmt, index);
            return;
        }

        BindInt64(stmt, index, value.Value);
    }

    private static string GetText(StatementHandle stmt, int column)
    {
        var ptr = NativeMethods.sqlite3_column_text(stmt, column);
        if (ptr == IntPtr.Zero)
        {
            return string.Empty;
        }

        var len = NativeMethods.sqlite3_column_bytes(stmt, column);
        return Marshal.PtrToStringUTF8(ptr, len);
    }

    private static string? GetNullableText(StatementHandle stmt, int column) =>
        NativeMethods.sqlite3_column_type(stmt, column) == 5 ? null : GetText(stmt, column);

    private static long? GetNullableInt64(StatementHandle stmt, int column) =>
        NativeMethods.sqlite3_column_type(stmt, column) == 5 ? null : NativeMethods.sqlite3_column_int64(stmt, column);

    private static byte[] ToNullTerminatedUtf8(string value)
    {
        var len = Encoding.UTF8.GetByteCount(value);
        var buf = new byte[len + 1];
        Encoding.UTF8.GetBytes(value, buf);
        return buf;
    }

    private static string ReadError(IntPtr db)
    {
        if (db == IntPtr.Zero)
        {
            return "unknown";
        }

        var ptr = NativeMethods.sqlite3_errmsg(db);
        return ptr == IntPtr.Zero ? "unknown" : Marshal.PtrToStringUTF8(ptr) ?? "unknown";
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private sealed class StatementHandle(IntPtr ptr) : IDisposable
    {
        private IntPtr _ptr = ptr;
        public static implicit operator IntPtr(StatementHandle h) => h._ptr;

        public void Dispose()
        {
            if (_ptr != IntPtr.Zero)
            {
                _ = NativeMethods.sqlite3_finalize(_ptr);
                _ptr = IntPtr.Zero;
            }
        }
    }

    private static class NativeMethods
    {
        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_open_v2(byte[] filenameUtf8, out IntPtr ppDb, int flags, IntPtr zVfs);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_close(IntPtr db);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_prepare_v2(IntPtr db, byte[] sqlUtf8, int nByte, out IntPtr ppStmt, IntPtr pzTail);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_finalize(IntPtr stmt);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_step(IntPtr stmt);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_bind_text(IntPtr stmt, int index, byte[] dataUtf8, int nData, IntPtr xDel);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_bind_int64(IntPtr stmt, int index, long value);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_bind_null(IntPtr stmt, int index);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr sqlite3_column_text(IntPtr stmt, int col);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_column_bytes(IntPtr stmt, int col);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern long sqlite3_column_int64(IntPtr stmt, int col);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_column_type(IntPtr stmt, int col);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr sqlite3_errmsg(IntPtr db);
    }
}
