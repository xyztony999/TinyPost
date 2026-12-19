using System.Text;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;

namespace TinyPost.Core.Utilities;

/// <summary>cURL 命令解析（等价 curl.ts 的 tokenizeCurl / parseCurl）。</summary>
public static class CurlParser
{
    private static readonly HashSet<string> ShortWithValue = new(StringComparer.Ordinal) { "X", "H", "d", "F", "u", "o", "A", "e", "b", "m" };
    private static readonly HashSet<string> ShortFlags = new(StringComparer.Ordinal) { "s", "S", "L", "i", "v", "k", "G", "f", "g", "n", "4", "6", "#" };
    private static readonly HashSet<string> LongFlags = new(StringComparer.Ordinal)
    {
        "--silent", "--show-error", "--location", "--include", "--verbose", "--insecure", "--get",
        "--progress-bar", "--fail", "--globoff", "--netrc", "--compressed", "--http1.0", "--http1.1",
        "--http2", "--ipv4", "--ipv6", "--path-as-is",
    };
    private static readonly HashSet<string> LongWithValue = new(StringComparer.Ordinal)
    {
        "--request", "--header", "--data", "--data-raw", "--data-binary", "--data-ascii", "--data-urlencode",
        "--form", "--url", "--user", "--output", "--user-agent", "--referer", "--cookie",
        "--connect-timeout", "--max-time",
    };

    /// <summary>把命令文本按 curl 词法规则拆分为 token（支持单/双引号、反斜杠续行与转义）。</summary>
    public static IReadOnlyList<string> Tokenize(string input)
    {
        input ??= "";
        var tokens = new List<string>();
        var current = new StringBuilder();
        var started = false;
        char? quote = null;
        var i = 0;
        void Push()
        {
            if (!started) return;
            tokens.Add(current.ToString());
            current.Clear();
            started = false;
        }

        while (i < input.Length)
        {
            var ch = input[i];
            if (quote == '\'')
            {
                if (ch == '\'')
                {
                    quote = null;
                    i += 1;
                    continue;
                }
                current.Append(ch);
                i += 1;
                continue;
            }
            if (quote == '"')
            {
                if (ch == '\\')
                {
                    if (i + 1 >= input.Length) throw SyntaxError("curl 字符串转义不完整");
                    var next = input[i + 1];
                    if (next == '\n') { i += 2; continue; }
                    if (next == '\r' && i + 2 < input.Length && input[i + 2] == '\n') { i += 3; continue; }
                    current.Append(next switch
                    {
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        '"' => '"',
                        '\\' => '\\',
                        '$' => '$',
                        '`' => '`',
                        _ => next,
                    });
                    i += 2;
                    continue;
                }
                if (ch == '"')
                {
                    quote = null;
                    i += 1;
                    continue;
                }
                current.Append(ch);
                i += 1;
                continue;
            }
            if (ch == '\\')
            {
                if (i + 1 >= input.Length) throw SyntaxError("curl 反斜杠续行不完整");
                var next = input[i + 1];
                if (next == '\n') { i += 2; continue; }
                if (next == '\r' && i + 2 < input.Length && input[i + 2] == '\n') { i += 3; continue; }
                started = true;
                current.Append(next);
                i += 2;
                continue;
            }
            if (ch == '\'')
            {
                quote = '\'';
                started = true;
                i += 1;
                continue;
            }
            if (ch == '"')
            {
                quote = '"';
                started = true;
                i += 1;
                continue;
            }
            if (ch == ' ' || ch == '\t' || ch == '\n' || ch == '\r')
            {
                Push();
                i += 1;
                continue;
            }
            started = true;
            current.Append(ch);
            i += 1;
        }
        if (quote == '\'') throw SyntaxError("curl 单引号未闭合");
        if (quote == '"') throw SyntaxError("curl 双引号未闭合");
        Push();
        return tokens;
    }

