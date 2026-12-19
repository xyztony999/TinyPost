namespace TinyPost.Core.Models;

/// <summary>请求执行载荷级 TLS 覆盖（过程数据，不落库）。</summary>
public sealed record TlsRequestConfig(
    string? CertPath = null,
    string? KeyPath = null,
    string? CaPath = null,
    string? Passphrase = null);
