namespace TinyPost.Core.Models;

/// <summary>环境 DTO（environments 行 + 解析后的 JSON 列）。</summary>
public sealed record EnvironmentInfo(
    long Id,
    string Name,
    IReadOnlyList<VariableItem> Variables,
    TlsConfig Tls,
    CookieJar Cookies,
    bool IsActive,
    string CreatedAt)
{
    /// <summary>由 <see cref="IsActive"/> 派生的环境状态。</summary>
    public EnvironmentStatus Status => IsActive ? EnvironmentStatus.Active : EnvironmentStatus.Inactive;
}
