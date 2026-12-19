using System.Text;
using System.Text.Json;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;

namespace TinyPost.Core.Utilities;

/// <summary>认证头应用与 auth JSON 解析（等价 auth.ts）。</summary>
public static class AuthApplier
{
    /// <summary>按认证配置覆盖请求头（同名头大小写不敏感替换）。</summary>
    public static IReadOnlyList<HeaderItem> Apply(
        IReadOnlyList<HeaderItem> headers,
        AuthConfig auth,
        IReadOnlyDictionary<string, string> variables)
    {
        var next = headers.ToList();
        if (auth == null) return next;
        switch (auth.Type)
        {
            case AuthType.Bearer:
            {
                var token = VariableRenderer.Render(auth.BearerToken ?? "", variables).Trim();
                if (token.Length > 0)
                {
                    next = UpsertHeader(next, "Authorization", $"Bearer {token}");
                }
                break;
            }
            case AuthType.Basic:
            {
                var username = VariableRenderer.Render(auth.BasicUsername ?? "", variables);
                var password = VariableRenderer.Render(auth.BasicPassword ?? "", variables);
                var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
                next = UpsertHeader(next, "Authorization", $"Basic {encoded}");
                break;
            }
            case AuthType.ApiKey:
            {
                var key = VariableRenderer.Render(auth.ApiKeyKey ?? "", variables).Trim();
                if (key.Length == 0) key = "X-API-Key";
                var value = VariableRenderer.Render(auth.ApiKeyValue ?? "", variables);
                if (!string.IsNullOrEmpty(value))
                {
                    next = UpsertHeader(next, key, value);
                }
                break;
            }
        }
        return next;
    }

    private static List<HeaderItem> UpsertHeader(List<HeaderItem> headers, string key, string value)
    {
        var lower = key.ToLowerInvariant();
        var next = headers
            .Where(h => (h.Key ?? "").Trim().ToLowerInvariant() != lower)
            .ToList();
        next.Add(new HeaderItem(key, value, true));
        return next;
    }

    /// <summary>解析 auth JSON 列；损坏或无 type 时回退 `{type:none}`。</summary>
    public static AuthConfig ParseJson(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return new AuthConfig();
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return new AuthConfig();
            if (!root.TryGetProperty("type", out var typeEl) || typeEl.ValueKind != JsonValueKind.String)
            {
                return new AuthConfig();
            }
            var parsedType = EnumText.ParseAuthType(typeEl.GetString());
            if (parsedType == null) return new AuthConfig();
            return new AuthConfig
            {
                Type = parsedType.Value,
                BearerToken = OptionalString(root, "bearerToken"),
                BasicUsername = OptionalString(root, "basicUsername"),
                BasicPassword = OptionalString(root, "basicPassword"),
                ApiKeyKey = OptionalString(root, "apiKeyKey"),
                ApiKeyValue = OptionalString(root, "apiKeyValue"),
            };
        }
        catch (JsonException)
        {
            return new AuthConfig();
        }
    }

    private static string? OptionalString(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null)
        {
            return JsonRead.JsString(value);
        }
        return null;
    }

    /// <summary>序列化认证配置为持久化 JSON（省略 null 可选字段）。</summary>
    public static string Serialize(AuthConfig? auth)
    {
        return JsonCodec.Serialize(auth ?? new AuthConfig());
    }
}
