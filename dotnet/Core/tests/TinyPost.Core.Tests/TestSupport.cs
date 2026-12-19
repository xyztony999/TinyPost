using Microsoft.Data.Sqlite;
using Xunit;
using TinyPost.Core;
using TinyPost.Core.Abstractions;

namespace TinyPost.Core.Tests;

/// <summary>构造 v0.2.0 旧 schema 数据库（等价 src/main/db.ts 迁移前 DDL）。</summary>
internal static class LegacySchema
{
    public const string Ddl = @"
CREATE TABLE request_history (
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
CREATE TABLE environments (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  name TEXT NOT NULL UNIQUE,
  variables TEXT NOT NULL DEFAULT '[]',
  is_active INTEGER NOT NULL DEFAULT 0,
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);
CREATE TABLE collections (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  name TEXT NOT NULL,
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);
CREATE TABLE saved_requests (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  collection_id INTEGER,
  name TEXT NOT NULL,
  method TEXT NOT NULL,
  url TEXT NOT NULL,
  headers TEXT NOT NULL DEFAULT '[]',
  body TEXT NOT NULL DEFAULT '',
  created_at TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
);
CREATE TABLE settings (
  key TEXT PRIMARY KEY,
  value TEXT NOT NULL
);
";

    public static void Create(string path, Action<SqliteConnection>? seed = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var connection = new SqliteConnection($"Data Source={path};Mode=ReadWriteCreate;Pooling=False");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = Ddl;
            command.ExecuteNonQuery();
        }
        seed?.Invoke(connection);
    }

    public static void Exec(SqliteConnection connection, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }
        command.ExecuteNonQuery();
    }

    public static List<(string Name, string Type, string? DefaultValue)> TableInfo(string path, string table)
    {
        var list = new List<(string, string, string?)>();
        using var connection = new SqliteConnection($"Data Source={path};Mode=ReadWriteCreate;Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({table})";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            list.Add((reader.GetString(1), reader.GetString(2), reader.IsDBNull(4) ? null : reader.GetString(4)));
        }
        return list;
    }
}

/// <summary>临时数据库 + 核心库测试夹具（测试结束清理临时目录）。</summary>
internal sealed class TestCore : IAsyncDisposable
{
    public string RootDirectory { get; }
    public string DatabasePath { get; }
    public ITinyPostCore Core { get; }

    private TestCore(string directory, string databasePath, ITinyPostCore core)
    {
        RootDirectory = directory;
        DatabasePath = databasePath;
        Core = core;
    }

    public static async Task<TestCore> CreateAsync()
    {
        var dir = Path.Combine(Path.GetTempPath(), "tinypost-core-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var dbPath = Path.Combine(dir, "tinypost.db");
        var core = TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = dbPath });
        await core.InitializeAsync();
        return new TestCore(dir, dbPath, core);
    }

    public string TempFile(string name) => Path.Combine(RootDirectory, name);

    public async ValueTask DisposeAsync()
    {
        await Core.DisposeAsync();
        try
        {
            if (System.IO.Directory.Exists(RootDirectory)) System.IO.Directory.Delete(RootDirectory, recursive: true);
        }
        catch
        {
            // 清理失败不影响测试结果
        }
    }
}

internal static class ExceptionAssert
{
    public static async Task<TinyPostException> ThrowsTinyPostAsync(Func<Task> action, string expectedCode)
    {
        var ex = await Assert.ThrowsAnyAsync<TinyPostException>(action);
        Assert.Equal(expectedCode, ex.Code);
        return ex;
    }

    public static async Task<TinyPostException> ThrowsTinyPostAsync<T>(Func<Task<T>> action, string expectedCode)
    {
        var ex = await Assert.ThrowsAnyAsync<TinyPostException>(() => action());
        Assert.Equal(expectedCode, ex.Code);
        return ex;
    }
}
