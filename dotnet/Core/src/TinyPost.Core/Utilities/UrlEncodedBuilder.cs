using TinyPost.Core.Models;

namespace TinyPost.Core.Utilities;

/// <summary>urlencoded 编码、正文解析与 Content-Type 覆盖（等价 urlencoded.ts）。</summary>
public static class UrlEncodedBuilder
{
    /// <summary>按 `key=value&amp;...` 编码（空格编码为 `+`；空 key 只输出值）。</summary>
    public static string Encode(IEnumerable<UrlEncodedField>? fields)
    {
        return string.Join("&", (fields ?? Enumerable.Empty<UrlEncodedField>())
            .Where(field => field != null)
            .Select(field =>
            {
                if (string.IsNullOrEmpty(field.Key)) return EncodeFormComponent(field.Value);
                return $"{EncodeFormComponent(field.Key)}={EncodeFormComponent(field.Value)}";
            }));
    }

    /// <summary>仅把单行 `key=value` 正文还原为字段；其他内容返回 null。</summary>
    public static IReadOnlyList<UrlEncodedField>? ParseBody(string? body)
    {
        var trimmed = (body ?? "").Trim();
        if (trimmed.Length == 0) return null;
        if (trimmed.Contains('\r') || trimmed.Contains('\n')) return null;
        if (trimmed.StartsWith('{') || trimmed.StartsWith('[') || trimmed.StartsWith('<')) return null;
        if (!trimmed.Contains('=')) return null;

        var fields = new List<UrlEncodedField>();
        foreach (var pair in trimmed.Split('&'))
        {
            if (pair.Length == 0) continue;
            var eq = pair.IndexOf('=');
            var rawKey = eq < 0 ? pair : pair[..eq];
            var rawValue = eq < 0 ? "" : pair[(eq + 1)..];
            var key = JsUri.DecodeQueryPartLenient(rawKey);
            var value = JsUri.DecodeQueryPartLenient(rawValue);
            if (key.Length == 0) return null;
            fields.Add(new UrlEncodedField(key, value, true));
        }
        return fields.Count > 0 ? fields : null;
    }

    /// <summary>移除已有 Content-Type（大小写不敏感）并追加 `application/x-www-form-urlencoded`。</summary>
    public static IReadOnlyList<HeaderItem> ApplyContentType(IEnumerable<HeaderItem>? headers)
    {
        var next = (headers ?? Enumerable.Empty<HeaderItem>())
            .Where(header => header != null && !string.Equals((header.Key ?? "").Trim(), "content-type", StringComparison.OrdinalIgnoreCase))
            .ToList();
        next.Add(new HeaderItem("Content-Type", "application/x-www-form-urlencoded", true));
        return next;
    }

    private static string EncodeFormComponent(string? value)
    {
        return JsUri.EncodeUriComponent(value).Replace("%20", "+");
    }
}
