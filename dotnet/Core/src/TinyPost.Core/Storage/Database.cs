using Microsoft.Data.Sqlite;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Utilities;

namespace TinyPost.Core.Storage;

/// <summary>本地 SQLite 数据库访问：短连接、写事务串行、5 表初始化与兼容迁移（等价 src/main/db.ts）。</summary>
internal sealed class Database : IAsyncDisposable
{
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private bool _disposed;

    public Database(string path)
    {
        Path = path;
    }

    /// <summary>数据库文件路径。</summary>
    public string Path { get; }

    /// <summary>是否已成功初始化。</summary>
    public bool Initialized { get; private set; }

    /// <summary>未初始化/已释放时抛出 TP_CORE_NOT_INITIALIZED。</summary>
    public void EnsureInitialized()
    {
        if (_disposed || !Initialized)
        {
            throw new TinyPostException(ErrorCodes.CoreNotInitialized, "核心库未初始化，请先调用 InitializeAsync");
        }
    }

    /// <summary>打开一个短连接（显式 DataSource / Mode / Pooling=false）。</summary>
    public SqliteConnection Open()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        };
        var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        return connection;
    }

    /// <summary>在写锁内执行只读同步查询。</summary>
    public T Read<T>(Func<SqliteConnection, T> work)
    {
        using var connection = Open();
        return work(connection);
    }

    /// <summary>在写锁内执行单事务写操作（事务体内不 await、不发 HTTP）。</summary>
    public async Task<T> WriteAsync<T>(Func<SqliteConnection, SqliteTransaction, T> work, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var connection = Open();
            using var transaction = connection.BeginTransaction();
            try
            {
                var result = work(connection, transaction);
                transaction.Commit();
                return result;
            }
            catch
            {
                try
                {
                    transaction.Rollback();
                }
                catch
                {
                    // 回滚失败不覆盖原始异常
                }
                throw;
            }
        }
        finally
        {
            _writeGate.Release();
        }
    }

    /// <summary>初始化数据库（幂等）：创建目录、打开/创建库、建 5 表并执行兼容迁移。</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_disposed) throw new ObjectDisposedException(nameof(Database));
            cancellationToken.ThrowIfCancellationRequested();
            var directory = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
            using var connection = Open();
            using var transaction = connection.BeginTransaction();
            Migrate(connection, transaction);
            transaction.Commit();
            Initialized = true;
        }
        finally
        {
            _writeGate.Release();
        }
    }

    /// <summary>在写锁内备份数据库文件到目标路径。</summary>
    public async Task BackupToAsync(string destinationPath, CancellationToken cancellationToken)
    {
        EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            File.Copy(Path, destinationPath, overwrite: true);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    /// <summary>在写锁内执行文件级原子恢复：安全备份 → 覆盖 → 迁移 → 成功删安全备份/失败回滚。</summary>
    public async Task RestoreFromAsync(string sourcePath, CancellationToken cancellationToken)
    {
        EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var safety = Path + ".before-restore";
            if (File.Exists(Path))
            {
                File.Copy(Path, safety, overwrite: true);
            }
            try
            {
                File.Copy(sourcePath, Path, overwrite: true);
                using (var connection = Open())
                using (var transaction = connection.BeginTransaction())
                {
                    Migrate(connection, transaction);
                    transaction.Commit();
                }
                if (File.Exists(safety)) File.Delete(safety);
            }
            catch (Exception original)
            {
                try
                {
                    if (File.Exists(safety)) File.Copy(safety, Path, overwrite: true);
                    if (File.Exists(safety)) File.Delete(safety);
                    if (File.Exists(Path))
                    {
                        using var connection = Open();
                        using var transaction = connection.BeginTransaction();
                        Migrate(connection, transaction);
                        transaction.Commit();
                    }
                }
                catch
                {
                    // 回滚失败不覆盖原始异常
                }
                throw new TinyPostException(
                    ErrorCodes.BackupRestoreFailed,
                    $"恢复失败：{original.Message}",
                    original);
            }
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private static void Migrate(SqliteConnection connection, SqliteTransaction transaction)
    {
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = Ddl;
            command.ExecuteNonQuery();
        }

        EnsureColumn(connection, transaction, "saved_requests", "auth", "TEXT NOT NULL DEFAULT '{\"type\":\"none\"}'");
        EnsureColumn(connection, transaction, "saved_requests", "query", "TEXT NOT NULL DEFAULT '[]'");
        EnsureColumn(connection, transaction, "saved_requests", "meta", "TEXT NOT NULL DEFAULT '{}'");
        var addedSortOrder = EnsureColumn(connection, transaction, "saved_requests", "sort_order", "INTEGER NOT NULL DEFAULT 0");
        if (addedSortOrder)
        {
            BackfillSavedRequestOrder(connection, transaction);
        }
        EnsureColumn(connection, transaction, "request_history", "auth", "TEXT NOT NULL DEFAULT '{\"type\":\"none\"}'");
        EnsureColumn(connection, transaction, "request_history", "query", "TEXT NOT NULL DEFAULT '[]'");
        EnsureColumn(connection, transaction, "request_history", "meta", "TEXT NOT NULL DEFAULT '{}'");
        EnsureColumn(connection, transaction, "environments", "tls", "TEXT NOT NULL DEFAULT '{}'");
        EnsureColumn(connection, transaction, "environments", "cookies", "TEXT NOT NULL DEFAULT '{\"enabled\":true,\"items\":[]}'");
    }

    private static bool EnsureColumn(SqliteConnection connection, SqliteTransaction transaction, string table, string name, string definition)
    {
        var columns = new List<string>();
        using (var info = connection.CreateCommand())
        {
            info.Transaction = transaction;
            info.CommandText = $"PRAGMA table_info({table})";
            using var reader = info.ExecuteReader();
            while (reader.Read())
            {
                columns.Add(reader.GetString(1));
            }
        }
        if (columns.Contains(name, StringComparer.OrdinalIgnoreCase)) return false;
        using var alter = connection.CreateCommand();
        alter.Transaction = transaction;
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {name} {definition}";
        alter.ExecuteNonQuery();
        return true;
    }

    private static void BackfillSavedRequestOrder(SqliteConnection connection, SqliteTransaction transaction)
    {
        var rows = new List<Models.RequestOrderRef>();
        using (var select = connection.CreateCommand())
        {
            select.Transaction = transaction;
            select.CommandText = "SELECT id, collection_id FROM saved_requests";
            using var reader = select.ExecuteReader();
            while (reader.Read())
            {
                var id = reader.GetInt64(0);
                long? collectionId = reader.IsDBNull(1) ? null : reader.GetInt64(1);
                rows.Add(new Models.RequestOrderRef(id, collectionId));
            }
        }
        var assigned = RequestOrder.BackfillSortOrder(rows);
        foreach (var row in assigned)
        {
            using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = "UPDATE saved_requests SET sort_order = $order WHERE id = $id";
            update.Parameters.AddWithValue("$order", row.SortOrder);
            update.Parameters.AddWithValue("$id", row.Id);
            update.ExecuteNonQuery();
        }
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed) return ValueTask.CompletedTask;
        _disposed = true;
        Initialized = false;
        _writeGate.Dispose();
        return ValueTask.CompletedTask;
    }

    private const string Ddl = @"
