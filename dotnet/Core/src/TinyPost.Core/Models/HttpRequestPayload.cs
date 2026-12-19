namespace TinyPost.Core.Models;

/// <summary>HTTP 传输载荷（已渲染 / 已编码）。</summary>
public sealed record HttpRequestPayload
{
    /// <summary>请求方法字符串（缺省 GET）。</summary>
    public string Method { get; init; } = "GET";

    /// <summary>请求 URL。</summary>
    public string Url { get; init; } = "";

    /// <summary>请求头。</summary>
    public IReadOnlyList<HeaderItem> Headers { get; init; } = Array.Empty<HeaderItem>();

    /// <summary>原始文本请求体。</summary>
    public string? Body { get; init; }

    /// <summary>multipart 部件；非空且非 GET/HEAD 时优先于 Body。</summary>
    public IReadOnlyList<MultipartPartPayload>? Multipart { get; init; }

    /// <summary>Body 是否为 urlencoded 内容（发送时覆盖 Content-Type）。</summary>
    public bool UrlEncoded { get; init; }

    /// <summary>TLS 配置覆盖。</summary>
    public TlsRequestConfig? Tls { get; init; }

    /// <summary>是否跳过 TLS 校验，缺省 false。</summary>
    public bool Insecure { get; init; }

    /// <summary>总超时毫秒，缺省 60000。</summary>
    public int TimeoutMs { get; init; } = 60000;

    /// <summary>是否跟随重定向，缺省 true。</summary>
    public bool FollowRedirects { get; init; } = true;

    /// <summary>请求标识（用于取消与二进制缓存），缺省 default。</summary>
    public string? RequestId { get; init; }
}
