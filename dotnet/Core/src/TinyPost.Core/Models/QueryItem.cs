namespace TinyPost.Core.Models;

/// <summary>查询参数行；<paramref name="Enabled"/> 缺省为 true。</summary>
public sealed record QueryItem(string Key, string Value, bool Enabled = true);
