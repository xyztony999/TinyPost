namespace TinyPost.Core.Models;

/// <summary>历史追加入参。</summary>
public sealed record HistoryAppendInput(
    HttpMethod Method,
    string Url,
    IReadOnlyList<HeaderItem> RequestHeaders,
    string RequestBody,
    AuthConfig Auth,
    IReadOnlyList<QueryItem> Query,
    RequestMeta Meta,
    HttpResponsePayload Response);
