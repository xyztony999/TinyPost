namespace TinyPost.Core.Models;

/// <summary>历史条目 DTO（request_history 行，不可变快照）。</summary>
public sealed record HistoryEntry(
    long Id,
    HttpMethod Method,
    string Url,
    IReadOnlyList<HeaderItem> RequestHeaders,
    string RequestBody,
    AuthConfig Auth,
    IReadOnlyList<QueryItem> Query,
    RequestMeta Meta,
    int? Status,
    IReadOnlyDictionary<string, string> ResponseHeaders,
    string ResponseBody,
    long? DurationMs,
    string CreatedAt)
{
    /// <summary>由 <see cref="Status"/> 派生的历史状态：2xx/3xx 成功、4xx 客户端错误、5xx 服务端错误、null 失败。</summary>
    public HistoryStatus StatusKind => Status switch
    {
        null => HistoryStatus.Failed,
        >= 200 and < 400 => HistoryStatus.Success,
        >= 400 and < 500 => HistoryStatus.ClientError,
        >= 500 and < 600 => HistoryStatus.ServerError,
        _ => HistoryStatus.Failed,
    };
}
