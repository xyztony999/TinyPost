using System.Globalization;
using System.Text.Json;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;

namespace TinyPost.Core.Utilities;

/// <summary>Cookie 罐编解码、Set-Cookie 合并与请求 Cookie 头匹配（等价 cookies.ts）。</summary>
public static class CookieJarCodec
{
    /// <summary>创建启用且无条目的空罐。</summary>
    public static CookieJar Empty() => new(true, Array.Empty<StoredCookie>());

    /// <summary>解析 cookies JSON；损坏/非对象回退空罐；过滤空 name 条目并规范化字段。</summary>
    public static CookieJar ParseJson(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return Empty();
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Empty();
            var items = new List<StoredCookie>();
            if (root.TryGetProperty("items", out var itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in itemsEl.EnumerateArray())
                {
                    var cookie = AsStoredCookie(item);
                    if (!string.IsNullOrEmpty(cookie.Name)) items.Add(cookie);
                }
            }
            var enabled = !(root.TryGetProperty("enabled", out var enabledEl) && enabledEl.ValueKind == JsonValueKind.False);
            return new CookieJar(enabled, items);
        }
        catch (JsonException)
        {
            return Empty();
        }
    }

    private static StoredCookie AsStoredCookie(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return new StoredCookie("", "", "", "/", null, false, true);
        }
        long? expires = null;
        if (value.TryGetProperty("expires", out var expiresEl) &&
            expiresEl.ValueKind == JsonValueKind.Number &&
            expiresEl.TryGetDouble(out var expiresD) &&
            double.IsFinite(expiresD))
        {
            expires = (long)expiresD;
        }
        var path = "";
        if (JsonRead.HasNonNull(value, "path", out var pathEl))
        {
            path = JsonRead.JsString(pathEl);
        }
        else
        {
            path = "/";
        }
        if (path.Length == 0) path = "/";
        return new StoredCookie(
            JsonRead.StrOrEmpty(value, "name").Trim(),
            JsonRead.StrOrEmpty(value, "value"),
            JsonRead.StrOrEmpty(value, "domain").Trim().ToLowerInvariant(),
            path,
            expires,
            value.TryGetProperty("secure", out var secureEl) && secureEl.ValueKind == JsonValueKind.True,
            !(value.TryGetProperty("hostOnly", out var hostEl) && hostEl.ValueKind == JsonValueKind.False));
    }

    /// <summary>序列化 Cookie 罐（过滤 name 为空白的条目）。</summary>
    public static string Serialize(CookieJar jar)
    {
        jar ??= Empty();
        var items = jar.Items.Where(item => item != null && !string.IsNullOrWhiteSpace(item.Name)).ToList();
        var payload = new
        {
            enabled = jar.Enabled,
            items,
        };
        return JsonCodec.Serialize(payload);
    }

    /// <summary>解析单个 Set-Cookie 行并合并进 Cookie 罐（身份：name + hostOnly/domain + path；写入后清理过期）。</summary>
    public static CookieJar ApplySetCookie(CookieJar jar, string line, string requestUrl, DateTimeOffset? now = null)
    {
        jar ??= Empty();
        if (!jar.Enabled) return jar;
        var nowMs = now?.ToUnixTimeMilliseconds() ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var parsed = ReadSetCookie(line ?? "", requestUrl ?? "", nowMs);
        if (parsed == null) return jar;
        var items = jar.Items
            .Where(item => item != null && CookieKey(item) != CookieKey(parsed.Value.Identity))
            .ToList();
        if (parsed.Value.Cookie != null) items.Add(parsed.Value.Cookie);
        return new CookieJar(jar.Enabled, DropExpired(items, nowMs));
    }

    /// <summary>依次合并多条 Set-Cookie 事件。</summary>
    public static CookieJar MergeSetCookies(CookieJar jar, IReadOnlyList<SetCookieEvent>? events, DateTimeOffset? now = null)
    {
        jar ??= Empty();
        if (events == null) return jar;
        var nowMs = now?.ToUnixTimeMilliseconds() ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var current = jar;
        foreach (var ev in events)
        {
            if (ev == null) continue;
            current = ApplySetCookie(current, ev.Line, ev.Url, DateTimeOffset.FromUnixTimeMilliseconds(nowMs));
        }
        return current;
    }

    /// <summary>按 URL 匹配 Cookie 并生成 Cookie 请求头值（path 长度降序、name 升序）。</summary>
    public static string BuildCookieHeader(CookieJar jar, string requestUrl, DateTimeOffset? now = null)
    {
        if (jar == null || !jar.Enabled) return "";
        if (!Uri.TryCreate(requestUrl ?? "", UriKind.Absolute, out var url)) return "";
        var nowMs = now?.ToUnixTimeMilliseconds() ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var https = string.Equals(url.Scheme, "https", StringComparison.OrdinalIgnoreCase);
        var host = url.Host.ToLowerInvariant();
        var path = url.AbsolutePath;
        if (string.IsNullOrEmpty(path)) path = "/";
        var matches = DropExpired(jar.Items.Where(item => item != null), nowMs)
            .Where(item =>
            {
                if (string.IsNullOrEmpty(item.Name)) return false;
                if (item.Secure && !https) return false;
                if (item.HostOnly)
                {
                    if (item.Domain != host) return false;
                }
                else if (!DomainMatches(host, item.Domain))
                {
                    return false;
                }
                return PathMatches(string.IsNullOrEmpty(item.Path) ? "/" : item.Path, path);
            })
            .OrderByDescending(item => (item.Path ?? "/").Length)
            .ThenBy(item => item.Name, StringComparer.Ordinal)
            .ToList();
        return string.Join("; ", matches.Select(item => $"{item.Name}={item.Value}"));
    }

    private static string CookieKey(StoredCookie cookie) =>
        $"{cookie.Name}\n{(cookie.HostOnly ? "host" : "domain")}\n{cookie.Domain}\n{cookie.Path}";

    private static string DefaultPath(string pathname)
    {
        if (!pathname.StartsWith('/')) return "/";
        var slash = pathname.LastIndexOf('/');
        if (slash <= 0) return "/";
        return pathname[..slash];
    }

    private static bool DomainMatches(string host, string domain)
    {
        var left = (host ?? "").ToLowerInvariant();
        var right = (domain ?? "").ToLowerInvariant();
        return left == right || left.EndsWith("." + right, StringComparison.Ordinal);
    }

    private static bool PathMatches(string cookiePath, string requestPath)
    {
        var path = string.IsNullOrEmpty(cookiePath) ? "/" : cookiePath;
        if (requestPath == path) return true;
        if (!requestPath.StartsWith(path, StringComparison.Ordinal)) return false;
        if (path.EndsWith('/')) return true;
        return path.Length < requestPath.Length && requestPath[path.Length] == '/';
    }

    private static (string Name, string Value) SplitAttribute(string part)
    {
        var eq = part.IndexOf('=');
        if (eq < 0) return (part.Trim(), "");
        return (part[..eq].Trim(), part[(eq + 1)..].Trim());
    }

    private static (StoredCookie Identity, StoredCookie? Cookie)? ReadSetCookie(string line, string requestUrl, long now)
    {
        if (!Uri.TryCreate(requestUrl ?? "", UriKind.Absolute, out var url)) return null;
        var parts = line.Split(';');
        var first = SplitAttribute(parts.Length > 0 ? parts[0] : "");
        if (first.Name.Length == 0 || first.Name.Any(ch => char.IsWhiteSpace(ch) || ch == ';' || ch == ','))
        {
            return null;
        }

        var pathname = url.AbsolutePath;
        if (string.IsNullOrEmpty(pathname)) pathname = "/";
        var cookiePath = DefaultPath(pathname);
        var host = url.Host.ToLowerInvariant();
        var domain = host;
        var hostOnly = true;
        var secure = false;
        long? expires = null;
        var sawExpiry = false;
        var deleteCookie = false;

        for (var i = 1; i < parts.Length; i++)
        {
            var attr = SplitAttribute(parts[i]);
            var name = attr.Name.ToLowerInvariant();
            if (name == "path" && attr.Value.StartsWith('/')) cookiePath = attr.Value;
            if (name == "secure") secure = true;
            if (name == "domain" && attr.Value.Length > 0)
            {
                var requested = attr.Value.StartsWith('.') ? attr.Value[1..] : attr.Value;
                requested = requested.ToLowerInvariant();
                if (requested.Length == 0 || !DomainMatches(host, requested)) return null;
                domain = requested;
                hostOnly = false;
            }
            if (name == "max-age")
            {
                var seconds = JsNumber(attr.Value);
                if (!double.IsFinite(seconds)) continue;
                sawExpiry = true;
                if (seconds <= 0)
                {
                    deleteCookie = true;
                    expires = null;
                }
                else
                {
                    deleteCookie = false;
                    expires = (long)(now + seconds * 1000.0);
                }
            }
            if (name == "expires" && !sawExpiry)
            {
                if (!TryParseJsDate(attr.Value, out var time)) continue;
                if (time <= now) deleteCookie = true;
                else expires = time;
            }
        }

        var identity = new StoredCookie(first.Name, first.Value, domain, cookiePath, expires, secure, hostOnly);
        if (deleteCookie) return (identity, null);
        return (identity, identity);
    }

    private static double JsNumber(string? text)
    {
        var trimmed = (text ?? "").Trim();
        if (trimmed.Length == 0) return 0; // JS Number("") === 0
        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : double.NaN;
    }

    private static bool TryParseJsDate(string text, out long unixMs)
    {
        if (DateTimeOffset.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal | DateTimeStyles.AllowWhiteSpaces,
                out var dto))
        {
            unixMs = dto.ToUnixTimeMilliseconds();
            return true;
        }
        if (DateTime.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal | DateTimeStyles.AllowWhiteSpaces,
                out var dt))
        {
            unixMs = new DateTimeOffset(dt, TimeSpan.Zero).ToUnixTimeMilliseconds();
            return true;
        }
        unixMs = 0;
        return false;
    }

    private static List<StoredCookie> DropExpired(IEnumerable<StoredCookie> items, long now)
    {
        return items.Where(item => item != null && (item.Expires == null || item.Expires > now)).ToList();
    }
}
