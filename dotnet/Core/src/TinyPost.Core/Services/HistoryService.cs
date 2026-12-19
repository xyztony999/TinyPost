using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;
using TinyPost.Core.Utilities;

namespace TinyPost.Core.Services;

/// <summary>历史服务实现：不可变仅 INSERT（INV-03）、列表倒序、物理清空。</summary>
internal sealed class HistoryService : IHistoryService
{
    private readonly Database _db;

    public HistoryService(Database db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<HistoryEntry>> ListAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        if (limit < 1) return Array.Empty<HistoryEntry>();
        try
        {
            return _db.Read(connection =>
            {
                using var command = connection.CreateCommand();
                command.CommandText =
                    $"SELECT {EntityMapper.HistoryColumns} FROM request_history ORDER BY id DESC LIMIT $limit";
                command.Parameters.AddWithValue("$limit", limit);
                using var reader = command.ExecuteReader();
                var list = new List<HistoryEntry>();
                while (reader.Read())
                {
                    list.Add(EntityMapper.ReadHistory(reader));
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

    public async Task<long> AppendAsync(HistoryAppendInput input, CancellationToken cancellationToken = default)
    {
        var entry = await AppendEntryAsync(input, cancellationToken).ConfigureAwait(false);
        return entry.Id;
    }

    /// <summary>追加历史并回读完整 DTO（执行编排内部使用）。</summary>
    internal async Task<HistoryEntry> AppendEntryAsync(HistoryAppendInput input, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        if (input == null) throw new TinyPostException(ErrorCodes.HistorySaveFailed, "历史记录保存失败");
        var response = input.Response ?? new HttpResponsePayload();
        var responseBody = response.Binary
            ? ContentTypeHelper.BinaryHistoryNote(response.ContentType, response.SizeBytes ?? 0)
            : response.Body ?? "";
        var requestHeadersJson = StorageJson.SerializeHeaders(input.RequestHeaders);
        var authJson = AuthApplier.Serialize(input.Auth);
        var queryJson = QueryBuilder.SerializeQuery(input.Query);
        var metaJson = RequestMetaCodec.Serialize(input.Meta);
        var responseHeadersJson = StorageJson.SerializeResponseHeaders(response.Headers);

        long id;
        try
        {
            id = await _db.WriteAsync((connection, transaction) =>
            {
                using var insert = connection.CreateCommand();
                insert.Transaction = transaction;
                insert.CommandText =
                    "INSERT INTO request_history (method, url, request_headers, request_body, status, response_headers, " +
                    "response_body, duration_ms, auth, query, meta) " +
                    "VALUES ($method, $url, $headers, $body, $status, $responseHeaders, $responseBody, $duration, $auth, $query, $meta)";
                insert.Parameters.AddWithValue("$method", input.Method.ToString());
                insert.Parameters.AddWithValue("$url", input.Url ?? "");
                insert.Parameters.AddWithValue("$headers", requestHeadersJson);
                insert.Parameters.AddWithValue("$body", input.RequestBody ?? "");
                insert.Parameters.AddWithValue("$status", response.Status);
                insert.Parameters.AddWithValue("$responseHeaders", responseHeadersJson);
                insert.Parameters.AddWithValue("$responseBody", responseBody);
                insert.Parameters.AddWithValue("$duration", response.DurationMs);
                insert.Parameters.AddWithValue("$auth", authJson);
                insert.Parameters.AddWithValue("$query", queryJson);
                insert.Parameters.AddWithValue("$meta", metaJson);
                insert.ExecuteNonQuery();
                using var lastId = connection.CreateCommand();
                lastId.Transaction = transaction;
                lastId.CommandText = "SELECT last_insert_rowid()";
                return Convert.ToInt64(lastId.ExecuteScalar());
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.HistorySaveFailed, "历史记录保存失败", ex);
        }

        try
        {
            return _db.Read(connection =>
            {
                using var select = connection.CreateCommand();
                select.CommandText = $"SELECT {EntityMapper.HistoryColumns} FROM request_history WHERE id = $id";
                select.Parameters.AddWithValue("$id", id);
                using var reader = select.ExecuteReader();
                if (!reader.Read())
                {
                    throw new TinyPostException(ErrorCodes.DbReadFailed, "数据读取失败，请重试");
                }
                return EntityMapper.ReadHistory(reader);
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

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        _db.EnsureInitialized();
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await _db.WriteAsync<object?>((connection, transaction) =>
            {
                using var delete = connection.CreateCommand();
                delete.Transaction = transaction;
                delete.CommandText = "DELETE FROM request_history";
                delete.ExecuteNonQuery();
                return null;
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (TinyPostException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new TinyPostException(ErrorCodes.DbWriteFailed, "数据保存失败，请重试", ex);
        }
    }
}
