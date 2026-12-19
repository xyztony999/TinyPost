namespace TinyPost.Core.Models;

/// <summary>集合运行状态（业务枚举池；不持久化）。</summary>
public enum CollectionRunStatus
{
    Pending,
    Running,
    Completed,
    Stopped,
    Cancelled,
}
