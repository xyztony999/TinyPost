namespace TinyPost.Core.Models;

/// <summary>multipart 构造结果。</summary>
public sealed record MultipartBuild
{
    /// <summary>完整请求体字节。</summary>
    public byte[] Body { get; init; } = Array.Empty<byte>();

    /// <summary>含 boundary 的 Content-Type 头值。</summary>
    public string ContentType { get; init; } = "";

    /// <summary>使用的 boundary。</summary>
    public string Boundary { get; init; } = "";
}
