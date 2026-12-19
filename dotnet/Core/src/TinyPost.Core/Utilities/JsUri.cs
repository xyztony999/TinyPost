using System.Text;

namespace TinyPost.Core.Utilities;

/// <summary>与 JavaScript encodeURIComponent / decodeURIComponent 语义一致的 URI 编解码辅助。</summary>
internal static class JsUri
{
    private const string Unreserved = "-_.!~*'()";

    /// <summary>等价于 JS encodeURIComponent（不编码 A-Z a-z 0-9 - _ . ! ~ * ' ( )）。</summary>
    public static string EncodeUriComponent(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var sb = new StringBuilder(value.Length + 16);
        var bytes = Encoding.UTF8.GetBytes(value);
        foreach (var b in bytes)
        {
            var ch = (char)b;
            if ((b >= 'A' && b <= 'Z') || (b >= 'a' && b <= 'z') || (b >= '0' && b <= '9') ||
                Unreserved.IndexOf(ch) >= 0)
            {
                sb.Append(ch);
            }
            else
            {
                sb.Append('%');
                sb.Append(b.ToString("X2"));
            }
        }
        return sb.ToString();
    }

    /// <summary>尝试按 decodeURIComponent 语义解码（%XX 序列严格校验，非法或非法 UTF-8 返回 false）。</summary>
    public static bool TryDecodeUriComponent(string? input, out string decoded)
    {
        input ??= "";
        using var ms = new MemoryStream();
        var strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (c == '%')
            {
                if (i + 2 >= input.Length || !IsHex(input[i + 1]) || !IsHex(input[i + 2]))
                {
                    decoded = input;
                    return false;
                }
                ms.WriteByte((byte)((HexValue(input[i + 1]) << 4) | HexValue(input[i + 2])));
                i += 2;
                continue;
            }
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 >= input.Length || !char.IsLowSurrogate(input[i + 1]))
                {
                    decoded = input;
                    return false;
                }
                var bytes = strictUtf8.GetBytes(input.Substring(i, 2));
                ms.Write(bytes, 0, bytes.Length);
                i += 1;
                continue;
            }
            if (char.IsLowSurrogate(c))
            {
                decoded = input;
                return false;
            }
            var single = strictUtf8.GetBytes(c.ToString());
            ms.Write(single, 0, single.Length);
        }
        try
        {
            decoded = strictUtf8.GetString(ms.ToArray());
            return true;
        }
        catch (DecoderFallbackException)
        {
            decoded = input;
            return false;
        }
    }

    /// <summary>query 片段解码：`+` → 空格，解码失败时返回原串。</summary>
    public static string DecodeQueryPart(string part)
    {
        var replaced = part.Replace('+', ' ');
        return TryDecodeUriComponent(replaced, out var decoded) ? decoded : part;
    }

    /// <summary>URLSearchParams 风格的宽松解码：`+` → 空格，非法 % 序列按字面保留、非法 UTF-8 用替换字符。</summary>
    public static string DecodeQueryPartLenient(string part)
    {
        var input = (part ?? "").Replace('+', ' ');
        using var ms = new MemoryStream();
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (c == '%' && i + 2 < input.Length && IsHex(input[i + 1]) && IsHex(input[i + 2]))
            {
                ms.WriteByte((byte)((HexValue(input[i + 1]) << 4) | HexValue(input[i + 2])));
                i += 2;
                continue;
            }
            if (char.IsHighSurrogate(c) && i + 1 < input.Length && char.IsLowSurrogate(input[i + 1]))
            {
                var bytes = utf8.GetBytes(input.Substring(i, 2));
                ms.Write(bytes, 0, bytes.Length);
                i += 1;
                continue;
            }
            var single = utf8.GetBytes(c.ToString());
            ms.Write(single, 0, single.Length);
        }
        return utf8.GetString(ms.ToArray());
    }

    private static bool IsHex(char c) =>
        (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

    private static int HexValue(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        _ => c - 'A' + 10,
    };
}
