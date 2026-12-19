namespace TinyPost.Core.Models;

/// <summary>已保存请求项（saved_requests 行 DTO）。</summary>
public sealed record SavedRequest(
    long Id,
    long? CollectionId,
    string Name,
    HttpMethod Method,
    string Url,
    IReadOnlyList<HeaderItem> Headers,
    string Body,
    AuthConfig Auth,
    IReadOnlyList<QueryItem> Query,
    RequestMeta Meta,
    int SortOrder,
    string CreatedAt);
