using System.Globalization;

namespace TinyPost.Core.Utilities;

/// <summary>字节大小格式化（B / KB / MB）。</summary>
public static class ByteSizeFormatter
{
    /// <summary>格式化字节数：负数返回 `0 B`，其余小于 1024 为 B、小于 1MB 为 KB、否则 MB（1 位小数）。</summary>
    public static string Format(long bytes)
    {
        if (bytes < 0) return "0 B";
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024L * 1024L)
        {
            return (bytes / 1024.0).ToString("F1", CultureInfo.InvariantCulture) + " KB";
        }
        return (bytes / (1024.0 * 1024.0)).ToString("F1", CultureInfo.InvariantCulture) + " MB";
    }
}
