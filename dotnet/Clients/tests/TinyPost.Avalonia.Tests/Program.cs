using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;

namespace TinyPost.Avalonia.Tests;

/// <summary>
/// 动效探针入口：dotnet run --project dotnet/Clients/tests/TinyPost.Avalonia.Tests -- [输出目录]。
/// 跑全部动效场景，导出每帧 PNG 与 samples.json；自包含发布后可在没有 dotnet SDK 的 Linux 上直接运行。
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        var output = args.FirstOrDefault(a => !a.StartsWith("--"))
            ?? Environment.GetEnvironmentVariable("TINYPOST_MOTION_FRAMES")
            ?? Path.Combine(Path.GetTempPath(), "tinypost-motion-frames");
        // --live：用真实平台后端开真窗口走时间轴，供外部抓屏核对真实合成器的过渡帧
        var liveIndex = Array.IndexOf(args, "--live");
        if (liveIndex >= 0)
        {
            return LiveMode.Run(liveIndex + 1 < args.Length && !args[liveIndex + 1].StartsWith("--")
                ? args[liveIndex + 1]
                : Path.Combine(Path.GetTempPath(), "tinypost-live-frames"));
        }

        Directory.CreateDirectory(output);

        // 抓帧需要真实渲染：关闭哑绘制、启用 Skia（xunit 宿主同样走 Skia，见 TestApp.BuildAvaloniaApp）
        using var done = new CancellationTokenSource();
        var exitCode = 1;
        AppBuilder.Configure<TestApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .UseSkia()
            .SetupWithoutStarting();

        // 对比主题时指定主题；不指定则跟随平台检测
        var theme = Environment.GetEnvironmentVariable("TINYPOST_MOTION_THEME");
        if (theme is "Light" or "Dark")
        {
            Application.Current!.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                Environment.SetEnvironmentVariable("TINYPOST_REDUCED_MOTION", "0");
                var results = await MotionProbe.RunAllAsync(output);
                var frames = results.Sum(pair => pair.Value.Steps.Sum(step => step.Value.Count));

                Environment.SetEnvironmentVariable("TINYPOST_REDUCED_MOTION", "1");
                var reduced = await MotionProbe.CreateWindowAsync();
                var reducedFrames = Path.Combine(output, "reduced");
                Directory.CreateDirectory(reducedFrames);
                await MotionProbe.ReducedMotionAsync(reduced, reducedFrames);
                reduced.Close();

                Console.WriteLine($"动效探针完成：{frames} 帧（含动效）+ 减少动态效果场景，输出到 {output}");
                exitCode = 0;
            }
            catch (Exception ex)
            {
                await Console.Error.WriteLineAsync(ex.ToString());
            }
            finally
            {
                (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
                done.Cancel();
            }
        });

        Dispatcher.UIThread.MainLoop(done.Token);
        return exitCode;
    }
}
