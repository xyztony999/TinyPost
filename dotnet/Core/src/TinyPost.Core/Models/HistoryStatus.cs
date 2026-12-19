namespace TinyPost.Core.Models;

/// <summary>历史状态（业务枚举池；由 request_history.status 派生）。</summary>
public enum HistoryStatus
{
    Success,
    ClientError,
    ServerError,
    Failed,
}
