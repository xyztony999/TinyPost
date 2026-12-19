namespace TinyPost.Core.Models;

/// <summary>环境保存入参。</summary>
public sealed record SaveEnvironmentInput
{
    /// <summary>为空表示新建；有值表示更新。</summary>
    public long? Id { get; init; }

    /// <summary>环境名称。</summary>
    public string Name { get; init; } = "";

    /// <summary>变量列表。</summary>
    public IReadOnlyList<VariableItem> Variables { get; init; } = Array.Empty<VariableItem>();

    /// <summary>TLS 配置；null 使用空路径。</summary>
    public TlsConfig? Tls { get; init; }

    /// <summary>Cookie 罐；更新时 null 保持原值，新建时 null 使用空罐。</summary>
    public CookieJar? Cookies { get; init; }

    /// <summary>保存后是否设为激活环境。</summary>
    public bool MakeActive { get; init; }
}
