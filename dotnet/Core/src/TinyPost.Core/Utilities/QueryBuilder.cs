using System.Text.Json;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;

namespace TinyPost.Core.Utilities;

/// <summary>URL 拆分、查询串解析/构造/合并与查询 JSON 编解码（等价 query.ts）。</summary>
public static class QueryBuilder
{
    /// <summary>拆分 URL 为 base / query / hash。</summary>
    public static SplitUrlResult SplitUrl(string? url)
    {
        url ??= "";
        var hash = "";
        var rest = url;
        var hashIdx = url.IndexOf('#');
        if (hashIdx >= 0)
        {
            hash = url[hashIdx..];
            rest = url[..hashIdx];
        }
        var qIdx = rest.IndexOf('?');
        if (qIdx < 0) return new SplitUrlResult(rest, "", hash);
        return new SplitUrlResult(rest[..qIdx], rest[(qIdx + 1)..], hash);
    }

    /// <summary>解析查询串（按 &amp; 拆分、首 = 分键值、+ 转空格并解码，全部启用）。</summary>
    public static IReadOnlyList<QueryItem> ParseQuery(string? query)
    {
        if (string.IsNullOrEmpty(query)) return Array.Empty<QueryItem>();
        var result = new List<QueryItem>();
        foreach (var pair in query.Split('&'))
        {
            if (pair.Length == 0) continue;
            var eq = pair.IndexOf('=');
            if (eq < 0)
            {
                result.Add(new QueryItem(JsUri.DecodeQueryPart(pair), "", true));
                continue;
            }
            result.Add(new QueryItem(
                JsUri.DecodeQueryPart(pair[..eq]),
                JsUri.DecodeQueryPart(pair[(eq + 1)..]),
                true));
        }
        return result;
    }

    /// <summary>从 URL 查询串生成参数列表，并在末尾追加一个空行。</summary>
    public static IReadOnlyList<QueryItem> QueryFromUrl(string? url)
    {
        var parsed = ParseQuery(SplitUrl(url).Query);
        var result = parsed.ToList();
        result.Add(new QueryItem("", "", true));
        return result;
    }

    /// <summary>过滤中间空行并在末尾保证一个空行。</summary>
    public static IReadOnlyList<QueryItem> WithTrailingEmpty(IEnumerable<QueryItem>? items)
    {
        var list = items?.ToList() ?? new List<QueryItem>();
        var next = new List<QueryItem>();
        for (var i = 0; i < list.Count; i++)
        {
            var item = list[i];
            var isLast = i == list.Count - 1;
            if (IsFilled(item) || !item.Enabled || isLast) next.Add(item);
        }
        var last = next.Count > 0 ? next[^1] : null;
        if (last == null || IsFilled(last) || !last.Enabled)
        {
            next.Add(new QueryItem("", "", true));
        }
        return next;
    }

    private static bool IsFilled(QueryItem item) =>
        !string.IsNullOrEmpty(item.Key) || !string.IsNullOrEmpty(item.Value);

    /// <summary>按启用且 key 非空的参数构造 URL；包含 `{{` 或 `}}` 的片段不编码。</summary>
    public static string BuildUrl(string? url, IEnumerable<QueryItem>? parameters)
    {
        var split = SplitUrl(url);
        var qs = string.Join("&", (parameters ?? Enumerable.Empty<QueryItem>())
            .Where(item => item != null && item.Enabled && !string.IsNullOrWhiteSpace(item.Key))
            .Select(item =>
            {
                var key = EncodePart(item.Key.Trim());
                var value = EncodePart(item.Value ?? "");
                return $"{key}={value}";
            }));
        return $"{split.Base}{(qs.Length > 0 ? "?" + qs : "")}{split.Hash}";
    }

    /// <summary>以 URL 查询串为准合并参数，保留 previous 中被禁用且 URL 未出现的 key；末尾补空行。</summary>
    public static IReadOnlyList<QueryItem> MergeQueryFromUrl(string? url, IEnumerable<QueryItem>? previous)
    {
        var parsed = ParseQuery(SplitUrl(url).Query);
        var parsedKeys = new HashSet<string>(parsed.Select(item => item.Key), StringComparer.Ordinal);
        var disabled = (previous ?? Enumerable.Empty<QueryItem>())
            .Where(item => item != null && !item.Enabled && !string.IsNullOrWhiteSpace(item.Key) && !parsedKeys.Contains(item.Key));
        var merged = parsed.Concat(disabled).ToList();
        return WithTrailingEmpty(merged);
    }

    /// <summary>解析 query JSON 数组；空 / `[]` / 损坏 / 非数组返回 null；非空结果补空行。</summary>
    public static IReadOnlyList<QueryItem>? ParseQueryJson(string? raw)
    {
        if (string.IsNullOrEmpty(raw) || raw == "[]") return null;
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array) return null;
            var items = new List<QueryItem>();
            foreach (var item in root.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                items.Add(new QueryItem(
                    JsonRead.StrOrEmpty(item, "key"),
                    JsonRead.StrOrEmpty(item, "value"),
                    JsonRead.EnabledUnlessFalse(item)));
            }
            if (items.Count == 0) return null;
            return WithTrailingEmpty(items);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>序列化查询参数 JSON（过滤空行：`key.trim() || value || enabled === false`）。</summary>
    public static string SerializeQuery(IEnumerable<QueryItem>? items)
    {
        var list = (items ?? Enumerable.Empty<QueryItem>())
            .Where(item => item != null && (item.Key.Trim().Length > 0 || !string.IsNullOrEmpty(item.Value) || !item.Enabled))
            .ToList();
        return JsonCodec.Serialize(list);
    }

    /// <summary>解析数据库 query 列（不做空行补全，损坏/非数组回退空列表）。</summary>
    internal static IReadOnlyList<QueryItem> ParseStoredQuery(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return Array.Empty<QueryItem>();
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array) return Array.Empty<QueryItem>();
            var items = new List<QueryItem>();
            foreach (var item in root.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                items.Add(new QueryItem(
                    JsonRead.StrOrEmpty(item, "key"),
                    JsonRead.StrOrEmpty(item, "value"),
                    JsonRead.EnabledUnlessFalse(item)));
            }
            return items;
        }
        catch (JsonException)
        {
            return Array.Empty<QueryItem>();
        }
    }

    private static string EncodePart(string part)
    {
        var shouldEncode = !part.Contains("{{", StringComparison.Ordinal) && !part.Contains("}}", StringComparison.Ordinal);
        return shouldEncode ? JsUri.EncodeUriComponent(part) : part;
    }
}
