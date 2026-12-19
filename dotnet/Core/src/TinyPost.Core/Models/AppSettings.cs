namespace TinyPost.Core.Models;

/// <summary>应用设置（全局单例；默认超时 60000ms、不跳过 TLS 校验、跟随重定向）。</summary>
public sealed record AppSettings(int TimeoutMs = 60000, bool Insecure = false, bool FollowRedirects = true)
{
    /// <summary>默认设置。</summary>
    public static AppSettings Default { get; } = new();
}
