using System.Text.Json;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;

namespace TinyPost.Core.Utilities;

/// <summary>响应体形态判定与格式化（JSON / XML / 文本；等价 format.ts 与 xml.ts）。</summary>
public static class ResponseBodyFormatter
{
    /// <summary>去空白后是否以 `{...}` 或 `[...]` 包裹。</summary>
    public static bool LooksLikeJson(string? text)
    {
        if (text == null) return false;
        var trimmed = text.Trim();
        return (trimmed.StartsWith('{') && trimmed.EndsWith('}')) ||
               (trimmed.StartsWith('[') && trimmed.EndsWith(']'));
    }

    /// <summary>去空白后是否首尾为 &lt;...&gt;。</summary>
    public static bool LooksLikeXml(string? text) => XmlFormatter.LooksLikeXml(text);

    /// <summary>生成响应正文展示视图：pretty=true 时 JSON 缩进、XML 格式化（失败回退原文并带 Error）。</summary>
    public static BodyPresentation PresentBody(string text, bool pretty)
    {
        text ??= "";
        var language = LooksLikeJson(text) ? "json" : LooksLikeXml(text) ? "xml" : "text";
        if (!pretty) return new BodyPresentation(text, language, null);
        if (language == "json")
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                var formatted = JsonSerializer.Serialize(doc.RootElement, JsonCodec.IndentedOptions).Replace("\r\n", "\n");
                return new BodyPresentation(formatted, language, null);
            }
            catch (JsonException)
            {
                return new BodyPresentation(text, "text", null);
            }
        }
        if (language == "xml")
        {
            try
            {
                return new BodyPresentation(XmlFormatter.Format(text), language, null);
            }
            catch (TinyPostException ex)
            {
                return new BodyPresentation(text, language, ex.Message);
            }
        }
        return new BodyPresentation(text, language, null);
    }

    /// <summary>推断编辑器语言（json / xml / text）。</summary>
    public static string EditorLanguage(string? text)
    {
        var trimmed = (text ?? "").Trim();
        if (trimmed.StartsWith('{') || trimmed.StartsWith('[')) return "json";
        if (trimmed.StartsWith('<')) return "xml";
        return "text";
    }
}
