namespace TinyPost.Core.Models;

/// <summary>请求项保存/更新/复制入参。</summary>
public sealed record SaveRequestInput
{
    /// <summary>为空表示新增；有值表示更新。</summary>
    public long? Id { get; init; }

    /// <summary>所属集合 id。</summary>
    public long CollectionId { get; init; }

    /// <summary>请求项名称。</summary>
    public string Name { get; init; } = "";

    /// <summary>请求方法。</summary>
    public HttpMethod Method { get; init; } = HttpMethod.GET;

    /// <summary>请求 URL。</summary>
    public string Url { get; init; } = "";

    /// <summary>请求头。</summary>
    public IReadOnlyList<HeaderItem> Headers { get; init; } = Array.Empty<HeaderItem>();

    /// <summary>请求体原文。</summary>
    public string Body { get; init; } = "";

    /// <summary>认证配置？</summary>
    public AuthConfig? Auth { get; init; }

    /// <summary>查询参数。</summary>
    public IReadOnlyList<QueryItem>? Query { get; init; }

    /// <summary>请求元数据。</summary>
    public RequestMeta? Meta { get; init; }

    /// <summary>复制时插入到该请求项之后。</summary>
    public long? InsertAfterId { get; init; }
}