    /// <summary>解析 curl 命令为请求定义；语法/不支持选项等错误抛 <see cref="TinyPostException"/>。</summary>
    public static ParsedCurl Parse(string? command)
    {
        var cleaned = (command ?? "").TrimStart('\uFEFF').Trim();
        if (cleaned.Length == 0) throw new TinyPostException(ErrorCodes.ImportCurlEmpty, "请输入 curl 命令");
        var args = Tokenize(cleaned);
        if (args.Count == 0 || !IsCurlCommand(args[0]))
        {
            throw new TinyPostException(ErrorCodes.ImportCurlNotCurl, "请粘贴 curl 命令");
        }

        var method = "";
        var url = "";
        var sawPositional = false;
        var headers = new List<HeaderItem>();
        var dataParts = new List<string>();
        var formDataParts = new List<string>();
        var urlEncodeParts = new List<string>();
        var formFields = new List<FormField>();
        var insecure = false;
        var useGet = false;
        var user = "";

        (string Value, int Next) Take(int index, string? inline, string flag)
        {
            if (inline != null) return (inline, index);
            if (index + 1 >= args.Count) throw new TinyPostException(ErrorCodes.ImportCurlOptionValueRequired, $"参数 {flag} 缺少取值");
            return (args[index + 1], index + 1);
        }

        int Apply(string flag, string? value, int index)
        {
            if (flag == "-k" || flag == "--insecure") { insecure = true; return index; }
            if (flag == "-G" || flag == "--get") { useGet = true; return index; }
            if (flag.Length > 1 && ShortFlags.Contains(flag[1..])) return index;
            if (LongFlags.Contains(flag)) return index;
            if (flag == "-X" || flag == "--request")
            {
                var taken = Take(index, value, flag);
                method = taken.Value.ToUpperInvariant();
                return taken.Next;
            }
            if (flag == "-H" || flag == "--header")
            {
                var taken = Take(index, value, flag);
                headers.Add(HeaderFrom(taken.Value));
                return taken.Next;
            }
            if (flag == "-A" || flag == "--user-agent")
            {
                var taken = Take(index, value, flag);
                headers.Add(new HeaderItem("User-Agent", taken.Value, true));
                return taken.Next;
            }
            if (flag == "-e" || flag == "--referer")
            {
                var taken = Take(index, value, flag);
                headers.Add(new HeaderItem("Referer", taken.Value, true));
                return taken.Next;
            }
            if (flag == "-b" || flag == "--cookie")
            {
                var taken = Take(index, value, flag);
                headers.Add(new HeaderItem("Cookie", taken.Value, true));
                return taken.Next;
            }
            if (flag == "--data-urlencode")
            {
                var taken = Take(index, value, flag);
                urlEncodeParts.Add(taken.Value);
                return taken.Next;
            }
            if (flag == "-d" || flag == "--data" || flag == "--data-ascii")
            {
                var taken = Take(index, value, flag);
                formDataParts.Add(taken.Value);
                return taken.Next;
            }
            if (flag == "--data-raw" || flag == "--data-binary")
            {
                var taken = Take(index, value, flag);
                dataParts.Add(taken.Value);
                return taken.Next;
            }
            if (flag == "-F" || flag == "--form")
            {
                var taken = Take(index, value, flag);
                formFields.Add(ParseFormValue(taken.Value));
                return taken.Next;
            }
            if (flag == "--url")
            {
                var taken = Take(index, value, flag);
                url = taken.Value;
                return taken.Next;
            }
            if (flag == "-u" || flag == "--user")
            {
                var taken = Take(index, value, flag);
                user = taken.Value;
                return taken.Next;
            }
            if (flag == "-o" || flag == "--output" || flag == "-m" || flag == "--max-time" || flag == "--connect-timeout")
            {
                return Take(index, value, flag).Next;
            }
            throw Unsupported(flag);
        }

        var i = 1;
        while (i < args.Count)
        {
            var arg = args[i];
            if (arg == "--")
            {
                for (var extra = i + 1; extra < args.Count; extra++)
                {
                    if (sawPositional || url.Length > 0) throw MultipleUrls();
                    url = args[extra];
                    sawPositional = true;
                }
                break;
            }
            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                var eq = arg.IndexOf('=');
                var name = eq >= 0 ? arg[..eq] : arg;
                var inline = eq >= 0 ? arg[(eq + 1)..] : null;
                if (inline == null && !LongFlags.Contains(name) && !LongWithValue.Contains(name))
                {
                    throw Unsupported(name);
                }
                if (eq >= 0 && LongFlags.Contains(name))
                {
                    throw InvalidArg($"参数 {name} 不接受取值");
                }
                i = Apply(name, inline, i) + 1;
                continue;
            }
            if (arg.StartsWith('-') && arg.Length > 1 && !IsHttpUrlLike(arg))
            {
                var cluster = arg[1..];
                var c = 0;
                var cursor = i;
                while (c < cluster.Length)
                {
                    var letter = cluster[c];
                    var flag = $"-{letter}";
                    if (ShortWithValue.Contains(letter.ToString()))
                    {
                        var rest = cluster[(c + 1)..];
                        cursor = Apply(flag, rest.Length > 0 ? rest : null, cursor);
                        break;
                    }
                    if (!ShortFlags.Contains(letter.ToString())) throw Unsupported($"-{letter}");
                    cursor = Apply(flag, null, cursor);
                    c += 1;
                }
                i = cursor + 1;
                continue;
            }
            if (sawPositional || url.Length > 0) throw MultipleUrls();
            url = arg;
            sawPositional = true;
            i += 1;
        }

