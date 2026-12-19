namespace TinyPost.Core.Models;

/// <summary>URL 拆分结果（base + query + hash）。</summary>
public sealed record SplitUrlResult(string Base, string Query, string Hash);
