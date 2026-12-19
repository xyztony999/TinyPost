namespace TinyPost.Core.Models;

/// <summary>cURL 命令解析结果。</summary>
public sealed record ParsedCurl
{
    /// <summary>请求方法（HttpMethod 七值之一）。</summary>
    public HttpMethod Method { get; init; } = HttpMethod.GET;

    /// <summary>请求 URL。</summary>
    public string Url { get; init; } = "";

    /// <summary>请求头。</summary>
    public IReadOnlyList<HeaderItem> Headers { get; init; } = Array.Empty<HeaderItem>();

    /// <summary>请求体原文。</summary>
    public string Body { get; init; } = "";

    /// <summary>请求体模式。</summary>
    public BodyMode BodyMode { get; init; } = BodyMode.Raw;

    /// <summary>form-data 字段。</summary>
    public IReadOnlyList<FormField> FormFields { get; init; } = Array.Empty<FormField>();

    /// <summary>urlencoded 字段。</summary>
    public IReadOnlyList<UrlEncodedField> UrlEncodedFields { get; init; } = Array.Empty<UrlEncodedField>();

    /// <summary>是否使用 -k / --insecure。</summary>
    public bool Insecure { get; init; }

    /// <summary>认证配置。</summary>
    public AuthConfig Auth { get; init; } = new();
}