        if (url.Length == 0) throw new TinyPostException(ErrorCodes.ImportCurlNoUrl, "curl 中没有 URL");
        var hasData = dataParts.Count > 0 || formDataParts.Count > 0 || urlEncodeParts.Count > 0;
        if (hasData && formFields.Count > 0)
        {
            throw new TinyPostException(ErrorCodes.ImportCurlConflict, "不能同时使用 -d 与 -F");
        }
        if (urlEncodeParts.Count > 0 && (dataParts.Count > 0 || formDataParts.Count > 0))
        {
            throw new TinyPostException(ErrorCodes.ImportCurlConflict, "不能同时使用 --data-urlencode 与 -d");
        }

        var body = "";
        var bodyMode = BodyMode.Raw;
        var urlencodedFields = new List<UrlEncodedField>();
        if (formFields.Count > 0)
        {
            bodyMode = BodyMode.FormData;
        }
        else if (urlEncodeParts.Count > 0)
        {
            bodyMode = BodyMode.UrlEncoded;
            urlencodedFields = urlEncodeParts.Select(ParseDataUrlEncode).ToList();
        }
        else if (formDataParts.Count > 0 && dataParts.Count == 0)
        {
            var joined = string.Join("&", formDataParts);
            if (useGet && (method.Length == 0 || method == "GET"))
            {
                url = url.Contains('?') ? $"{url}&{joined}" : $"{url}?{joined}";
            }
            else
            {
                var fields = ExplicitNonFormType(headers) ? null : UrlEncodedBuilder.ParseBody(joined);
                if (fields != null)
                {
                    bodyMode = BodyMode.UrlEncoded;
                    urlencodedFields = fields.ToList();
                }
                else
                {
                    body = joined;
                    if (!HasContentType(headers))
                    {
                        headers.Add(new HeaderItem("Content-Type", "application/x-www-form-urlencoded", true));
                    }
                }
            }
        }
        else if (dataParts.Count > 0 || formDataParts.Count > 0)
        {
            var joined = string.Join("&", formDataParts.Concat(dataParts));
            if (useGet && (method.Length == 0 || method == "GET"))
            {
                url = url.Contains('?') ? $"{url}&{joined}" : $"{url}?{joined}";
            }
            else
            {
                body = joined;
                if (!HasContentType(headers))
                {
                    headers.Add(new HeaderItem("Content-Type", "application/x-www-form-urlencoded", true));
                }
            }
        }

        if (method.Length == 0)
        {
            method = useGet ? "GET" : (body.Length > 0 || bodyMode == BodyMode.FormData || bodyMode == BodyMode.UrlEncoded) ? "POST" : "GET";
        }
        var parsedMethod = EnumText.ParseHttpMethod(method);
        if (parsedMethod == null)
        {
            throw new TinyPostException(ErrorCodes.ImportMethodUnsupported, $"不支持的方法：{method}");
        }

        var auth = new AuthConfig();
        if (user.Length > 0)
        {
            var colon = user.IndexOf(':');
            auth = new AuthConfig
            {
                Type = AuthType.Basic,
                BasicUsername = colon < 0 ? user : user[..colon],
                BasicPassword = colon < 0 ? "" : user[(colon + 1)..],
            };
        }

