namespace TinyPost.Core.Models;

/// <summary>认证配置（不可变值对象；null 可选字段序列化时省略）。</summary>
public sealed record AuthConfig
{
    /// <summary>认证类型，缺省 <see cref="AuthType.None"/>。</summary>
    public AuthType Type { get; init; } = AuthType.None;

    /// <summary>Bearer 令牌。</summary>
    public string? BearerToken { get; init; }

    /// <summary>Basic 用户名。</summary>
    public string? BasicUsername { get; init; }

    /// <summary>Basic 密码。</summary>
    public string? BasicPassword { get; init; }

    /// <summary>API Key 请求头名称，缺省发送时使用 X-API-Key。</summary>
    public string? ApiKeyKey { get; init; }

    /// <summary>API Key 值。</summary>
    public string? ApiKeyValue { get; init; }
}
