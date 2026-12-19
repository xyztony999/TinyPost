namespace TinyPost.Core.Models;

/// <summary>响应正文格式化结果；<paramref name="Language"/> 为 json / xml / text。</summary>
public sealed record BodyPresentation(string Text, string Language, string? Error = null);
