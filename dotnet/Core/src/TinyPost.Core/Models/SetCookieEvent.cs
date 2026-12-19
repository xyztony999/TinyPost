namespace TinyPost.Core.Models;

/// <summary>Set-Cookie 事件（写入 Cookie 罐的原始行）。</summary>
public sealed record SetCookieEvent(string Url, string Line);
