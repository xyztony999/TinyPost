using System.Text.Json;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;

namespace TinyPost.Core.Utilities;

/// <summary>Postman Collection v2.1 / Environment 解析（等价 postmanImport.ts）。</summary>
public static class PostmanParser
{
    /// <summary>解析 Postman Collection v2.1 JSON 文本。</summary>
    public static PostmanCollectionImport ParseCollection(string rawJson)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(rawJson ?? "");
        }
        catch (JsonException)
        {
            throw new TinyPostException(ErrorCodes.ImportInvalidJson, "不是有效的 JSON 文件");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new TinyPostException(ErrorCodes.ImportPostmanUnrecognized, "无法识别为 Postman Collection");
            }

            var hasInfo = root.TryGetProperty("info", out var infoEl) && infoEl.ValueKind != JsonValueKind.Null;
            var hasItemArray = root.TryGetProperty("item", out var itemEl) && itemEl.ValueKind == JsonValueKind.Array;
            var hasVariable = root.TryGetProperty("variable", out _);
            if (!hasInfo && !hasItemArray && !hasVariable)
            {
                throw new TinyPostException(ErrorCodes.ImportPostmanUnrecognized, "无法识别为 Postman Collection");
            }

            var schema = "";
            if (root.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object)
            {
                schema = JsonRead.StringProperty(info, "schema") ?? "";
            }
            if (schema.Contains("environment", StringComparison.Ordinal))
            {
                throw new TinyPostException(ErrorCodes.ImportPostmanIsEnvironment, "这是 Postman Environment 文件，请导入 Collection");
            }

            var collectionAuth = root.TryGetProperty("auth", out var authEl)
                ? AuthFromPostman(authEl)
                : new AuthConfig();
            var requests = new List<PostmanImportRequest>();
            if (root.TryGetProperty("item", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                WalkItems(items, "", collectionAuth, requests);
            }
            if (requests.Count == 0)
            {
                throw new TinyPostException(ErrorCodes.ImportPostmanEmpty, "Collection 中没有可导入的请求");
            }

            var variables = new List<VariableItem>();
            if (root.TryGetProperty("variable", out var vars) && vars.ValueKind == JsonValueKind.Array)
            {
                foreach (var v in vars.EnumerateArray())
                {
                    if (v.ValueKind != JsonValueKind.Object) continue;
                    if (!v.TryGetProperty("key", out var keyEl) || !JsonRead.IsTruthy(keyEl)) continue;
                    variables.Add(new VariableItem(JsonRead.JsString(keyEl), JsonRead.StrOrEmpty(v, "value")));
                }
            }

            var collectionName = "导入的 Collection";
            if (root.TryGetProperty("info", out var infoObj) && infoObj.ValueKind == JsonValueKind.Object)
            {
                var name = JsonRead.StringProperty(infoObj, "name")?.Trim();
                if (!string.IsNullOrEmpty(name)) collectionName = name;
            }
            return new PostmanCollectionImport(collectionName, requests, variables);
        }
    }

    /// <summary>解析 Postman Environment JSON 文本。</summary>
    public static PostmanEnvironmentImport ParseEnvironment(string rawJson)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(rawJson ?? "");
        }
        catch (JsonException)
        {
            throw new TinyPostException(ErrorCodes.ImportInvalidJson, "不是有效的 JSON 文件");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new TinyPostException(ErrorCodes.ImportPostmanEnvUnrecognized, "无法识别为 Postman Environment");
            }
            var schema = "";
            if (root.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object)
            {
                schema = JsonRead.StringProperty(info, "schema") ?? "";
            }
            var hasItemArray = root.TryGetProperty("item", out var itemEl) && itemEl.ValueKind == JsonValueKind.Array;
            if (schema.Contains("collection", StringComparison.Ordinal) || hasItemArray)
            {
                throw new TinyPostException(ErrorCodes.ImportPostmanEnvIsCollection, "这是 Postman Collection 文件，请作为集合导入");
            }
            if (!root.TryGetProperty("values", out var values) || values.ValueKind != JsonValueKind.Array)
            {
                throw new TinyPostException(ErrorCodes.ImportPostmanEnvUnrecognized, "无法识别为 Postman Environment");
            }

            var variables = new List<VariableItem>();
            foreach (var item in values.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                if (!item.TryGetProperty("key", out var keyEl) || !JsonRead.IsTruthy(keyEl)) continue;
                if (item.TryGetProperty("enabled", out var enabledEl) && enabledEl.ValueKind == JsonValueKind.False) continue;
                variables.Add(new VariableItem(JsonRead.JsString(keyEl), JsonRead.StrOrEmpty(item, "value")));
            }
            var name = "导入的环境";
            var rawName = JsonRead.StringProperty(root, "name")?.Trim();
            if (!string.IsNullOrEmpty(rawName)) name = rawName;
            return new PostmanEnvironmentImport(name, variables);
        }
    }

    private static AuthConfig AuthFromPostman(JsonElement auth)
    {
        if (auth.ValueKind != JsonValueKind.Object) return new AuthConfig();
        if (!JsonRead.HasNonNull(auth, "type", out var typeEl) || typeEl.ValueKind != JsonValueKind.String)
        {
            return new AuthConfig();
        }
        var type = (typeEl.GetString() ?? "").ToLowerInvariant();
        if (type == "bearer")
        {
            var token = FindAuthValue(auth, "bearer", "token") ?? FirstAuthValue(auth, "bearer") ?? "";
            return new AuthConfig { Type = AuthType.Bearer, BearerToken = token };
        }
        if (type == "basic")
        {
            var username = FindAuthValue(auth, "basic", "username") ?? "";
            var password = FindAuthValue(auth, "basic", "password") ?? "";
            return new AuthConfig { Type = AuthType.Basic, BasicUsername = username, BasicPassword = password };
        }
        if (type == "apikey")
        {
            var key = FindAuthValue(auth, "apikey", "key");
            if (string.IsNullOrEmpty(key)) key = "X-API-Key";
            var value = FindAuthValue(auth, "apikey", "value") ?? "";
            return new AuthConfig { Type = AuthType.ApiKey, ApiKeyKey = key, ApiKeyValue = value };
        }
        return new AuthConfig();
    }

    private static string? FindAuthValue(JsonElement auth, string group, string keyName)
    {
        if (!auth.TryGetProperty(group, out var arr) || arr.ValueKind != JsonValueKind.Array) return null;
        foreach (var entry in arr.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object) continue;
            if (JsonRead.StringProperty(entry, "key") == keyName)
            {
                if (entry.TryGetProperty("value", out var val) && JsonRead.IsTruthy(val)) return JsonRead.JsString(val);
                return null;
            }
        }
        return null;
    }

    private static string? FirstAuthValue(JsonElement auth, string group)
    {
        if (!auth.TryGetProperty(group, out var arr) || arr.ValueKind != JsonValueKind.Array) return null;
        foreach (var entry in arr.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object) continue;
            if (entry.TryGetProperty("value", out var val) && JsonRead.IsTruthy(val)) return JsonRead.JsString(val);
            return null;
        }
        return null;
    }

    private static void WalkItems(JsonElement items, string prefix, AuthConfig collectionAuth, List<PostmanImportRequest> output)
    {
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var rawName = JsonRead.StringProperty(item, "name")?.Trim();
            var name = string.IsNullOrEmpty(rawName) ? "未命名请求" : rawName;
            var pathName = prefix.Length > 0 ? $"{prefix} / {name}" : name;

            var hasChildItems = item.TryGetProperty("item", out var childItems) &&
                                childItems.ValueKind == JsonValueKind.Array &&
                                childItems.GetArrayLength() > 0;
            var hasRequest = item.TryGetProperty("request", out var requestEl) &&
                             requestEl.ValueKind != JsonValueKind.Null &&
                             requestEl.ValueKind != JsonValueKind.False;
            if (hasChildItems && !hasRequest)
            {
                WalkItems(childItems, pathName, collectionAuth, output);
                continue;
            }
            if (!hasRequest || requestEl.ValueKind != JsonValueKind.Object) continue;

            var req = requestEl;
            var headers = new List<HeaderItem>();
            if (req.TryGetProperty("header", out var headerEl) && headerEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var h in headerEl.EnumerateArray())
                {
                    if (h.ValueKind != JsonValueKind.Object) continue;
                    if (!h.TryGetProperty("key", out var keyEl) || !JsonRead.IsTruthy(keyEl)) continue;
                    var disabled = h.TryGetProperty("disabled", out var d) && JsonRead.IsTruthy(d);
                    headers.Add(new HeaderItem(
                        JsonRead.JsString(keyEl),
                        JsonRead.StrOrEmpty(h, "value"),
                        !disabled));
                }
            }

            var parsedBody = ReadBody(req);
            var methodUpperCase = "GET";
            var rawMethod = JsonRead.HasNonNull(req, "method", out var methodEl) && JsonRead.IsTruthy(methodEl)
                ? JsonRead.JsString(methodEl).ToUpperInvariant()
                : "GET";
            methodUpperCase = rawMethod;
            var parsedMethod = EnumText.ParseHttpMethod(methodUpperCase);
            if (parsedMethod == null)
            {
                throw new TinyPostException(ErrorCodes.ImportMethodUnsupported, $"不支持的方法：{methodUpperCase}");
            }

            var hasReqAuth = req.TryGetProperty("auth", out var reqAuthEl) &&
                             reqAuthEl.ValueKind != JsonValueKind.Null &&
                             reqAuthEl.ValueKind != JsonValueKind.False;
            var auth = hasReqAuth ? AuthFromPostman(reqAuthEl) : collectionAuth;
            string url = "";
            if (req.TryGetProperty("url", out var urlEl) && JsonRead.IsTruthy(urlEl))
            {
                url = ResolveUrl(urlEl);
            }

            output.Add(new PostmanImportRequest(
                pathName,
                parsedMethod.Value,
                url,
                headers,
                parsedBody.Body,
                auth,
                parsedBody.BodyMode,
                parsedBody.FormFields,
                parsedBody.UrlEncodedFields));
        }
    }

    private static string ResolveUrl(JsonElement url)
    {
        if (url.ValueKind == JsonValueKind.String) return url.GetString() ?? "";
        if (url.ValueKind != JsonValueKind.Object) return "";
        if (JsonRead.HasNonNull(url, "raw", out var rawEl) && JsonRead.IsTruthy(rawEl))
        {
            return JsonRead.JsString(rawEl);
        }
        var protocol = "http";
        if (url.TryGetProperty("protocol", out var p) && JsonRead.IsTruthy(p)) protocol = JsonRead.JsString(p);
        var hostParts = new List<string>();
        if (url.TryGetProperty("host", out var hostEl))
        {
            if (hostEl.ValueKind == JsonValueKind.Array)
            {
                hostParts.AddRange(hostEl.EnumerateArray().Select(JsonRead.JsString));
            }
            else if (JsonRead.IsTruthy(hostEl))
            {
                hostParts.Add(JsonRead.JsString(hostEl));
            }
        }
        var host = string.Join(".", hostParts);
        var pathParts = new List<string>();
        if (url.TryGetProperty("path", out var pathEl))
        {
            if (pathEl.ValueKind == JsonValueKind.Array)
            {
                pathParts.AddRange(pathEl.EnumerateArray().Select(JsonRead.JsString));
            }
            else if (pathEl.ValueKind == JsonValueKind.String)
            {
                pathParts.Add(pathEl.GetString() ?? "");
            }
        }
        var path = string.Join("/", pathParts
            .Select(p => (p ?? "").Trim('/'))
            .Where(p => p.Length > 0));
        var queryParts = new List<string>();
        if (url.TryGetProperty("query", out var queryEl) && queryEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var q in queryEl.EnumerateArray())
            {
                if (q.ValueKind != JsonValueKind.Object) continue;
                if (q.TryGetProperty("disabled", out var disabledEl) && JsonRead.IsTruthy(disabledEl)) continue;
                if (!q.TryGetProperty("key", out var keyEl) || !JsonRead.IsTruthy(keyEl)) continue;
                var key = JsUri.EncodeUriComponent(JsonRead.JsString(keyEl));
                var value = "";
                if (q.TryGetProperty("value", out var valueEl) && JsonRead.IsTruthy(valueEl))
                {
                    value = JsUri.EncodeUriComponent(JsonRead.JsString(valueEl));
                }
                queryParts.Add($"{key}={value}");
            }
        }
        var query = string.Join("&", queryParts);
        var baseUrl = host.Length > 0
            ? $"{protocol}://{host}{(path.Length > 0 ? "/" + path : "")}"
            : path;
        return query.Length > 0 ? $"{baseUrl}?{query}" : baseUrl;
    }

    private sealed record ParsedPostmanBody(
        string Body,
        BodyMode BodyMode,
        IReadOnlyList<FormField> FormFields,
        IReadOnlyList<UrlEncodedField> UrlEncodedFields);

    private static ParsedPostmanBody ReadBody(JsonElement req)
    {
        if (!req.TryGetProperty("body", out var body) || body.ValueKind != JsonValueKind.Object)
        {
            return new ParsedPostmanBody("", BodyMode.Raw, Array.Empty<FormField>(), Array.Empty<UrlEncodedField>());
        }
        var mode = (JsonRead.StringProperty(body, "mode") ?? "").ToLowerInvariant();
        if (mode == "urlencoded")
        {
            var fields = new List<UrlEncodedField>();
            if (body.TryGetProperty("urlencoded", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var field in arr.EnumerateArray())
                {
                    if (field.ValueKind != JsonValueKind.Object) continue;
                    if (!field.TryGetProperty("key", out var keyEl) || !JsonRead.IsTruthy(keyEl)) continue;
                    var disabled = field.TryGetProperty("disabled", out var d) && JsonRead.IsTruthy(d);
                    fields.Add(new UrlEncodedField(
                        JsonRead.JsString(keyEl),
                        JsonRead.StrOrEmpty(field, "value"),
                        !disabled));
                }
            }
            return new ParsedPostmanBody("", BodyMode.UrlEncoded, Array.Empty<FormField>(), fields);
        }
        if (mode == "formdata")
        {
            var fields = new List<FormField>();
            if (body.TryGetProperty("formdata", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var field in arr.EnumerateArray())
                {
                    if (field.ValueKind != JsonValueKind.Object) continue;
                    if (!field.TryGetProperty("key", out var keyEl) || !JsonRead.IsTruthy(keyEl)) continue;
                    var disabled = field.TryGetProperty("disabled", out var d) && JsonRead.IsTruthy(d);
                    var isFile = string.Equals(JsonRead.StringProperty(field, "type") ?? "", "file", StringComparison.OrdinalIgnoreCase);
                    fields.Add(new FormField(
                        JsonRead.JsString(keyEl),
                        isFile ? FormFieldType.File : FormFieldType.Text,
                        isFile ? "" : JsonRead.StrOrEmpty(field, "value"),
                        null,
                        null,
                        !disabled));
                }
            }
            return new ParsedPostmanBody("", BodyMode.FormData, fields, Array.Empty<UrlEncodedField>());
        }
        var raw = "";
        if (body.TryGetProperty("raw", out var rawEl) && JsonRead.IsTruthy(rawEl)) raw = JsonRead.JsString(rawEl);
        return new ParsedPostmanBody(raw, BodyMode.Raw, Array.Empty<FormField>(), Array.Empty<UrlEncodedField>());
    }
}
