namespace TinyPost.Core.Models;

/// <summary>请求执行运行态（业务枚举池；不持久化）。</summary>
public enum RequestExecutionStatus
{
    Pending,
    Sending,
    Completed,
    Failed,
    Cancelled,
}