CREATE TABLE IF NOT EXISTS request_history (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  method TEXT NOT NULL,
  url TEXT NOT NULL,
  request_headers TEXT NOT NULL DEFAULT '[]',
  request_body TEXT NOT NULL DEFAULT '',
  status INTEGER,
  response_headers TEXT NOT NULL DEFAULT '{}',
  response_body TEXT NOT NULL DEFAULT '',
  duration_ms INTEGER,
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);

CREATE TABLE IF NOT EXISTS environments (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  name TEXT NOT NULL UNIQUE,
  variables TEXT NOT NULL DEFAULT '[]',
  is_active INTEGER NOT NULL DEFAULT 0,
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);

CREATE TABLE IF NOT EXISTS collections (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  name TEXT NOT NULL,
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);

CREATE TABLE IF NOT EXISTS saved_requests (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  collection_id INTEGER,
  name TEXT NOT NULL,
  method TEXT NOT NULL,
  url TEXT NOT NULL,
  headers TEXT NOT NULL DEFAULT '[]',
  body TEXT NOT NULL DEFAULT '',
  auth TEXT NOT NULL DEFAULT '{""type"":""none""}',
  query TEXT NOT NULL DEFAULT '[]',
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);

CREATE TABLE IF NOT EXISTS settings (
  key TEXT PRIMARY KEY,
  value TEXT NOT NULL
);
";
}
