using Avalonia;
using Avalonia.Headless;
using TinyPost.Avalonia;

[assembly: AvaloniaTestApplication(typeof(TinyPost.Avalonia.Tests.TestApp))]

namespace TinyPost.Avalonia.Tests;

/// <summary>无头测试宿主：复用真实 App（样式 / 动效），窗口由各测试自行创建。</summary>
public sealed class TestApp : App
{
    /// <summary>
    /// 用例也要读像素：关闭哑绘制、启用 Skia 软件渲染，与 Program 探针一致。
    /// 只查属性值守不住主题层的问题（属性对、像素错），PixelProbe 断言的是真实画出来的颜色。
    /// </summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .UseSkia();
}
