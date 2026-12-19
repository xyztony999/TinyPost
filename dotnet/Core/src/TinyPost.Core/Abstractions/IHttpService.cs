using TinyPost.Core.Models;

namespace TinyPost.Core.Abstractions;

/// <summary>HTTP 传输引擎（超时、重定向链、TLS、取消、Set-Cookie、二进制缓存）。</summary>
public interface IHttpService
{
    /// <summary>发送一次 HTTP 请求并返回响应载荷；失败抛 <see cref="TinyPostException"/>，取消抛 <see cref="OperationCanceledException"/>。</summary>
    Task<HttpResponsePayload> SendAsync(HttpRequestPayload payload, CancellationToken cancellationToken = default);

    /// <summary>取消指定 requestId 的在途请求（null 取消最近一个）；找到并触发取消返回 true。</summary>
    bool Cancel(string? requestId = null);

    /// <summary>将指定 requestId 的最新二进制响应原始字节写入目标路径；无缓存返回 false。</summary>
    Task<bool> SaveBinaryResponseAsync(string requestId, string destinationPath, CancellationToken cancellationToken = default);
}
