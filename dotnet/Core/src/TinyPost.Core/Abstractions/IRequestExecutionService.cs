using TinyPost.Core.Models;

namespace TinyPost.Core.Abstractions;

/// <summary>单请求执行编排（渲染/准备 → 发送 → 历史 → Cookie/提取回写）。</summary>
public interface IRequestExecutionService
{
    /// <summary>渲染并准备 HTTP 传输载荷（只读、无副作用）。</summary>
    Task<HttpRequestPayload> PrepareAsync(PrepareRequestInput input, CancellationToken cancellationToken = default);

    /// <summary>执行单请求发送并落历史、回写 Cookie 与提取变量。</summary>
    Task<SendRequestResult> SendAsync(SendRequestInput input, CancellationToken cancellationToken = default);

    /// <summary>手动提取响应体到激活环境变量并持久化。</summary>
    Task<IReadOnlyList<ExtractionHit>> ExtractToActiveEnvironmentAsync(ExtractionInput input, CancellationToken cancellationToken = default);
}
