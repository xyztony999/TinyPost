namespace TinyPost.Core.Models;

/// <summary>便携备份中的环境条目。</summary>
public sealed record PortableBackupEnvironment(
    string Name,
    IReadOnlyList<VariableItem> Variables,
    bool IsActive,
    TlsConfig Tls,
    CookieJar Cookies);
