using TinyPost.Core.Models;

namespace TinyPost.Core.Utilities;

/// <summary>Content-Type 媒体类型判定、响应类型推断与文件名扩展名映射（等价 contentType.ts）。</summary>
public static class ContentTypeHelper
{
    private static readonly Dictionary<string, string> Extensions = new(StringComparer.Ordinal)
    {
        ["application/pdf"] = "pdf",
        ["application/zip"] = "zip",
        ["application/gzip"] = "gz",
        ["application/octet-stream"] = "bin",
        ["image/png"] = "png",
        ["image/jpeg"] = "jpg",
        ["image/gif"] = "gif",
        ["image/webp"] = "webp",
        ["image/svg+xml"] = "svg",
        ["application/vnd.ms-excel"] = "xls",
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] = "xlsx",
        ["application/msword"] = "doc",
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] = "docx",
    };

    /// <summary>取 `;` 前媒体类型并 trim 小写；null 返回空串。</summary>
    public static string GetMediaType(string? contentType)
    {
        if (string.IsNullOrEmpty(contentType)) return "";
        var semi = contentType.IndexOf(';');
        var part = semi >= 0 ? contentType[..semi] : contentType;
        return part.Trim().ToLowerInvariant();
    }

    /// <summary>判断响应是否按文本处理（空 Content-Type 也视为文本）。</summary>
    public static bool IsTextContentType(string? contentType)
    {
        var type = GetMediaType(contentType);
        if (type.Length == 0) return true;
        if (type.StartsWith("text/", StringComparison.Ordinal)) return true;
        if (type == "application/json" || type.EndsWith("+json", StringComparison.Ordinal)) return true;
        if (type == "application/xml" || type == "application/xhtml+xml" || type.EndsWith("+xml", StringComparison.Ordinal)) return true;
        if (type == "application/javascript" || type == "application/x-javascript") return true;
        if (type == "application/x-www-form-urlencoded") return true;
        if (type == "application/graphql" || type == "application/graphql-response+json") return true;
        return false;
    }

    /// <summary>按 Content-Type 推断响应体类型。</summary>
    public static ResponseBodyKind GetBodyKind(string? contentType)
    {
        var type = GetMediaType(contentType);
        if (type == "application/json" || type.EndsWith("+json", StringComparison.Ordinal)) return ResponseBodyKind.Json;
        if (type == "application/xml" || type == "text/xml" || type == "application/xhtml+xml" || type.EndsWith("+xml", StringComparison.Ordinal))
        {
            return ResponseBodyKind.Xml;
        }
        if (type == "text/html") return ResponseBodyKind.Html;
        return IsTextContentType(contentType) ? ResponseBodyKind.Text : ResponseBodyKind.Binary;
    }

    /// <summary>按 Content-Type 给出保存响应时的扩展名（不包含点）。</summary>
    public static string ExtensionForContentType(string? contentType)
    {
        var type = GetMediaType(contentType);
        if (Extensions.TryGetValue(type, out var ext)) return ext;
        if (type.StartsWith("image/", StringComparison.Ordinal))
        {
            var subtype = type["image/".Length..].Replace("+xml", "");
            return subtype.Length == 0 ? "bin" : subtype;
        }
        return "bin";
    }

    /// <summary>二进制响应写入历史时的占位说明。</summary>
    public static string BinaryHistoryNote(string? contentType, long sizeBytes)
    {
        var type = GetMediaType(contentType);
        if (type.Length == 0) type = "application/octet-stream";
        return $"[二进制响应 {type}，{sizeBytes} 字节]";
    }
}
