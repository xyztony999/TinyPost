using Microsoft.Data.Sqlite;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.Core.Storage;

/// <summary>SQLite 行 → DTO 映射（JSON 列损坏回退默认）。</summary>
internal static class EntityMapper
{
    public const string EnvironmentColumns = "id, name, variables, is_active, created_at, tls, cookies";

    public const string RequestColumns =
        "id, collection_id, name, method, url, headers, body, auth, query, meta, sort_order, created_at";

    public const string HistoryColumns =
        "id, method, url, request_headers, request_body, status, response_headers, response_body, duration_ms, created_at, auth, query, meta";

    public static EnvironmentInfo ReadEnvironment(SqliteDataReader reader)
    {
        var id = reader.GetInt64(0);
        var name = reader.GetString(1);
        var variablesRaw = reader.IsDBNull(2) ? "[]" : reader.GetString(2);
        var isActive = !reader.IsDBNull(3) && reader.GetInt64(3) == 1;
        var createdAt = reader.IsDBNull(4) ? "" : reader.GetString(4);
        var tlsRaw = reader.IsDBNull(5) ? "{}" : reader.GetString(5);
        var cookiesRaw = reader.IsDBNull(6) ? "" : reader.GetString(6);
        return new EnvironmentInfo(
            id,
            name,
            VariablesCodec.ParseJson(variablesRaw),
            StorageJson.ParseTls(tlsRaw),
            CookieJarCodec.ParseJson(cookiesRaw),
            isActive,
            createdAt);
    }

    public static SavedRequest ReadSavedRequest(SqliteDataReader reader)
    {
        var id = reader.GetInt64(0);
        long? collectionId = reader.IsDBNull(1) ? null : reader.GetInt64(1);
        var name = reader.GetString(2);
        var method = StorageJson.ParseMethod(reader.GetString(3));
        var url = reader.GetString(4);
        var headers = StorageJson.ParseHeaders(reader.IsDBNull(5) ? "[]" : reader.GetString(5));
        var body = reader.IsDBNull(6) ? "" : reader.GetString(6);
        var auth = AuthApplier.ParseJson(reader.IsDBNull(7) ? null : reader.GetString(7));
        var query = QueryBuilder.ParseStoredQuery(reader.IsDBNull(8) ? "[]" : reader.GetString(8));
        var meta = RequestMetaCodec.Parse(reader.IsDBNull(9) ? "{}" : reader.GetString(9));
        var sortOrder = reader.IsDBNull(10) ? 0 : reader.GetInt32(10);
        var createdAt = reader.IsDBNull(11) ? "" : reader.GetString(11);
        return new SavedRequest(id, collectionId, name, method, url, headers, body, auth, query, meta, sortOrder, createdAt);
    }

    public static HistoryEntry ReadHistory(SqliteDataReader reader)
    {
        var id = reader.GetInt64(0);
        var method = StorageJson.ParseMethod(reader.GetString(1));
        var url = reader.GetString(2);
        var headers = StorageJson.ParseHeaders(reader.IsDBNull(3) ? "[]" : reader.GetString(3));
        var requestBody = reader.IsDBNull(4) ? "" : reader.GetString(4);
        int? status = reader.IsDBNull(5) ? null : reader.GetInt32(5);
        var responseHeaders = StorageJson.ParseResponseHeaders(reader.IsDBNull(6) ? "{}" : reader.GetString(6));
        var responseBody = reader.IsDBNull(7) ? "" : reader.GetString(7);
        long? durationMs = reader.IsDBNull(8) ? null : reader.GetInt64(8);
        var createdAt = reader.IsDBNull(9) ? "" : reader.GetString(9);
        var auth = AuthApplier.ParseJson(reader.IsDBNull(10) ? null : reader.GetString(10));
        var query = QueryBuilder.ParseStoredQuery(reader.IsDBNull(11) ? "[]" : reader.GetString(11));
        var meta = RequestMetaCodec.Parse(reader.IsDBNull(12) ? "{}" : reader.GetString(12));
        return new HistoryEntry(
            id,
            method,
            url,
            headers,
            requestBody,
            auth,
            query,
            meta,
            status,
            responseHeaders,
            responseBody,
            durationMs,
            createdAt);
    }
}
