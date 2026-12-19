namespace TinyPost.Core.Models;

/// <summary>JSONPath 提取规则（写回到环境变量）。</summary>
public sealed record ExtractRule(string Path, string Variable, bool Enabled = true);
