using System.Text;
using System.Text.RegularExpressions;
using TinyPost.Core.Abstractions;

namespace TinyPost.Core.Utilities;

/// <summary>XML 缩进格式化（2 空格缩进，短文本节点内联；等价 xml.ts）。</summary>
public static class XmlFormatter
{
    private enum TokenKind
    {
        Meta,
        Comment,
        Cdata,
        Text,
        Open,
        Close,
    }

    private sealed record XmlToken(TokenKind Kind, string Raw, string Text, string Name, bool SelfClosing);

    private static readonly Regex TagNameRegex = new(@"^[:A-Za-z_][A-Za-z0-9_:.\-]*$", RegexOptions.Compiled);
    private static readonly Regex SelfClosingRegex = new(@"/\s*>$", RegexOptions.Compiled);

    /// <summary>判断文本是否看起来像 XML（去空白后首尾为 &lt;...&gt;）。</summary>
    public static bool LooksLikeXml(string? text)
    {
        if (text == null) return false;
        var trimmed = text.Trim();
        return trimmed.StartsWith('<') && trimmed.EndsWith('>');
    }

    /// <summary>格式化 XML；空内容、引号未闭合、标签未闭合或不匹配时抛 <see cref="TinyPostException"/>（TP_FORMAT_XML_INVALID）。</summary>
    public static string Format(string? input)
    {
        var source = (input ?? "").Trim();
        if (source.Length == 0) throw Fail("XML 为空");
        var tokens = Tokenize(source);
        if (tokens.Count == 0) throw Fail("XML 为空");

        var lines = new List<string>();
        var stack = new List<string>();
        var i = 0;
        while (i < tokens.Count)
        {
            var token = tokens[i];
            var indent = new string(' ', stack.Count * 2);
            if (token.Kind == TokenKind.Open)
            {
                var text = i + 1 < tokens.Count ? tokens[i + 1] : null;
                var close = i + 2 < tokens.Count ? tokens[i + 2] : null;
                if (text is { Kind: TokenKind.Text } &&
                    close is { Kind: TokenKind.Close } &&
                    close.Name == token.Name &&
                    text.Text.Length <= 80 &&
                    !text.Text.Contains('\n'))
                {
                    var raw = Regex.Replace(token.Raw, ">$", "");
                    lines.Add($"{indent}{raw}>{text.Text}{close.Raw}");
                    i += 3;
                    continue;
                }
                lines.Add($"{indent}{token.Raw}");
                if (!token.SelfClosing) stack.Add(token.Name);
                i += 1;
                continue;
            }
            if (token.Kind == TokenKind.Close)
            {
                var expected = stack.Count > 0 ? stack[^1] : null;
                if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
                if (expected != token.Name)
                {
                    throw Fail($"XML 标签不匹配：期望 </{expected ?? "?"}>，实际 {token.Raw}");
                }
                lines.Add($"{new string(' ', stack.Count * 2)}{token.Raw}");
                i += 1;
                continue;
            }
            lines.Add($"{indent}{(token.Kind == TokenKind.Text ? token.Text : token.Raw)}");
            i += 1;
        }
        if (stack.Count > 0) throw Fail($"XML 标签未闭合：<{stack[^1]}>");
        return string.Join("\n", lines);
    }

    private static TinyPostException Fail(string reason) =>
        new(ErrorCodes.FormatXmlInvalid, $"XML 格式化失败：{reason}");

    private static List<XmlToken> Tokenize(string input)
    {
        var tokens = new List<XmlToken>();
        var i = 0;
        while (i < input.Length)
        {
            if (input[i] != '<')
            {
                var next = input.IndexOf('<', i);
                var end = next < 0 ? input.Length : next;
                var text = input[i..end].Trim();
                if (text.Length > 0) tokens.Add(new XmlToken(TokenKind.Text, text, text, "", false));
                i = end;
                continue;
            }
            if (string.CompareOrdinal(input, i, "<!--", 0, 4) == 0)
            {
                var end = input.IndexOf("-->", i + 4, StringComparison.Ordinal);
                if (end < 0) throw Fail("XML 注释未闭合");
                tokens.Add(new XmlToken(TokenKind.Comment, input[i..(end + 3)], "", "", false));
                i = end + 3;
                continue;
            }
            if (string.CompareOrdinal(input, i, "<![CDATA[", 0, 9) == 0)
            {
                var end = input.IndexOf("]]>", i + 9, StringComparison.Ordinal);
                if (end < 0) throw Fail("XML CDATA 未闭合");
                tokens.Add(new XmlToken(TokenKind.Cdata, input[i..(end + 3)], "", "", false));
                i = end + 3;
                continue;
            }
            var (raw, nextIndex) = ReadTag(input, i);
            tokens.Add(ClassifyTag(raw));
            i = nextIndex;
        }
        return tokens;
    }

    private static (string Raw, int Next) ReadTag(string input, int start)
    {
        char? quote = null;
        for (var i = start + 1; i < input.Length; i++)
        {
            var ch = input[i];
            if (quote != null)
            {
                if (ch == quote) quote = null;
                continue;
            }
            if (ch == '"' || ch == '\'')
            {
                quote = ch;
                continue;
            }
            if (ch == '>') return (input[start..(i + 1)], i + 1);
        }
        if (quote != null) throw Fail("XML 标签引号未闭合");
        throw Fail("XML 标签未闭合");
    }

    private static string TagName(string raw)
    {
        var parts = Regex.Split(raw.Trim(), @"\s+");
        var name = parts.Length > 0 ? parts[0] : "";
        if (!TagNameRegex.IsMatch(name)) throw Fail($"无法识别的 XML 标签：{raw}");
        return name;
    }

    private static XmlToken ClassifyTag(string raw)
    {
        if (raw.StartsWith("<?", StringComparison.Ordinal) || raw.StartsWith("<!", StringComparison.Ordinal))
        {
            return new XmlToken(TokenKind.Meta, raw, "", "", false);
        }
        if (raw.StartsWith("</", StringComparison.Ordinal))
        {
            var name = raw[2..^1].Trim();
            if (name.Length == 0) throw Fail("XML 结束标签缺少名称");
            if (!TagNameRegex.IsMatch(name)) throw Fail($"无法识别的 XML 标签：{raw}");
            return new XmlToken(TokenKind.Close, raw, "", name, false);
        }
        var match = SelfClosingRegex.Match(raw);
        var selfClosing = match.Success && match.Index == raw.Length - match.Length;
        var inner = selfClosing
            ? raw[1..match.Index].Trim()
            : raw[1..^1].Trim();
        return new XmlToken(TokenKind.Open, raw, "", TagName(inner), selfClosing);
    }
}
