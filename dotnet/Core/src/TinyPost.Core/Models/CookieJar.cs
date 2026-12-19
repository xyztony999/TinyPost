namespace TinyPost.Core.Models;

/// <summary>Cookie 罐（1:1 归属环境，按环境隔离）；<see cref="Items"/> 缺省为空列表。</summary>
public sealed record CookieJar
{
    /// <summary>构造空罐（启用、无条目）。</summary>
    public CookieJar()
    {
        Enabled = true;
        Items = Array.Empty<StoredCookie>();
    }

    /// <summary>构造 Cookie 罐；<paramref name="Items"/> 为 null 时使用空列表。</summary>
    public CookieJar(bool Enabled, IReadOnlyList<StoredCookie>? Items = null)
    {
        this.Enabled = Enabled;
        this.Items = Items ?? Array.Empty<StoredCookie>();
    }

    /// <summary>是否启用 Cookie 罐，缺省 true。</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Cookie 条目列表。</summary>
    public IReadOnlyList<StoredCookie> Items { get; init; } = Array.Empty<StoredCookie>();
}
