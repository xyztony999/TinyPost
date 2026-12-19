using System.Security.Cryptography;
using System.Text;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;

namespace TinyPost.Core.Utilities;

/// <summary>multipart/form-data 请求体构造与 Content-Type 覆盖（等价 multipart.ts）。</summary>
public static class MultipartBuilder
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false);

    /// <summary>构造 multipart 请求体；boundary 缺省随机生成（冲突时重试至多 4 次）。</summary>
    public static MultipartBuild Build(IReadOnlyList<MultipartPart> parts, string? preferredBoundary = null)
    {
        parts ??= Array.Empty<MultipartPart>();
        var boundary = string.IsNullOrEmpty(preferredBoundary) ? RandomBoundary() : preferredBoundary;
        if (string.IsNullOrEmpty(preferredBoundary))
        {
            for (var attempt = 0; attempt < 4 && PartsContain(parts, boundary); attempt++)
            {
                boundary = RandomBoundary();
            }
        }
        if (PartsContain(parts, boundary))
        {
            throw new TinyPostException(ErrorCodes.RequestMultipartBoundaryConflict, "multipart boundary 与内容冲突");
        }

        using var stream = new MemoryStream();
        void Push(string text)
        {
            var bytes = Utf8.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }

        foreach (var part in parts)
        {
            if (string.IsNullOrEmpty(part.Name))
            {
                throw new TinyPostException(ErrorCodes.RequestMultipartFieldNameEmpty, "multipart 字段名为空");
            }
            Push($"--{boundary}\r\n");
            var name = EscapeDisposition(part.Name);
            if (part.FileName != null)
            {
                var filename = EscapeDisposition(part.FileName);
                Push($"Content-Disposition: form-data; name=\"{name}\"; filename=\"{filename}\"\r\n");
                var contentType = string.IsNullOrEmpty(part.ContentType) ? "application/octet-stream" : part.ContentType;
                Push($"Content-Type: {contentType}\r\n\r\n");
            }
            else
            {
                Push($"Content-Disposition: form-data; name=\"{name}\"\r\n\r\n");
            }
            stream.Write(part.Data, 0, part.Data.Length);
            Push("\r\n");
        }
        Push($"--{boundary}--\r\n");

        return new MultipartBuild
        {
            Body = stream.ToArray(),
            ContentType = $"multipart/form-data; boundary={boundary}",
            Boundary = boundary,
        };
    }

    /// <summary>移除已有 Content-Type（大小写不敏感）并追加新值。</summary>
    public static IReadOnlyList<HeaderItem> ApplyContentType(IEnumerable<HeaderItem>? headers, string contentType)
    {
        var next = (headers ?? Enumerable.Empty<HeaderItem>())
            .Where(header => header != null && !string.Equals((header.Key ?? "").Trim(), "content-type", StringComparison.OrdinalIgnoreCase))
            .ToList();
        next.Add(new HeaderItem("Content-Type", contentType, true));
        return next;
    }

    /// <summary>转义 Content-Disposition 引号值：去掉 CR/LF，双引号替换为 %22。</summary>
    public static string EscapeDisposition(string? value)
    {
        return (value ?? "").Replace("\r", "").Replace("\n", "").Replace("\"", "%22");
    }

    private static string RandomBoundary()
    {
        var bytes = RandomNumberGenerator.GetBytes(12);
        return "TinyPost" + Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool PartsContain(IReadOnlyList<MultipartPart> parts, string boundary)
    {
        var needle = Utf8.GetBytes(boundary);
        foreach (var part in parts)
        {
            if ((part.Name ?? "").Contains(boundary, StringComparison.Ordinal)) return true;
            if ((part.FileName ?? "").Contains(boundary, StringComparison.Ordinal)) return true;
            if (ContainsBytes(part.Data, needle)) return true;
        }
        return false;
    }

    private static bool ContainsBytes(byte[] haystack, byte[] needle)
    {
        if (needle.Length == 0 || needle.Length > haystack.Length) return false;
        for (var i = 0; i <= haystack.Length - needle.Length; i++)
        {
            var matched = true;
            for (var j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    matched = false;
                    break;
                }
            }
            if (matched) return true;
        }
        return false;
    }
}
