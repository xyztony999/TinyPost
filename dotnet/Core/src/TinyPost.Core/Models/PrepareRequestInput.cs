namespace TinyPost.Core.Models;

/// <summary>请求准备入参。</summary>
public sealed record PrepareRequestInput
{
    /// <summary>请求定义。</summary>
    public RequestDefinition Definition { get; init; } = new();

    /// <summary>环境 TLS 口令（仅会话内存）。</summary>
    public string? TlsPassphrase { get; init; }

    /// <summary>请求标识。</summary>
    public string? RequestId { get; init; }

    /// <summary>请求级 TLS 覆盖。</summary>
    public TlsRequestConfig? TlsOverride { get; init; }
}
