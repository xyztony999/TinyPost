namespace TinyPost.Core.Models;

/// <summary>提取结果（单条规则命中/失败）。</summary>
public sealed record ExtractionHit(string Variable, string Path, bool Ok, string? Value = null, string? Error = null);