        return new ParsedCurl
        {
            Method = parsedMethod.Value,
            Url = url,
            Headers = headers,
            Body = body,
            BodyMode = bodyMode,
            FormFields = formFields,
            UrlEncodedFields = urlencodedFields,
            Insecure = insecure,
            Auth = auth,
        };
    }

    private static bool IsCurlCommand(string token)
    {
        var normalized = token.Replace('\\', '/');
        var parts = normalized.Split('/');
        var baseName = parts.Length > 0 ? parts[^1] : token;
        if (baseName.Length == 0) baseName = token;
        var lower = baseName.ToLowerInvariant();
        return lower == "curl" || lower == "curl.exe";
    }

    private static bool IsHttpUrlLike(string arg) =>
        arg.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        arg.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    private static string FileBaseName(string filePath)
    {
        var parts = StringReSplit(filePath);
        return parts.Length > 0 ? parts[^1] : "";
    }

    private static string[] StringReSplit(string filePath)
    {
        // 等价 filePath.split(/[/\\]/)
        return System.Text.RegularExpressions.Regex.Split(filePath, @"[/\\]");
    }

    private static (string? Type, string? FileName) ParseFormParams(string? parameters)
    {
        string? type = null;
        string? filename = null;
        if (string.IsNullOrEmpty(parameters)) return (null, null);
        foreach (var part in parameters.Split(';'))
        {
            var eq = part.IndexOf('=');
            if (eq < 0) continue;
            var key = part[..eq].Trim().ToLowerInvariant();
            var value = part[(eq + 1)..].Trim();
            if (value.Length > 0 && (value.StartsWith('"') || value.EndsWith('"')))
            {
                // 等价 replace(/^"|"$/g, "")：移除首/尾引号各一个
                if (value.StartsWith('"')) value = value[1..];
                if (value.EndsWith('"') && value.Length > 0) value = value[..^1];
            }
            if (key == "type") type = value;
            if (key == "filename") filename = value;
        }
        return (type, filename);
    }

    private static FormField ParseFormValue(string raw)
    {
        var eq = raw.IndexOf('=');
        if (eq <= 0) throw InvalidArg($"无效的 -F 参数：{raw}");
        var key = raw[..eq];
        var value = raw[(eq + 1)..];
        if (value.StartsWith('<')) throw UnsupportedSyntax("不支持 curl 的 <file 读入语法，请改用 @file");
        if (!value.StartsWith('@')) return new FormField(key, FormFieldType.Text, value, null, null, true);

        var rest = value[1..];
        string filePath;
        var parameters = "";
        if (rest.StartsWith('"'))
        {
            var end = rest.IndexOf('"', 1);
            if (end < 0) throw SyntaxError("curl 文件路径引号未闭合");
            filePath = rest[1..end];
            parameters = rest[(end + 1)..];
        }
        else
        {
            var semi = rest.IndexOf(';');
            if (semi < 0)
            {
                filePath = rest;
            }
            else
            {
                filePath = rest[..semi];
                parameters = rest[semi..];
            }
        }
        if (parameters.StartsWith(';')) parameters = parameters[1..];
        var extra = ParseFormParams(parameters);
        return new FormField(
            key,
            FormFieldType.File,
            filePath,
            !string.IsNullOrEmpty(extra.FileName) ? extra.FileName : FileBaseName(filePath),
            !string.IsNullOrEmpty(extra.Type) ? extra.Type : "",
            true);
    }

    private static HeaderItem HeaderFrom(string raw)
    {
        var colon = raw.IndexOf(':');
        if (colon <= 0) throw InvalidArg($"无效的请求头：{raw}");
        return new HeaderItem(raw[..colon].Trim(), raw[(colon + 1)..].Trim(), true);
    }

    private static bool HasContentType(List<HeaderItem> headers) =>
        headers.Any(header => string.Equals(header.Key.ToLowerInvariant(), "content-type", StringComparison.Ordinal));

    private static bool ExplicitNonFormType(List<HeaderItem> headers)
    {
        var header = headers.FirstOrDefault(item => item.Enabled && string.Equals(item.Key.ToLowerInvariant(), "content-type", StringComparison.Ordinal));
        if (header == null) return false;
        return !header.Value.ToLowerInvariant().Contains("application/x-www-form-urlencoded", StringComparison.Ordinal);
    }

    private static UrlEncodedField ParseDataUrlEncode(string raw)
    {
        if (raw.StartsWith('@') || System.Text.RegularExpressions.Regex.IsMatch(raw, @"^[^=]+@"))
        {
            throw UnsupportedSyntax("--data-urlencode 不读取文件");
        }
        var eq = raw.IndexOf('=');
        if (eq < 0) return new UrlEncodedField("", raw, true);
        return new UrlEncodedField(raw[..eq], raw[(eq + 1)..], true);
    }

    private static TinyPostException SyntaxError(string message) =>
        new(ErrorCodes.ImportCurlSyntax, $"curl 命令语法错误：{message}");

    private static TinyPostException Unsupported(string flag) =>
        new(ErrorCodes.ImportCurlUnsupportedOption, $"不支持的 curl 参数：{flag}");

    private static TinyPostException UnsupportedSyntax(string message) =>
        new(ErrorCodes.ImportCurlUnsupportedSyntax, message);

    private static TinyPostException InvalidArg(string message) =>
        new(ErrorCodes.ImportCurlInvalidArg, message);

    private static TinyPostException MultipleUrls() =>
        new(ErrorCodes.ImportCurlMultipleUrls, "curl 中出现多个 URL");
}
