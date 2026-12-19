using Avalonia.Controls;
using TinyPost.App.Shared.Platform;

namespace TinyPost.Avalonia.Services;

/// <summary>Avalonia 剪贴板端口实现（TopLevel.Clipboard.SetTextAsync）。</summary>
public sealed class ClipboardService : IClipboardService
{
    private readonly Window _window;

    public ClipboardService(Window window)
    {
        _window = window;
    }

    public async Task SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        var clipboard = _window.Clipboard ?? throw new InvalidOperationException("剪贴板不可用");
        await clipboard.SetTextAsync(text ?? "");
    }
}
