namespace TinyPost.Core.Models;

/// <summary>Postman Collection 中导入的单个请求。</summary>
public sealed record PostmanImportRequest(
    string Name,
    HttpMethod Method,
    string Url,
    IReadOnlyList<HeaderItem> Headers,
    string Body,
    AuthConfig Auth,
    BodyMode BodyMode,
    IReadOnlyList<FormField> FormFields,
    IReadOnlyList<UrlEncodedField> UrlEncodedFields);
