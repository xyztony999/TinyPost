using Microsoft.Data.Sqlite;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;
using TinyPost.Core.Utilities;

namespace TinyPost.Core.Services;

/// <summary>环境服务实现：环境 CRUD、激活互斥、至少保留一个环境守卫、Cookie 罐（TP-BR-04/05）。</summary>
internal sealed class EnvironmentService : IEnvironmentService
{
    private const string DefaultName = "本地";
    private const string DefaultVariablesJson = "[{\"key\":\"baseUrl\",\"value\":\"http://127.0.0.1:8080\"},{\"key\":\"token\",\"value\":\"\"}]";
    private const string DefaultCookiesJson = "{\"enabled\":true,\"items\":[]}";

    private readonly Database _db;

    public EnvironmentService(Database db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<EnvironmentInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return _db.Read(ListInternal);
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbReadFailed, "数据读取失败，请重试", ex);
        }
    }

    public async Task<IReadOnlyList<EnvironmentInfo>> EnsureDefaultEnvironmentAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await _db.WriteAsync<object?>((connection, transaction) =>
            {
                using (var count = connection.CreateCommand())
                {
                    count.Transaction = transaction;
                    count.CommandText = "SELECT COUNT(*) FROM environments";
                    var existing = Convert.ToInt64(count.ExecuteScalar());
                    if (existing > 0) return null;
                }
                using var insert = connection.CreateCommand();
                insert.Transaction = transaction;
                insert.CommandText =
                    "INSERT INTO environments (name, variables, is_active) VALUES ($name, $variables, 1)";
                insert.Parameters.AddWithValue("$name", DefaultName);
                insert.Parameters.AddWithValue("$variables", DefaultVariablesJson);
                insert.ExecuteNonQuery();
                return null;
            }, cancellationToken).ConfigureAwait(false);
            return _db.Read(ListInternal);
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbWriteFailed, "数据保存失败，请重试", ex);
        }
    }

    public async Task<EnvironmentInfo?> GetActiveAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return _db.Read(connection =>
            {
                using var command = connection.CreateCommand();
                command.CommandText =
                    $"SELECT {EntityMapper.EnvironmentColumns} FROM environments WHERE is_active = 1 ORDER BY id ASC LIMIT 1";
                using var reader = command.ExecuteReader();
                return reader.Read() ? EntityMapper.ReadEnvironment(reader) : null;
            });
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbReadFailed, "数据读取失败，请重试", ex);
        }
    }

    public async Task SetActiveAsync(long id, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await _db.WriteAsync<object?>((connection, transaction) =>
            {
                using (var exists = connection.CreateCommand())
                {
                    exists.Transaction = transaction;
                    exists.CommandText = "SELECT COUNT(*) FROM environments WHERE id = $id";
                    exists.Parameters.AddWithValue("$id", id);
                    if (Convert.ToInt64(exists.ExecuteScalar()) == 0)
                    {
                        throw new TinyPostException(ErrorCodes.EnvNotFound, "环境不存在");
                    }
                }
                using (var clear = connection.CreateCommand())
                {
                    clear.Transaction = transaction;
                    clear.CommandText = "UPDATE environments SET is_active = 0";
                    clear.ExecuteNonQuery();
                }
                using (var set = connection.CreateCommand())
                {
                    set.Transaction = transaction;
                    set.CommandText = "UPDATE environments SET is_active = 1 WHERE id = $id";
                    set.Parameters.AddWithValue("$id", id);
                    set.ExecuteNonQuery();
                }
                return null;
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbWriteFailed, "数据保存失败，请重试", ex);
        }
    }

    public async Task<long> SaveAsync(SaveEnvironmentInput input, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        input ??= new SaveEnvironmentInput();
        var name = (input.Name ?? "").Trim();
        if (name.Length == 0)
        {
            throw new TinyPostException(ErrorCodes.EnvNameRequired, "请填写环境名称");
        }
        var variables = (input.Variables ?? Array.Empty<VariableItem>())
            .Where(v => v != null && !string.IsNullOrWhiteSpace(v.Key))
            .Select(v => new VariableItem(v.Key.Trim(), v.Value ?? ""))
            .ToList();
        var variablesJson = VariablesCodec.Serialize(variables);
        var tlsJson = JsonCodec.Serialize(input.Tls ?? new TlsConfig());
        var cookiesJson = input.Cookies != null ? CookieJarCodec.Serialize(input.Cookies) : null;

        try
        {
            return await _db.WriteAsync((connection, transaction) =>
            {
                if (input.Id.HasValue)
                {
                    var id = input.Id.Value;
                    using (var exists = connection.CreateCommand())
                    {
                        exists.Transaction = transaction;
                        exists.CommandText = "SELECT COUNT(*) FROM environments WHERE id = $id";
                        exists.Parameters.AddWithValue("$id", id);
                        if (Convert.ToInt64(exists.ExecuteScalar()) == 0)
                        {
                            throw new TinyPostException(ErrorCodes.EnvNotFound, "环境不存在");
                        }
                    }
                    using (var duplicate = connection.CreateCommand())
                    {
                        duplicate.Transaction = transaction;
                        duplicate.CommandText = "SELECT COUNT(*) FROM environments WHERE name = $name AND id <> $id";
                        duplicate.Parameters.AddWithValue("$name", name);
                        duplicate.Parameters.AddWithValue("$id", id);
                        if (Convert.ToInt64(duplicate.ExecuteScalar()) > 0)
                        {
                            throw new TinyPostException(ErrorCodes.EnvNameDuplicate, $"环境名称已存在：{name}");
                        }
                    }
                    using (var update = connection.CreateCommand())
                    {
                        update.Transaction = transaction;
                        update.CommandText = cookiesJson == null
                            ? "UPDATE environments SET name = $name, variables = $variables, tls = $tls WHERE id = $id"
                            : "UPDATE environments SET name = $name, variables = $variables, tls = $tls, cookies = $cookies WHERE id = $id";
                        update.Parameters.AddWithValue("$name", name);
                        update.Parameters.AddWithValue("$variables", variablesJson);
                        update.Parameters.AddWithValue("$tls", tlsJson);
                        if (cookiesJson != null) update.Parameters.AddWithValue("$cookies", cookiesJson);
                        update.Parameters.AddWithValue("$id", id);
                        update.ExecuteNonQuery();
                    }
                    if (input.MakeActive)
                    {
                        ActivateInTransaction(connection, transaction, id);
                    }
                    return id;
                }

                using (var duplicate = connection.CreateCommand())
                {
                    duplicate.Transaction = transaction;
                    duplicate.CommandText = "SELECT COUNT(*) FROM environments WHERE name = $name";
                    duplicate.Parameters.AddWithValue("$name", name);
                    if (Convert.ToInt64(duplicate.ExecuteScalar()) > 0)
                    {
                        throw new TinyPostException(ErrorCodes.EnvNameDuplicate, $"环境名称已存在：{name}");
                    }
                }
                if (input.MakeActive)
                {
                    using var clear = connection.CreateCommand();
                    clear.Transaction = transaction;
                    clear.CommandText = "UPDATE environments SET is_active = 0";
                    clear.ExecuteNonQuery();
                }
                using var insert = connection.CreateCommand();
                insert.Transaction = transaction;
                insert.CommandText =
                    "INSERT INTO environments (name, variables, is_active, tls, cookies) " +
                    "VALUES ($name, $variables, $active, $tls, $cookies)";
                insert.Parameters.AddWithValue("$name", name);
                insert.Parameters.AddWithValue("$variables", variablesJson);
                insert.Parameters.AddWithValue("$active", input.MakeActive ? 1 : 0);
                insert.Parameters.AddWithValue("$tls", tlsJson);
                insert.Parameters.AddWithValue("$cookies", cookiesJson ?? DefaultCookiesJson);
                insert.ExecuteNonQuery();
                using var lastId = connection.CreateCommand();
                lastId.Transaction = transaction;
                lastId.CommandText = "SELECT last_insert_rowid()";
                return Convert.ToInt64(lastId.ExecuteScalar());
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new TinyPostException(ErrorCodes.EnvNameDuplicate, $"环境名称已存在：{name}", ex);
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbWriteFailed, "数据保存失败，请重试", ex);
        }
    }

    public async Task DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await _db.WriteAsync<object?>((connection, transaction) =>
            {
                using (var count = connection.CreateCommand())
                {
                    count.Transaction = transaction;
                    count.CommandText = "SELECT COUNT(*) FROM environments";
                    if (Convert.ToInt64(count.ExecuteScalar()) <= 1)
                    {
                        throw new TinyPostException(ErrorCodes.EnvLastGuard, "至少保留一个环境");
                    }
                }
                using (var exists = connection.CreateCommand())
                {
                    exists.Transaction = transaction;
                    exists.CommandText = "SELECT COUNT(*) FROM environments WHERE id = $id";
                    exists.Parameters.AddWithValue("$id", id);
                    if (Convert.ToInt64(exists.ExecuteScalar()) == 0)
                    {
                        throw new TinyPostException(ErrorCodes.EnvNotFound, "环境不存在");
                    }
                }
                using (var delete = connection.CreateCommand())
                {
                    delete.Transaction = transaction;
                    delete.CommandText = "DELETE FROM environments WHERE id = $id";
                    delete.Parameters.AddWithValue("$id", id);
                    delete.ExecuteNonQuery();
                }
                long? firstRemainingId = null;
                var hasActive = false;
                using (var remaining = connection.CreateCommand())
                {
                    remaining.Transaction = transaction;
                    remaining.CommandText = "SELECT id, is_active FROM environments ORDER BY id ASC";
                    using var reader = remaining.ExecuteReader();
                    while (reader.Read())
                    {
                        var remainingId = reader.GetInt64(0);
                        var active = !reader.IsDBNull(1) && reader.GetInt64(1) == 1;
                        if (firstRemainingId == null) firstRemainingId = remainingId;
                        if (active) hasActive = true;
                    }
                }
                if (firstRemainingId.HasValue && !hasActive)
                {
                    ActivateInTransaction(connection, transaction, firstRemainingId.Value);
                }
                return null;
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbWriteFailed, "数据保存失败，请重试", ex);
        }
    }

    public async Task<string> RenderTemplateAsync(string template, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var variables = new List<VariableItem>();
            _db.Read(connection =>
            {
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT variables FROM environments WHERE is_active = 1 ORDER BY id ASC LIMIT 1";
                var raw = command.ExecuteScalar() as string;
                if (raw != null) variables.AddRange(VariablesCodec.ParseJson(raw));
                return 0;
            });
            return VariableRenderer.Render(template ?? "", VariableRenderer.ToMap(variables));
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbReadFailed, "数据读取失败，请重试", ex);
        }
    }

    public async Task<CookieJar> GetCookieJarAsync(long environmentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return _db.Read(connection =>
            {
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT cookies FROM environments WHERE id = $id";
                command.Parameters.AddWithValue("$id", environmentId);
                using var reader = command.ExecuteReader();
                if (!reader.Read()) throw new TinyPostException(ErrorCodes.EnvNotFound, "环境不存在");
                var raw = reader.IsDBNull(0) ? "" : reader.GetString(0);
                return CookieJarCodec.ParseJson(raw);
            });
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbReadFailed, "数据读取失败，请重试", ex);
        }
    }

    public async Task<EnvironmentInfo> SaveCookieJarAsync(long environmentId, CookieJar cookies, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        var serialized = CookieJarCodec.Serialize(cookies ?? CookieJarCodec.Empty());
        try
        {
            return await _db.WriteAsync((connection, transaction) =>
            {
                using (var exists = connection.CreateCommand())
                {
                    exists.Transaction = transaction;
                    exists.CommandText = "SELECT COUNT(*) FROM environments WHERE id = $id";
                    exists.Parameters.AddWithValue("$id", environmentId);
                    if (Convert.ToInt64(exists.ExecuteScalar()) == 0)
                    {
                        throw new TinyPostException(ErrorCodes.EnvNotFound, "环境不存在");
                    }
                }
                using (var update = connection.CreateCommand())
                {
                    update.Transaction = transaction;
                    update.CommandText = "UPDATE environments SET cookies = $cookies WHERE id = $id";
                    update.Parameters.AddWithValue("$cookies", serialized);
                    update.Parameters.AddWithValue("$id", environmentId);
                    update.ExecuteNonQuery();
                }
                using var select = connection.CreateCommand();
                select.Transaction = transaction;
                select.CommandText = $"SELECT {EntityMapper.EnvironmentColumns} FROM environments WHERE id = $id";
                select.Parameters.AddWithValue("$id", environmentId);
                using var reader = select.ExecuteReader();
                if (!reader.Read()) throw new TinyPostException(ErrorCodes.EnvNotFound, "环境不存在");
                return EntityMapper.ReadEnvironment(reader);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbWriteFailed, "数据保存失败，请重试", ex);
        }
    }

    /// <summary>内部使用：单事务更新环境的 variables（以及可选 cookies），返回更新后的环境 DTO。</summary>
    internal async Task<EnvironmentInfo> UpdateExecutionContextAsync(
        long environmentId,
        IReadOnlyList<VariableItem> variables,
        CookieJar? cookies,
        CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        var variablesJson = VariablesCodec.Serialize(variables);
        var cookiesJson = cookies != null ? CookieJarCodec.Serialize(cookies) : null;
        try
        {
            return await _db.WriteAsync((connection, transaction) =>
            {
                using (var exists = connection.CreateCommand())
                {
                    exists.Transaction = transaction;
                    exists.CommandText = "SELECT COUNT(*) FROM environments WHERE id = $id";
                    exists.Parameters.AddWithValue("$id", environmentId);
                    if (Convert.ToInt64(exists.ExecuteScalar()) == 0)
                    {
                        throw new TinyPostException(ErrorCodes.EnvNotFound, "环境不存在");
                    }
                }
                using (var update = connection.CreateCommand())
                {
                    update.Transaction = transaction;
                    update.CommandText = cookiesJson == null
                        ? "UPDATE environments SET variables = $variables WHERE id = $id"
                        : "UPDATE environments SET variables = $variables, cookies = $cookies WHERE id = $id";
                    update.Parameters.AddWithValue("$variables", variablesJson);
                    if (cookiesJson != null) update.Parameters.AddWithValue("$cookies", cookiesJson);
                    update.Parameters.AddWithValue("$id", environmentId);
                    update.ExecuteNonQuery();
                }
                using var select = connection.CreateCommand();
                select.Transaction = transaction;
                select.CommandText = $"SELECT {EntityMapper.EnvironmentColumns} FROM environments WHERE id = $id";
                select.Parameters.AddWithValue("$id", environmentId);
                using var reader = select.ExecuteReader();
                if (!reader.Read()) throw new TinyPostException(ErrorCodes.EnvNotFound, "环境不存在");
                return EntityMapper.ReadEnvironment(reader);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbWriteFailed, "数据保存失败，请重试", ex);
        }
    }

    private static void ActivateInTransaction(SqliteConnection connection, SqliteTransaction transaction, long id)
    {
        using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "UPDATE environments SET is_active = 0";
            clear.ExecuteNonQuery();
        }
        using var set = connection.CreateCommand();
        set.Transaction = transaction;
        set.CommandText = "UPDATE environments SET is_active = 1 WHERE id = $id";
        set.Parameters.AddWithValue("$id", id);
        set.ExecuteNonQuery();
    }

    private static IReadOnlyList<EnvironmentInfo> ListInternal(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {EntityMapper.EnvironmentColumns} FROM environments ORDER BY id ASC";
        using var reader = command.ExecuteReader();
        var list = new List<EnvironmentInfo>();
        while (reader.Read())
        {
            list.Add(EntityMapper.ReadEnvironment(reader));
        }
        return list;
    }
}
