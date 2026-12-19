using TinyPost.App.Shared.Platform;
using Windows.ApplicationModel.DataTransfer;

namespace TinyPost.WinUI.Services;

/// <summary>WinUI 3 剪贴板端口实现（Clipboard.SetContent + Flush）。</summary>
public sealed class ClipboardService : IClipboardService
{
    public Task SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        var package = new DataPackage();
        package.SetText(text ?? "");
        Clipboard.SetContent(package);
        Clipboard.Flush();
        return Task.CompletedTask;
    }
}
