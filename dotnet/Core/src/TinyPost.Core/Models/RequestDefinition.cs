namespace TinyPost.Core.Models;

/// <summary>编辑器 / 保存 / 发送共用的请求定义。</summary>
public sealed record RequestDefinition
{
    /// <summary>请求方法，缺省 GET。</summary>
    public HttpMethod Method { get; init; } = HttpMethod.GET;

    /// <summary>请求 URL（可含 {{变量}}）。</summary>
    public string Url { get; init; } = "";

    /// <summary>请求头。</summary>
    public IReadOnlyList<HeaderItem> Headers { get; init; } = Array.Empty<HeaderItem>();

    /// <summary>请求体原文（raw）。</summary>
    public string Body { get; init; } = "";

    /// <summary>认证配置。</summary>
    public AuthConfig Auth { get; init; } = new();

    /// <summary>查询参数（用于快照）。</summary>
    public IReadOnlyList<QueryItem> Query { get; init; } = Array.Empty<QueryItem>();

    /// <summary>请求元数据。</summary>
    public RequestMeta Meta { get; init; } = RequestMeta.Default;
}
