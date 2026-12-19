using System.Text.Json;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.Core.Storage;

/// <summary>JSON 列（headers / response_headers / tls）的容错解析与序列化。</summary>
internal static class StorageJson
{
    /// <summary>解析 headers JSON 数组；损坏/非数组回退空列表。</summary>
    public static IReadOnlyList<HeaderItem> ParseHeaders(string? raw)
    {
        if (raw == null) return Array.Empty<HeaderItem>();
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array) return Array.Empty<HeaderItem>();
            var list = new List<HeaderItem>();
            foreach (var item in root.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                list.Add(new HeaderItem(
                    JsonRead.StrOrEmpty(item, "key"),
                    JsonRead.StrOrEmpty(item, "value"),
                    JsonRead.EnabledUnlessFalse(item)));
            }
            return list;
        }
        catch (JsonException)
        {
            return Array.Empty<HeaderItem>();
        }
    }

    /// <summary>序列化 headers JSON 数组。</summary>
    public static string SerializeHeaders(IEnumerable<HeaderItem>? headers)
    {
        var list = (headers ?? Enumerable.Empty<HeaderItem>()).Where(h => h != null).ToList();
        return JsonCodec.Serialize(list);
    }

    /// <summary>解析 response_headers JSON 对象；损坏/非对象/数组回退空字典。</summary>
    public static IReadOnlyDictionary<string, string> ParseResponseHeaders(string? raw)
    {
        if (raw == null) return new Dictionary<string, string>();
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return new Dictionary<string, string>();
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var prop in root.EnumerateObject())
            {
                dict[prop.Name] = JsonRead.JsString(prop.Value);
            }
            return dict;
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>();
        }
    }

    /// <summary>序列化 response_headers JSON 对象（保留原始键名）。</summary>
    public static string SerializeResponseHeaders(IReadOnlyDictionary<string, string>? headers)
    {
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        if (headers != null)
        {
            foreach (var pair in headers)
            {
                dict[pair.Key] = pair.Value ?? "";
            }
        }
        return JsonCodec.Serialize(dict);
    }

    /// <summary>解析 tls JSON 对象；损坏/非对象回退空路径。</summary>
    public static TlsConfig ParseTls(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return new TlsConfig();
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return new TlsConfig();
            return new TlsConfig(
                JsonRead.StrOrEmpty(root, "certPath"),
                JsonRead.StrOrEmpty(root, "keyPath"),
                JsonRead.StrOrEmpty(root, "caPath"));
        }
        catch (JsonException)
        {
            return new TlsConfig();
        }
    }

    /// <summary>解析 method 字段为 HttpMethod（未知回退 GET）。</summary>
    public static HttpMethod ParseMethod(string? raw) => EnumText.ParseHttpMethod(raw) ?? HttpMethod.GET;
}
