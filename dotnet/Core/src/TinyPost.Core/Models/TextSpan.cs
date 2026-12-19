namespace TinyPost.Core.Models;

/// <summary>文本搜索命中区间（[From, To)）。</summary>
public sealed record TextSpan(int From, int To);
