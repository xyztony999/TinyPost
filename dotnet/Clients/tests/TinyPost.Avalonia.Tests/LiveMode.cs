using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using TinyPost.Avalonia;
using TinyPost.App.Shared.Display;

namespace TinyPost.Avalonia.Tests;

/// <summary>
/// 真窗口模式（dotnet run -- --live [输出目录]）：用与正式应用相同的平台后端打开真实主窗口，按真实时间触发动效，
/// 在触发的那一刻把事件标记写进窗口标题。供没有 UI 自动化手段的环境核对真实合成器画出来的过渡帧——
/// WSLg 的窗口是 RAIL 远程窗口，XTest 注入的指针事件不会送达应用，只能让应用自己走时间轴；
/// 外部抓屏方每帧连同当时的窗口标题一起存档，帧就带上了「最近的触发点」，不需要对时钟。
/// </summary>
public static class LiveMode
{
    private static readonly Stopwatch Clock = new();

    public static int Run(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        using var done = new CancellationTokenSource();
        var exitCode = 1;
        // 与 TinyPost.Avalonia.Program.BuildAvaloniaApp 相同的平台后端（Linux 上是 X11 + Skia）
        AppBuilder.Configure<TestApp>()
            .UsePlatformDetect()
            .LogToTrace()
            .SetupWithoutStarting();

        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                await PlayAsync();
                exitCode = 0;
            }
            catch (Exception ex)
            {
                await Console.Error.WriteLineAsync(ex.ToString());
            }
            finally
            {
                done.Cancel();
            }
        });

        Dispatcher.UIThread.MainLoop(done.Token);
        Console.WriteLine($"真窗口时间轴结束，输出目录 {outputDir}");
        return exitCode;
    }

    private static async Task PlayAsync()
    {
        Environment.SetEnvironmentVariable("TINYPOST_DATA_DIR",
            Path.Combine(Path.GetTempPath(), "tinypost-live", Guid.NewGuid().ToString("N")));
        Environment.SetEnvironmentVariable("TINYPOST_REDUCED_MOTION", "0");
        var window = new MainWindow();
        Clock.Restart();
        window.Show();
        Mark(window, "starting");

        // 真平台没有 ForceRenderTimerTick：只跑调度队列，动画时钟由真实时间推进
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!(window.ViewModel.IsInitialized && !window.StartupOverlay.IsVisible))
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("窗口未在 30 秒内完成启动");
            await Task.Delay(15);
            Dispatcher.UIThread.RunJobs();
        }

        // 每个动效后留足静止时间：抓屏方取「标记变化后的前若干帧」，标记前的一帧即触发前的样子
        Mark(window, "ready");
        await Task.Delay(1500);

        Mark(window, "page-in");
        window.ViewModel.OpenSettingsCommand.Execute(null);
        await Task.Delay(1200);
        Mark(window, "page-back");
        window.ViewModel.BackToWorkspaceCommand.Execute(null);
        await Task.Delay(1200);

        Mark(window, "modal-in");
        window.ViewModel.EditActiveEnvironmentCommand.Execute(null);
        await Task.Delay(1200);
        Mark(window, "modal-close");
        window.ViewModel.EnvEditor.CloseCommand.Execute(null);
        await Task.Delay(1200);

        Mark(window, "toast-in");
        window.ViewModel.ShowToast("已复制项目链接", UiTone.Success);
        await Task.Delay(1200);
        Mark(window, "toast-out");
        window.ViewModel.DismissToastCommand.Execute(null);
        await Task.Delay(900);

        Mark(window, "banner-in");
        window.ViewModel.Insecure = true;
        await Task.Delay(1000);
        Mark(window, "banner-out");
        window.ViewModel.Insecure = false;
        await Task.Delay(900);

        Mark(window, "done");
        await Task.Delay(800);
        window.Close();
    }

    /// <summary>把事件标记写进窗口标题（保留 TinyPost 前缀，抓屏方据此找窗口）。</summary>
    private static void Mark(Window window, string marker) =>
        window.Title = $"TinyPost|evt={marker}|t={Clock.ElapsedMilliseconds}";
}
