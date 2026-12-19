namespace TinyPost.Core.Models;

/// <summary>集合运行单步状态（业务枚举池；不持久化）。</summary>
public enum RunStepStatus
{
    Pending,
    Sending,
    Succeeded,
    Stopped,
    Failed,
    Cancelled,
}
