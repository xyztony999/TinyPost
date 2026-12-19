namespace TinyPost.Core.Models;

/// <summary>排序回填结果行。</summary>
public sealed record AssignedRequestOrder
{
    /// <summary>构造空行。</summary>
    public AssignedRequestOrder()
    {
    }

    /// <summary>按位置参数构造。</summary>
    public AssignedRequestOrder(long Id, long? CollectionId, long SortOrder)
    {
        this.Id = Id;
        this.CollectionId = CollectionId;
        this.SortOrder = SortOrder;
    }

    /// <summary>请求项 id。</summary>
    public long Id { get; init; }

    /// <summary>所属集合 id（可空）。</summary>
    public long? CollectionId { get; init; }

    /// <summary>分配的排序号（组内 0 起连续）。</summary>
    public long SortOrder { get; init; }
}
