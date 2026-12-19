namespace TinyPost.Core.Models;

/// <summary>请求头 / 响应快照头行；<paramref name="Enabled"/> 缺省为 true。</summary>
public sealed record HeaderItem(string Key, string Value, bool Enabled = true);
