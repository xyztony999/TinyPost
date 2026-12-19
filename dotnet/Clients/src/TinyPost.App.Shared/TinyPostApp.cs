using TinyPost.App.Shared.Platform;
using TinyPost.App.Shared.ViewModels;
using TinyPost.Core;
using TinyPost.Core.Abstractions;

namespace TinyPost.App.Shared;

/// <summary>双端共享装配入口：经 Core 工厂创建服务容器并组装根 ViewModel。</summary>
public static class TinyPostApp
{
    /// <summary>使用 Core 默认数据库路径（Windows %APPDATA%/tinypost，Linux ~/.config/tinypost）装配主 ViewModel。</summary>
    public static MainViewModel CreateDefaultViewModel(IFileDialogService fileDialogService, IClipboardService clipboardService)
    {
        var core = TinyPostCoreFactory.Create(new TinyPostCoreOptions { DatabasePath = null });
        return new MainViewModel(core, fileDialogService, clipboardService);
    }
}
