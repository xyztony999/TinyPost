namespace TinyPost.Core.Models;

/// <summary>单请求发送入参。</summary>
public sealed record SendRequestInput
{
    /// <summary>请求定义。</summary>
    public RequestDefinition Definition { get; init; } = new();

    /// <summary>请求标识，缺省 composer。</summary>
    public string? RequestId { get; init; } = "composer";

    /// <summary>环境 TLS 口令（仅会话内存）。</summary>
    public string? TlsPassphrase { get; init; }

    /// <summary>请求级 TLS 覆盖。</summary>
    public TlsRequestConfig? TlsOverride { get; init; }
}
