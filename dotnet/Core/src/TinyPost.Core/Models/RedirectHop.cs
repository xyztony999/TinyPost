namespace TinyPost.Core.Models;

/// <summary>重定向链逐跳记录。</summary>
public sealed record RedirectHop(int Status, string Url, string Location);
