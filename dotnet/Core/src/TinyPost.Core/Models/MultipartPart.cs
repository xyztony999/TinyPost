namespace TinyPost.Core.Models;

/// <summary>multipart 构造部件（纯函数入参）。</summary>
public sealed record MultipartPart
{
    /// <summary>构造空部件。</summary>
    public MultipartPart()
    {
    }

    /// <summary>按位置参数构造部件。</summary>
    public MultipartPart(string Name, byte[] Data, string? FileName = null, string? ContentType = null)
    {
        this.Name = Name;
        this.Data = Data ?? Array.Empty<byte>();
        this.FileName = FileName;
        this.ContentType = ContentType;
    }

    /// <summary>部件字段名。</summary>
    public string Name { get; init; } = "";

    /// <summary>部件字节内容。</summary>
    public byte[] Data { get; init; } = Array.Empty<byte>();

    /// <summary>文件部件文件名；文本部件为 null。</summary>
    public string? FileName { get; init; }

    /// <summary>文件部件 Content-Type；缺省 application/octet-stream。</summary>
    public string? ContentType { get; init; }
}
