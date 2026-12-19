using System.Text.Json.Serialization;

namespace TinyPost.Core.Models;

/// <summary>便携 JSON 中的请求定义。</summary>
public sealed record PortableRequest(
    string Name,
    HttpMethod Method,
    string Url,
    IReadOnlyList<HeaderItem> Headers,
    string Body,
    AuthConfig Auth,
    IReadOnlyList<QueryItem> Query,
    BodyMode BodyMode,
    IReadOnlyList<FormField> FormFields,
    [property: JsonPropertyName("urlencodedFields")] IReadOnlyList<UrlEncodedField> UrlEncodedFields,
    IReadOnlyList<ExtractRule> Extractors,
    bool RunEnabled);
