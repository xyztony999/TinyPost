using TinyPost.Core.Models;

namespace TinyPost.Core.Utilities;

/// <summary>文本搜索与偏移定位（大小写不敏感、不重叠匹配）。</summary>
public static class TextSearch
{
    /// <summary>查找 query 在 text 中的全部命中区间；query 为空返回空列表。</summary>
    public static IReadOnlyList<TextSpan> FindSpans(string? text, string? query)
    {
        if (string.IsNullOrEmpty(query) || string.IsNullOrEmpty(text)) return Array.Empty<TextSpan>();
        var haystack = text.ToLowerInvariant();
        var needle = query.ToLowerInvariant();
        if (needle.Length == 0) return Array.Empty<TextSpan>();
        var spans = new List<TextSpan>();
        var cursor = 0;
        while (cursor <= haystack.Length - needle.Length)
        {
            var found = haystack.IndexOf(needle, cursor, StringComparison.Ordinal);
            if (found < 0) break;
            spans.Add(new TextSpan(found, found + needle.Length));
            cursor = found + needle.Length;
        }
        return spans;
    }

    /// <summary>把字符偏移转换为 0 基行列（越界钳制）。</summary>
    public static TextPos IndexToPos(string? text, int offset)
    {
        text ??= "";
        var end = Math.Max(0, Math.Min(offset, text.Length));
        var line = 0;
        var lineStart = 0;
        for (var i = 0; i < end; i++)
        {
            if (text[i] == '\n')
            {
                line += 1;
                lineStart = i + 1;
            }
        }
        return new TextPos(line, end - lineStart);
    }
}
