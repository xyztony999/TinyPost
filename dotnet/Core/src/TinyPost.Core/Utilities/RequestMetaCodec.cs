using System.Text.Json;
using TinyPost.Core.Models;
using TinyPost.Core.Storage;

namespace TinyPost.Core.Utilities;

/// <summary>请求元数据 meta JSON 列编解码（等价 requestMeta.ts）。</summary>
public static class RequestMetaCodec
{
    /// <summary>默认元数据（raw、空列表、参与运行）。</summary>
    public static RequestMeta Default() => new();

    /// <summary>解析 meta JSON；字段类型容错，损坏/非对象回退默认。</summary>
    public static RequestMeta Parse(string? rawJson)
    {
        if (string.IsNullOrEmpty(rawJson) || rawJson == "{}") return Default();
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Default();

            var formFields = new List<FormField>();
            if (root.TryGetProperty("formFields", out var formEl) && formEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in formEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    formFields.Add(new FormField(
                        JsonRead.StrOrEmpty(item, "key"),
                        JsonRead.StringProperty(item, "type") == "file" ? FormFieldType.File : FormFieldType.Text,
                        JsonRead.StrOrEmpty(item, "value"),
                        JsonRead.HasNonNull(item, "fileName", out var fileName) ? JsonRead.JsString(fileName) : null,
                        JsonRead.HasNonNull(item, "contentType", out var contentType) ? JsonRead.JsString(contentType) : null,
                        JsonRead.EnabledUnlessFalse(item)));
                }
            }

            var urlEncodedFields = new List<UrlEncodedField>();
            if (root.TryGetProperty("urlencodedFields", out var urlEl) && urlEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in urlEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    urlEncodedFields.Add(new UrlEncodedField(
                        JsonRead.StrOrEmpty(item, "key"),
                        JsonRead.StrOrEmpty(item, "value"),
                        JsonRead.EnabledUnlessFalse(item)));
                }
            }

            var extractors = new List<ExtractRule>();
            if (root.TryGetProperty("extractors", out var extractEl) && extractEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in extractEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    extractors.Add(new ExtractRule(
                        JsonRead.StrOrEmpty(item, "path"),
                        JsonRead.StrOrEmpty(item, "variable"),
                        JsonRead.EnabledUnlessFalse(item)));
                }
            }

            var bodyMode = JsonRead.StringProperty(root, "bodyMode") switch
            {
                "form-data" => BodyMode.FormData,
                "urlencoded" => BodyMode.UrlEncoded,
                _ => BodyMode.Raw,
            };
            var runEnabled = !(root.TryGetProperty("runEnabled", out var runEl) && runEl.ValueKind == JsonValueKind.False);

            return new RequestMeta(bodyMode, formFields, urlEncodedFields, extractors, runEnabled);
        }
        catch (JsonException)
        {
            return Default();
        }
    }

    /// <summary>压缩 form-data 空行（保留 disabled）。</summary>
    public static IReadOnlyList<FormField> CompactFormFields(IEnumerable<FormField>? fields)
    {
        return (fields ?? Enumerable.Empty<FormField>())
            .Where(field => field != null && (
                !string.IsNullOrWhiteSpace(field.Key) ||
                !string.IsNullOrWhiteSpace(field.Value) ||
                !string.IsNullOrEmpty(field.FileName) ||
                !string.IsNullOrEmpty(field.ContentType) ||
                !field.Enabled))
            .ToList();
    }

    /// <summary>压缩提取规则空行（保留 disabled）。</summary>
    public static IReadOnlyList<ExtractRule> CompactExtractors(IEnumerable<ExtractRule>? rules)
    {
        return (rules ?? Enumerable.Empty<ExtractRule>())
            .Where(rule => rule != null && (
                !string.IsNullOrWhiteSpace(rule.Path) ||
                !string.IsNullOrWhiteSpace(rule.Variable) ||
                !rule.Enabled))
            .ToList();
    }

    /// <summary>压缩 urlencoded 字段空行（保留 disabled）。</summary>
    public static IReadOnlyList<UrlEncodedField> CompactUrlEncodedFields(IEnumerable<UrlEncodedField>? fields)
    {
        return (fields ?? Enumerable.Empty<UrlEncodedField>())
            .Where(field => field != null && (
                !string.IsNullOrWhiteSpace(field.Key) ||
                !string.IsNullOrWhiteSpace(field.Value) ||
                !field.Enabled))
            .ToList();
    }

    /// <summary>序列化 meta JSON：camelCase、压缩空行、保留 disabled、runEnabled。</summary>
    public static string Serialize(RequestMeta? meta)
    {
        meta ??= Default();
        var payload = new
        {
            bodyMode = meta.BodyMode,
            formFields = CompactFormFields(meta.FormFields),
            urlencodedFields = CompactUrlEncodedFields(meta.UrlEncodedFields),
            extractors = CompactExtractors(meta.Extractors),
            runEnabled = meta.RunEnabled,
        };
        return JsonCodec.Serialize(payload);
    }
}
