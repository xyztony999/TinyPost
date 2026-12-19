namespace TinyPost.Core.Models;

/// <summary>multipart 部件传输载荷（已渲染，未读盘）。</summary>
public sealed record MultipartPartPayload(
    string Name,
    string? Text = null,
    string? FilePath = null,
    string? FileName = null,
    string? ContentType = null);
