namespace TinyPost.App.Shared.Platform;

/// <summary>剪贴板平台端口（双端壳实现并注入；用于「复制 cURL」等文本复制）。</summary>
public interface IClipboardService
{
    /// <summary>把文本写入系统剪贴板；失败时抛出异常，由 ViewModel 捕获并提示「复制失败」。</summary>
    Task SetTextAsync(string text, CancellationToken cancellationToken = default);
}
