namespace TinyPost.Core.Models;

/// <summary>排序回填输入行（请求项 id + 所属集合 id）。</summary>
public sealed record RequestOrderRef
{
    /// <summary>构造空行。</summary>
    public RequestOrderRef()
    {
    }

    /// <summary>按位置参数构造。</summary>
    public RequestOrderRef(long Id, long? CollectionId)
    {
        this.Id = Id;
        this.CollectionId = CollectionId;
    }

    /// <summary>请求项 id。</summary>
    public long Id { get; init; }

    /// <summary>所属集合 id（可空）。</summary>
    public long? CollectionId { get; init; }
}
