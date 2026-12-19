using System.Text.Json;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;

namespace TinyPost.Core.ImportExport;

/// <summary>便携 JSON 文档（PORTABLE_VERSION = 1）解析与字段校验（行为等价 src/shared/portable.ts）。</summary>
internal static class PortableCodec
{
    public const int PortableVersion = 1;
    public const string KindCollection = "tinypost.collection";
    public const string KindEnvironment = "tinypost.environment";
    public const string KindBackup = "tinypost.backup";

    public static ParsedImport Parse(string raw)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(raw ?? "");
        }
        catch (JsonException)
        {
            throw new TinyPostException(ErrorCodes.ImportPortableInvalidJson, "不是有效的 JSON");
        }

        using (doc)
        {
            var row = AsObject(doc.RootElement, "文件");
            ReadVersion(row);
            if (!row.TryGetProperty("kind", out var kindEl) || kindEl.ValueKind != JsonValueKind.String)
            {
                throw new TinyPostException(ErrorCodes.ImportPortableKindUnknown, "无法识别的 kind");
            }
            var kind = kindEl.GetString();
            if (kind == KindCollection)
            {
                var name = RequiredString(row, "name", "集合缺少名称");
                if (!row.TryGetProperty("requests", out var requestsEl) || requestsEl.ValueKind != JsonValueKind.Array)
                {
                    throw FieldError("集合的 requests 必须是数组");
                }
                var requests = new List<PortableRequest>();
                var index = 0;
                foreach (var item in requestsEl.EnumerateArray())
                {
                    requests.Add(ReadRequest(item, index));
                    index++;
                }
                return new ParsedPortableCollection(new PortableCollection(PortableVersion, KindCollection, name.Trim(), requests));
            }
            if (kind == KindEnvironment)
            {
                var name = RequiredString(row, "name", "环境缺少名称");
                var variables = ReadVariables(GetProp(row, "variables"), "环境");
                var tls = ReadTls(GetProp(row, "tls"), "环境");
                var cookies = ReadCookies(GetProp(row, "cookies"), "环境");
                return new ParsedPortableEnvironment(new PortableEnvironment(PortableVersion, KindEnvironment, name.Trim(), variables, tls, cookies));
            }
            if (kind == KindBackup)
            {
                if (!row.TryGetProperty("collections", out var collectionsEl) || collectionsEl.ValueKind != JsonValueKind.Array)
                {
                    throw FieldError("备份的 collections 必须是数组");
                }
                if (!row.TryGetProperty("environments", out var environmentsEl) || environmentsEl.ValueKind != JsonValueKind.Array)
                {
                    throw FieldError("备份的 environments 必须是数组");
                }

                var collections = new List<PortableBackupCollection>();
                var collectionIndex = 0;
                foreach (var item in collectionsEl.EnumerateArray())
                {
                    collectionIndex++;
                    var collection = AsObject(item, $"备份集合 #{collectionIndex}");
                    var name = RequiredString(collection, "name", $"备份集合 #{collectionIndex} 缺少名称");
                    if (!collection.TryGetProperty("requests", out var reqs) || reqs.ValueKind != JsonValueKind.Array)
                    {
                        throw FieldError($"备份集合「{name}」的 requests 必须是数组");
                    }
                    var requests = new List<PortableRequest>();
                    var reqIndex = 0;
                    foreach (var req in reqs.EnumerateArray())
                    {
                        requests.Add(ReadRequest(req, reqIndex));
                        reqIndex++;
                    }
                    collections.Add(new PortableBackupCollection(name.Trim(), requests));
                }

                var environments = new List<PortableBackupEnvironment>();
                var envIndex = 0;
                foreach (var item in environmentsEl.EnumerateArray())
                {
                    envIndex++;
                    var env = AsObject(item, $"备份环境 #{envIndex}");
                    var name = RequiredString(env, "name", $"备份环境 #{envIndex} 缺少名称");
                    var label = $"备份环境「{name}」";
                    var variables = ReadVariables(GetProp(env, "variables"), label);
                    var isActive = env.TryGetProperty("isActive", out var activeEl) && activeEl.ValueKind == JsonValueKind.True;
                    var tls = ReadTls(GetProp(env, "tls"), label);
                    var cookies = ReadCookies(GetProp(env, "cookies"), label);
                    environments.Add(new PortableBackupEnvironment(name.Trim(), variables, isActive, tls, cookies));
                }

                var settings = ReadSettings(GetProp(row, "settings"));
                return new ParsedPortableBackup(new PortableBackup(PortableVersion, KindBackup, collections, environments, settings));
            }
            throw new TinyPostException(ErrorCodes.ImportPortableKindUnknown, "无法识别的 kind");
        }
    }

    private static void ReadVersion(JsonElement row)
    {
        if (!row.TryGetProperty("version", out var versionEl) || versionEl.ValueKind == JsonValueKind.Null)
        {
            throw new TinyPostException(ErrorCodes.ImportPortableVersionMissing, "缺少 version");
        }
        if (!(versionEl.ValueKind == JsonValueKind.Number &&
              versionEl.TryGetDouble(out var versionNumber) &&
              versionNumber == PortableVersion))
        {
            throw new TinyPostException(
                ErrorCodes.ImportPortableVersionUnsupported,
                $"不支持的文件版本：{JsonRead.JsString(versionEl)}（当前仅支持 {PortableVersion}）");
        }
    }

    private static PortableRequest ReadRequest(JsonElement value, int index)
    {
        var label = $"请求 #{index + 1}";
        var row = AsObject(value, label);
        var name = RequiredString(row, "name", $"{label}缺少名称");
        var named = $"请求「{name}」";
        var methodText = RequiredString(row, "method", $"{named}缺少方法").Trim();
        if (!row.TryGetProperty("url", out var urlEl) || urlEl.ValueKind != JsonValueKind.String)
        {
            throw FieldError($"{named}缺少 URL");
        }
        if (row.TryGetProperty("body", out var bodyEl) &&
            bodyEl.ValueKind != JsonValueKind.Null &&
            bodyEl.ValueKind != JsonValueKind.String)
        {
            throw FieldError($"{named}的 body 必须是字符串");
        }
        var bodyModeText = "";
        if (row.TryGetProperty("bodyMode", out var bodyModeEl) && bodyModeEl.ValueKind != JsonValueKind.Null)
        {
            if (bodyModeEl.ValueKind != JsonValueKind.String)
            {
                throw FieldError($"{named}的 bodyMode 无效");
            }
            bodyModeText = bodyModeEl.GetString() ?? "";
            if (bodyModeText != "raw" && bodyModeText != "form-data" && bodyModeText != "urlencoded")
            {
                throw FieldError($"{named}的 bodyMode 无效");
            }
        }
        var bodyMode = bodyModeText switch
        {
            "form-data" => BodyMode.FormData,
            "urlencoded" => BodyMode.UrlEncoded,
            _ => BodyMode.Raw,
        };
        var method = EnumTextBridge.ParseHttpMethod(methodText);
        if (method == null)
        {
            throw new TinyPostException(ErrorCodes.ImportMethodUnsupported, $"不支持的方法：{methodText}");
        }
        var runEnabled = !(row.TryGetProperty("runEnabled", out var runEl) && runEl.ValueKind == JsonValueKind.False);
        return new PortableRequest(
            name.Trim(),
            method.Value,
            urlEl.GetString() ?? "",
            ReadHeaders(GetProp(row, "headers"), named),
            bodyEl.ValueKind == JsonValueKind.String ? bodyEl.GetString() ?? "" : "",
            ReadAuth(GetProp(row, "auth"), named),
            ReadQuery(GetProp(row, "query"), named),
            bodyMode,
            ReadFormFields(GetProp(row, "formFields"), named),
            ReadUrlEncodedFields(GetProp(row, "urlencodedFields"), named),
            ReadExtractors(GetProp(row, "extractors"), named),
            runEnabled);
    }

    private static IReadOnlyList<HeaderItem> ReadHeaders(JsonElement? value, string label)
    {
        if (value == null || value.Value.ValueKind == JsonValueKind.Null) return Array.Empty<HeaderItem>();
        if (value.Value.ValueKind != JsonValueKind.Array) throw FieldError($"{label}的 headers 必须是数组");
        var list = new List<HeaderItem>();
        var index = 0;
        foreach (var item in value.Value.EnumerateArray())
        {
            index++;
            var row = AsObject(item, $"{label}的请求头 #{index}");
            if (!row.TryGetProperty("key", out var keyEl) || keyEl.ValueKind != JsonValueKind.String)
            {
                throw FieldError($"{label}的请求头 #{index} 缺少 key");
            }
            list.Add(new HeaderItem(
                keyEl.GetString() ?? "",
                JsonRead.StrOrEmpty(row, "value"),
                JsonRead.EnabledUnlessFalse(row)));
        }
        return list;
    }

    private static IReadOnlyList<QueryItem> ReadQuery(JsonElement? value, string label)
    {
        if (value == null || value.Value.ValueKind == JsonValueKind.Null) return Array.Empty<QueryItem>();
        if (value.Value.ValueKind != JsonValueKind.Array) throw FieldError($"{label}的 query 必须是数组");
        var list = new List<QueryItem>();
        var index = 0;
        foreach (var item in value.Value.EnumerateArray())
        {
            index++;
            var row = AsObject(item, $"{label}的查询参数 #{index}");
            if (!row.TryGetProperty("key", out var keyEl) || keyEl.ValueKind != JsonValueKind.String)
            {
                throw FieldError($"{label}的查询参数 #{index} 缺少 key");
            }
            list.Add(new QueryItem(
                keyEl.GetString() ?? "",
                JsonRead.StrOrEmpty(row, "value"),
                JsonRead.EnabledUnlessFalse(row)));
        }
        return list;
    }

    private static AuthConfig ReadAuth(JsonElement? value, string label)
    {
        if (value == null || value.Value.ValueKind == JsonValueKind.Null) return new AuthConfig();
        var row = AsObject(value.Value, $"{label}的 auth");
        var typeText = JsonRead.StringProperty(row, "type");
        var type = typeText switch
        {
            "none" => AuthType.None,
            "bearer" => AuthType.Bearer,
            "basic" => AuthType.Basic,
            "apikey" => AuthType.ApiKey,
            _ => (AuthType?)null,
        };
        if (type == null) throw FieldError($"{label}的 auth.type 无效");
        return new AuthConfig
        {
            Type = type.Value,
            BearerToken = OptionalString(row, "bearerToken"),
            BasicUsername = OptionalString(row, "basicUsername"),
            BasicPassword = OptionalString(row, "basicPassword"),
            ApiKeyKey = OptionalString(row, "apiKeyKey"),
            ApiKeyValue = OptionalString(row, "apiKeyValue"),
        };
    }

    private static IReadOnlyList<FormField> ReadFormFields(JsonElement? value, string label)
    {
        if (value == null || value.Value.ValueKind == JsonValueKind.Null) return Array.Empty<FormField>();
        if (value.Value.ValueKind != JsonValueKind.Array) throw FieldError($"{label}的 formFields 必须是数组");
        var list = new List<FormField>();
        var index = 0;
        foreach (var item in value.Value.EnumerateArray())
        {
            index++;
            var row = AsObject(item, $"{label}的表单字段 #{index}");
            string? typeText = null;
            if (row.TryGetProperty("type", out var typeEl) && typeEl.ValueKind != JsonValueKind.Null)
            {
                if (typeEl.ValueKind == JsonValueKind.String)
                {
                    typeText = typeEl.GetString();
                }
                if (typeEl.ValueKind != JsonValueKind.String || (typeText != "text" && typeText != "file"))
                {
                    throw FieldError($"{label}的表单字段 #{index} type 无效");
                }
            }
            list.Add(new FormField(
                JsonRead.StrOrEmpty(row, "key"),
                typeText == "file" ? FormFieldType.File : FormFieldType.Text,
                JsonRead.StrOrEmpty(row, "value"),
                OptionalString(row, "fileName"),
                OptionalString(row, "contentType"),
                JsonRead.EnabledUnlessFalse(row)));
        }
        return list;
    }

    private static IReadOnlyList<UrlEncodedField> ReadUrlEncodedFields(JsonElement? value, string label)
    {
        if (value == null || value.Value.ValueKind == JsonValueKind.Null) return Array.Empty<UrlEncodedField>();
        if (value.Value.ValueKind != JsonValueKind.Array) throw FieldError($"{label}的 urlencodedFields 必须是数组");
        var list = new List<UrlEncodedField>();
        var index = 0;
        foreach (var item in value.Value.EnumerateArray())
        {
            index++;
            var row = AsObject(item, $"{label}的 urlencoded 字段 #{index}");
            list.Add(new UrlEncodedField(
                JsonRead.StrOrEmpty(row, "key"),
                JsonRead.StrOrEmpty(row, "value"),
                JsonRead.EnabledUnlessFalse(row)));
        }
        return list;
    }

    private static IReadOnlyList<ExtractRule> ReadExtractors(JsonElement? value, string label)
    {
        if (value == null || value.Value.ValueKind == JsonValueKind.Null) return Array.Empty<ExtractRule>();
        if (value.Value.ValueKind != JsonValueKind.Array) throw FieldError($"{label}的 extractors 必须是数组");
        var list = new List<ExtractRule>();
        var index = 0;
        foreach (var item in value.Value.EnumerateArray())
        {
            index++;
            var row = AsObject(item, $"{label}的提取规则 #{index}");
            list.Add(new ExtractRule(
                JsonRead.StrOrEmpty(row, "path"),
                JsonRead.StrOrEmpty(row, "variable"),
                JsonRead.EnabledUnlessFalse(row)));
        }
        return list;
    }

    private static IReadOnlyList<VariableItem> ReadVariables(JsonElement? value, string label)
    {
        if (value == null || value.Value.ValueKind != JsonValueKind.Array)
        {
            throw FieldError($"{label}的 variables 必须是数组");
        }
        var list = new List<VariableItem>();
        var index = 0;
        foreach (var item in value.Value.EnumerateArray())
        {
            index++;
            var row = AsObject(item, $"{label}的变量 #{index}");
            if (!row.TryGetProperty("key", out var keyEl) || keyEl.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(keyEl.GetString()))
            {
                throw FieldError($"{label}的变量 #{index} 缺少 key");
            }
            list.Add(new VariableItem(keyEl.GetString() ?? "", JsonRead.StrOrEmpty(row, "value")));
        }
        return list;
    }

    private static TlsConfig ReadTls(JsonElement? value, string label)
    {
        if (value == null || value.Value.ValueKind == JsonValueKind.Null) return new TlsConfig();
        var row = AsObject(value.Value, $"{label}的 tls");
        return new TlsConfig(
            JsonRead.StrOrEmpty(row, "certPath"),
            JsonRead.StrOrEmpty(row, "keyPath"),
            JsonRead.StrOrEmpty(row, "caPath"));
    }

    private static CookieJar ReadCookies(JsonElement? value, string label)
    {
        if (value == null || value.Value.ValueKind == JsonValueKind.Null) return new CookieJar(true, Array.Empty<StoredCookie>());
        var row = AsObject(value.Value, $"{label}的 cookies");
        var items = new List<StoredCookie>();
        if (row.TryGetProperty("items", out var itemsEl) && itemsEl.ValueKind != JsonValueKind.Null)
        {
            if (itemsEl.ValueKind != JsonValueKind.Array) throw FieldError($"{label}的 cookies.items 必须是数组");
            var index = 0;
            foreach (var item in itemsEl.EnumerateArray())
            {
                index++;
                var cookie = AsObject(item, $"{label}的 Cookie #{index}");
                if (!cookie.TryGetProperty("name", out var nameEl) || nameEl.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(nameEl.GetString()))
                {
                    throw FieldError($"{label}的 Cookie #{index} 缺少 name");
                }
                long? expires = null;
                if (cookie.TryGetProperty("expires", out var expiresEl) &&
                    expiresEl.ValueKind == JsonValueKind.Number &&
                    expiresEl.TryGetDouble(out var expiresD))
                {
                    expires = (long)expiresD;
                }
                var pathText = JsonRead.HasNonNull(cookie, "path", out var pathEl) ? JsonRead.JsString(pathEl) : "/";
                if (pathText.Length == 0) pathText = "/";
                items.Add(new StoredCookie(
                    (nameEl.GetString() ?? "").Trim(),
                    JsonRead.StrOrEmpty(cookie, "value"),
                    JsonRead.StrOrEmpty(cookie, "domain").Trim().ToLowerInvariant(),
                    pathText,
                    expires,
                    cookie.TryGetProperty("secure", out var secureEl) && secureEl.ValueKind == JsonValueKind.True,
                    !(cookie.TryGetProperty("hostOnly", out var hostOnlyEl) && hostOnlyEl.ValueKind == JsonValueKind.False)));
            }
        }
        var enabled = !(row.TryGetProperty("enabled", out var enabledEl) && enabledEl.ValueKind == JsonValueKind.False);
        return new CookieJar(enabled, items);
    }

    private static AppSettings? ReadSettings(JsonElement? value)
    {
        if (value == null || value.Value.ValueKind == JsonValueKind.Null) return null;
        var row = AsObject(value.Value, "settings");
        if (!row.TryGetProperty("timeoutMs", out var timeoutEl) ||
            timeoutEl.ValueKind != JsonValueKind.Number ||
            !timeoutEl.TryGetDouble(out var timeout) ||
            !(timeout >= 1000) ||
            timeout > int.MaxValue)
        {
            throw FieldError("settings.timeoutMs 无效");
        }
        if (!row.TryGetProperty("insecure", out var insecureEl) ||
            (insecureEl.ValueKind != JsonValueKind.True && insecureEl.ValueKind != JsonValueKind.False))
        {
            throw FieldError("settings.insecure 无效");
        }
        if (!row.TryGetProperty("followRedirects", out var followEl) ||
            (followEl.ValueKind != JsonValueKind.True && followEl.ValueKind != JsonValueKind.False))
        {
            throw FieldError("settings.followRedirects 无效");
        }
        return new AppSettings(
            (int)timeout,
            insecureEl.ValueKind == JsonValueKind.True,
            followEl.ValueKind == JsonValueKind.True);
    }

    private static JsonElement AsObject(JsonElement value, string label)
    {
        if (value.ValueKind != JsonValueKind.Object) throw FieldError($"{label}必须是对象");
        return value;
    }

    private static string RequiredString(JsonElement row, string propertyName, string message)
    {
        if (!row.TryGetProperty(propertyName, out var value) || value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw FieldError(message);
        }
        return value.GetString() ?? "";
    }

    private static JsonElement? GetProp(JsonElement row, string name)
    {
        return row.TryGetProperty(name, out var value) ? value : null;
    }

    private static string? OptionalString(JsonElement row, string name)
    {
        if (row.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null)
        {
            return JsonRead.JsString(value);
        }
        return null;
    }

    private static TinyPostException FieldError(string message) =>
        new(ErrorCodes.ImportPortableFieldInvalid, message);
}

/// <summary>便携解析器访问内部枚举文本映射的桥接。</summary>
internal static class EnumTextBridge
{
    public static HttpMethod? ParseHttpMethod(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return Enum.TryParse<HttpMethod>(text, ignoreCase: true, out var method) && Enum.IsDefined(method)
            ? method
            : null;
    }
}
