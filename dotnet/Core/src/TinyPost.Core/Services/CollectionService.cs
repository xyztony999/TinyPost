using Microsoft.Data.Sqlite;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;
using TinyPost.Core.Utilities;

namespace TinyPost.Core.Services;

/// <summary>集合与请求项服务实现：级联删除、排序连续无重复、复制插入（INV-02/04/05）。</summary>
internal sealed class CollectionService : ICollectionService
{
    private readonly Database _db;

    public CollectionService(Database db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CollectionInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return _db.Read(connection =>
            {
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT id, name, created_at FROM collections ORDER BY id DESC";
                using var reader = command.ExecuteReader();
                var list = new List<CollectionInfo>();
                while (reader.Read())
                {
                    list.Add(new CollectionInfo(
                        reader.GetInt64(0),
                        reader.GetString(1),
                        reader.IsDBNull(2) ? "" : reader.GetString(2)));
                }
                return list;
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

    public async Task<CollectionInfo> CreateAsync(string name, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        var trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
        {
            throw new TinyPostException(ErrorCodes.CollectionNameRequired, "集合名称不能为空");
        }
        try
        {
            return await _db.WriteAsync((connection, transaction) =>
            {
                long id;
                using (var insert = connection.CreateCommand())
                {
                    insert.Transaction = transaction;
                    insert.CommandText = "INSERT INTO collections (name) VALUES ($name)";
                    insert.Parameters.AddWithValue("$name", trimmed);
                    insert.ExecuteNonQuery();
                }
                using (var lastId = connection.CreateCommand())
                {
                    lastId.Transaction = transaction;
                    lastId.CommandText = "SELECT last_insert_rowid()";
                    id = Convert.ToInt64(lastId.ExecuteScalar());
                }
                using var select = connection.CreateCommand();
                select.Transaction = transaction;
                select.CommandText = "SELECT name, created_at FROM collections WHERE id = $id";
                select.Parameters.AddWithValue("$id", id);
                using var reader = select.ExecuteReader();
                reader.Read();
                return new CollectionInfo(id, reader.GetString(0), reader.IsDBNull(1) ? "" : reader.GetString(1));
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

    public async Task RenameAsync(long id, string name, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        var trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
        {
            throw new TinyPostException(ErrorCodes.CollectionNameRequired, "集合名称不能为空");
        }
        try
        {
            await _db.WriteAsync<object?>((connection, transaction) =>
            {
                EnsureCollectionExists(connection, transaction, id);
                using var update = connection.CreateCommand();
                update.Transaction = transaction;
                update.CommandText = "UPDATE collections SET name = $name WHERE id = $id";
                update.Parameters.AddWithValue("$name", trimmed);
                update.Parameters.AddWithValue("$id", id);
                update.ExecuteNonQuery();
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

    public async Task DeleteAsync(long id, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await _db.WriteAsync<object?>((connection, transaction) =>
            {
                EnsureCollectionExists(connection, transaction, id);
                using (var deleteRequests = connection.CreateCommand())
                {
                    deleteRequests.Transaction = transaction;
                    deleteRequests.CommandText = "DELETE FROM saved_requests WHERE collection_id = $id";
                    deleteRequests.Parameters.AddWithValue("$id", id);
                    deleteRequests.ExecuteNonQuery();
                }
                using var deleteCollection = connection.CreateCommand();
                deleteCollection.Transaction = transaction;
                deleteCollection.CommandText = "DELETE FROM collections WHERE id = $id";
                deleteCollection.Parameters.AddWithValue("$id", id);
                deleteCollection.ExecuteNonQuery();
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

    public async Task<IReadOnlyList<SavedRequest>> ListRequestsAsync(long? collectionId = null, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return _db.Read(connection =>
            {
                using var command = connection.CreateCommand();
                command.CommandText = collectionId.HasValue
                    ? $"SELECT {EntityMapper.RequestColumns} FROM saved_requests WHERE collection_id = $cid ORDER BY sort_order ASC, id ASC"
                    : $"SELECT {EntityMapper.RequestColumns} FROM saved_requests ORDER BY sort_order ASC, id ASC";
                if (collectionId.HasValue) command.Parameters.AddWithValue("$cid", collectionId.Value);
                using var reader = command.ExecuteReader();
                var list = new List<SavedRequest>();
                while (reader.Read())
                {
                    list.Add(EntityMapper.ReadSavedRequest(reader));
                }
                return list;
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

    public async Task<SavedRequest> SaveRequestAsync(SaveRequestInput input, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        input ??= new SaveRequestInput();
        var name = (input.Name ?? "").Trim();
        if (name.Length == 0)
        {
            throw new TinyPostException(ErrorCodes.RequestItemNameRequired, "请求名称不能为空");
        }

        var headersJson = StorageJson.SerializeHeaders(
            (input.Headers ?? Array.Empty<HeaderItem>())
                .Where(header => header != null && !string.IsNullOrWhiteSpace(header.Key)));
        var authJson = AuthApplier.Serialize(input.Auth);
        var queryJson = QueryBuilder.SerializeQuery(input.Query);
        var metaJson = RequestMetaCodec.Serialize(input.Meta);
        var method = input.Method.ToString();
        var url = input.Url ?? "";
        var body = input.Body ?? "";

        try
        {
            return await _db.WriteAsync((connection, transaction) =>
            {
                EnsureCollectionExists(connection, transaction, input.CollectionId);
                long id;
                if (input.Id.HasValue)
                {
                    id = input.Id.Value;
                    using (var exists = connection.CreateCommand())
                    {
                        exists.Transaction = transaction;
                        exists.CommandText = "SELECT COUNT(*) FROM saved_requests WHERE id = $id";
                        exists.Parameters.AddWithValue("$id", id);
                        if (Convert.ToInt64(exists.ExecuteScalar()) == 0)
                        {
                            throw new TinyPostException(ErrorCodes.RequestItemNotFound, "目标请求项不存在");
                        }
                    }
                    using var update = connection.CreateCommand();
                    update.Transaction = transaction;
                    update.CommandText =
                        "UPDATE saved_requests SET collection_id = $cid, name = $name, method = $method, url = $url, " +
                        "headers = $headers, body = $body, auth = $auth, query = $query, meta = $meta WHERE id = $id";
                    update.Parameters.AddWithValue("$cid", input.CollectionId);
                    update.Parameters.AddWithValue("$name", name);
                    update.Parameters.AddWithValue("$method", method);
                    update.Parameters.AddWithValue("$url", url);
                    update.Parameters.AddWithValue("$headers", headersJson);
                    update.Parameters.AddWithValue("$body", body);
                    update.Parameters.AddWithValue("$auth", authJson);
                    update.Parameters.AddWithValue("$query", queryJson);
                    update.Parameters.AddWithValue("$meta", metaJson);
                    update.Parameters.AddWithValue("$id", id);
                    update.ExecuteNonQuery();
                }
                else
                {
                    var sortOrder = NextSortOrder(connection, transaction, input.CollectionId);
                    using (var insert = connection.CreateCommand())
                    {
                        insert.Transaction = transaction;
                        insert.CommandText =
                            "INSERT INTO saved_requests (collection_id, name, method, url, headers, body, auth, query, meta, sort_order) " +
                            "VALUES ($cid, $name, $method, $url, $headers, $body, $auth, $query, $meta, $sortOrder)";
                        insert.Parameters.AddWithValue("$cid", input.CollectionId);
                        insert.Parameters.AddWithValue("$name", name);
                        insert.Parameters.AddWithValue("$method", method);
                        insert.Parameters.AddWithValue("$url", url);
                        insert.Parameters.AddWithValue("$headers", headersJson);
                        insert.Parameters.AddWithValue("$body", body);
                        insert.Parameters.AddWithValue("$auth", authJson);
                        insert.Parameters.AddWithValue("$query", queryJson);
                        insert.Parameters.AddWithValue("$meta", metaJson);
                        insert.Parameters.AddWithValue("$sortOrder", sortOrder);
                        insert.ExecuteNonQuery();
                    }
                    using (var lastId = connection.CreateCommand())
                    {
                        lastId.Transaction = transaction;
                        lastId.CommandText = "SELECT last_insert_rowid()";
                        id = Convert.ToInt64(lastId.ExecuteScalar());
                    }
                    if (input.InsertAfterId.HasValue)
                    {
                        var siblings = new List<long>();
                        using (var select = connection.CreateCommand())
                        {
                            select.Transaction = transaction;
                            select.CommandText =
                                "SELECT id FROM saved_requests WHERE collection_id = $cid AND id <> $id ORDER BY sort_order ASC, id ASC";
                            select.Parameters.AddWithValue("$cid", input.CollectionId);
                            select.Parameters.AddWithValue("$id", id);
                            using var reader = select.ExecuteReader();
                            while (reader.Read()) siblings.Add(reader.GetInt64(0));
                        }
                        var ordered = RequestOrder.InsertIdAfter(siblings, input.InsertAfterId.Value, id);
                        WriteSortOrder(connection, transaction, input.CollectionId, ordered);
                    }
                }
                return ReadRequest(connection, transaction, id);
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

    public async Task RenameRequestAsync(long id, string name, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        var trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
        {
            throw new TinyPostException(ErrorCodes.RequestItemNameRequired, "请求名称不能为空");
        }
        try
        {
            await _db.WriteAsync<object?>((connection, transaction) =>
            {
                EnsureRequestExists(connection, transaction, id);
                using var update = connection.CreateCommand();
                update.Transaction = transaction;
                update.CommandText = "UPDATE saved_requests SET name = $name WHERE id = $id";
                update.Parameters.AddWithValue("$name", trimmed);
                update.Parameters.AddWithValue("$id", id);
                update.ExecuteNonQuery();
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

    public async Task DeleteRequestAsync(long id, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await _db.WriteAsync<object?>((connection, transaction) =>
            {
                EnsureRequestExists(connection, transaction, id);
                using var delete = connection.CreateCommand();
                delete.Transaction = transaction;
                delete.CommandText = "DELETE FROM saved_requests WHERE id = $id";
                delete.Parameters.AddWithValue("$id", id);
                delete.ExecuteNonQuery();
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

    public async Task ReorderRequestsAsync(long collectionId, IReadOnlyList<long> orderedIds, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        orderedIds ??= Array.Empty<long>();
        if (orderedIds.Count == 0) return;
        try
        {
            await _db.WriteAsync<object?>((connection, transaction) =>
            {
                var existing = new List<long>();
                using (var select = connection.CreateCommand())
                {
                    select.Transaction = transaction;
                    select.CommandText = "SELECT id FROM saved_requests WHERE collection_id = $cid";
                    select.Parameters.AddWithValue("$cid", collectionId);
                    using var reader = select.ExecuteReader();
                    while (reader.Read()) existing.Add(reader.GetInt64(0));
                }
                var orderedSet = new HashSet<long>(orderedIds);
                if (existing.Count != orderedIds.Count ||
                    orderedSet.Count != orderedIds.Count ||
                    !orderedSet.SetEquals(existing))
                {
                    throw new TinyPostException(ErrorCodes.RequestReorderMismatch, "orderedIds 与集合内请求项不一致");
                }
                WriteSortOrder(connection, transaction, collectionId, orderedIds);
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

    private static void EnsureCollectionExists(SqliteConnection connection, SqliteTransaction transaction, long id)
    {
        using var check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = "SELECT COUNT(*) FROM collections WHERE id = $id";
        check.Parameters.AddWithValue("$id", id);
        if (Convert.ToInt64(check.ExecuteScalar()) == 0)
        {
            throw new TinyPostException(ErrorCodes.CollectionNotFound, "目标集合不存在");
        }
    }

    private static void EnsureRequestExists(SqliteConnection connection, SqliteTransaction transaction, long id)
    {
        using var check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = "SELECT COUNT(*) FROM saved_requests WHERE id = $id";
        check.Parameters.AddWithValue("$id", id);
        if (Convert.ToInt64(check.ExecuteScalar()) == 0)
        {
            throw new TinyPostException(ErrorCodes.RequestItemNotFound, "目标请求项不存在");
        }
    }

    private static int NextSortOrder(SqliteConnection connection, SqliteTransaction transaction, long collectionId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT MAX(sort_order) FROM saved_requests WHERE collection_id = $cid";
        command.Parameters.AddWithValue("$cid", collectionId);
        var scalar = command.ExecuteScalar();
        if (scalar == null || scalar is DBNull) return 0;
        return Convert.ToInt32(scalar) + 1;
    }

    private static void WriteSortOrder(SqliteConnection connection, SqliteTransaction transaction, long collectionId, IReadOnlyList<long> orderedIds)
    {
        for (var index = 0; index < orderedIds.Count; index++)
        {
            using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = "UPDATE saved_requests SET sort_order = $order WHERE id = $id AND collection_id = $cid";
            update.Parameters.AddWithValue("$order", index);
            update.Parameters.AddWithValue("$id", orderedIds[index]);
            update.Parameters.AddWithValue("$cid", collectionId);
            update.ExecuteNonQuery();
        }
    }

    private static SavedRequest ReadRequest(SqliteConnection connection, SqliteTransaction transaction, long id)
    {
        using var select = connection.CreateCommand();
        select.Transaction = transaction;
        select.CommandText = $"SELECT {EntityMapper.RequestColumns} FROM saved_requests WHERE id = $id";
        select.Parameters.AddWithValue("$id", id);
        using var reader = select.ExecuteReader();
        if (!reader.Read())
        {
            throw new TinyPostException(ErrorCodes.RequestItemNotFound, "目标请求项不存在");
        }
        return EntityMapper.ReadSavedRequest(reader);
    }
}
