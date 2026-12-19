namespace TinyPost.Core.Models;

/// <summary>便携环境文档（kind = tinypost.environment，version = 1）。</summary>
public sealed record PortableEnvironment(
    int Version,
    string Kind,
    string Name,
    IReadOnlyList<VariableItem> Variables,
    TlsConfig Tls,
    CookieJar Cookies);
