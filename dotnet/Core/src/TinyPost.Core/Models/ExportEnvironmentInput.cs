namespace TinyPost.Core.Models;

/// <summary>环境导出入参（来自编辑器草稿）。</summary>
public sealed record ExportEnvironmentInput(
    string Name,
    IReadOnlyList<VariableItem> Variables,
    TlsConfig Tls,
    CookieJar Cookies);
