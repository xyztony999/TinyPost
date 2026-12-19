namespace TinyPost.Core.Models;

/// <summary>单请求发送结果。</summary>
public sealed record SendRequestResult(
    HttpResponsePayload Response,
    HistoryEntry History,
    IReadOnlyList<ExtractionHit> ExtractionHits,
    EnvironmentInfo? UpdatedEnvironment);
