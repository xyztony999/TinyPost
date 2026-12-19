namespace TinyPost.Core.Models;

/// <summary>HTTP 响应载荷。</summary>
public sealed record HttpResponsePayload
{
    /// <summary>HTTP 状态码。</summary>
    public int Status { get; init; }

    /// <summary>状态文本。</summary>
    public string StatusText { get; init; } = "";

    /// <summary>响应头（键为小写、与旧版 Node 行为一致）。</summary>
    public IReadOnlyDictionary<string, string> Headers { get; init; } = new Dictionary<string, string>();

    /// <summary>文本响应体；二进制响应为空串。</summary>
    public string Body { get; init; } = "";

    /// <summary>整链耗时（毫秒）。</summary>
    public long DurationMs { get; init; }

    /// <summary>传输错误（成功为 null）。</summary>
    public string? Error { get; init; }

    /// <summary>最终响应 URL。</summary>
    public string? Url { get; init; }

    /// <summary>响应体字节数。</summary>
    public long? SizeBytes { get; init; }

    /// <summary>重定向链；无重定向为 null。</summary>
    public IReadOnlyList<RedirectHop>? Redirects { get; init; }

    /// <summary>是否为二进制响应。</summary>
    public bool Binary { get; init; }

    /// <summary>原始 Content-Type 头。</summary>
    public string? ContentType { get; init; }

    /// <summary>逐跳 Set-Cookie 事件；无则为 null。</summary>
    public IReadOnlyList<SetCookieEvent>? SetCookies { get; init; }
}
