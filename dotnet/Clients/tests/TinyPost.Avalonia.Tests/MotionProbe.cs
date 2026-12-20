using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using TinyPost.Avalonia;
using TinyPost.App.Shared.Display;
using TinyPost.App.Shared.ViewModels;
using TinyPost.Core.Models;

namespace TinyPost.Avalonia.Tests;

/// <summary>
/// 动效探针：在无头窗口上按真实时间推帧，记录关键元素每一帧的显示值。
/// 测试对记录做断言；dotnet run 时把每帧渲染成 PNG，便于人工核对（也可原样拿到 Linux 上跑）。
/// </summary>
public static class MotionProbe
{
    /// <summary>元素在某一帧的显示值：透明度、纵向位移（像素）、是否参与布局命中。</summary>
    public readonly record struct State(double Opacity, double OffsetY, bool IsVisible)
    {
        /// <summary>静止态：完全不透明且无位移。</summary>
        public bool AtRest => Opacity == 1 && OffsetY == 0;

        public static State From(Control control) => new(
            control.Opacity,
            control.RenderTransform?.Value.M32 ?? 0,
            control.IsVisible);
    }

    public sealed record Sample(string Step, int ElapsedMs, IReadOnlyList<State> States);

    public sealed class Recorder
    {
        private readonly string? _frameDir;
        private readonly string _scenario;
        private readonly Dictionary<string, List<Sample>> _samples = new();
        private int _frame;

        internal Recorder(string scenario, string? frameDir)
        {
            _scenario = scenario;
            _frameDir = frameDir;
        }

        public IReadOnlyList<Sample> this[string step] => _samples[step];

        public Sample First(string step) => _samples[step][0];

        public Sample Last(string step) => _samples[step][^1];

        /// <summary>该步骤里指定目标在动画途中的最大透明度（只统计 0 与 1 之间的值）；从未处于途中则为 null。</summary>
        public double? PeakMidOpacity(string step, int target)
        {
            double? peak = null;
            foreach (var sample in _samples[step])
            {
                var opacity = sample.States[target].Opacity;
                if (opacity is > 0.01 and < 0.99 && (peak is null || opacity > peak)) peak = opacity;
            }
            return peak;
        }

        public IEnumerable<KeyValuePair<string, List<Sample>>> Steps => _samples;

        /// <summary>记录一个步骤：第 0 帧在推渲染帧之前同步读取，之后每 intervalMs 推一帧再读。</summary>
        internal async Task RecordAsync(MainWindow window, string step, int frames, int intervalMs, Func<bool>? waitFor, params Control[] targets)
        {
            var list = _samples[step] = new List<Sample>();
            if (waitFor is not null)
            {
                // 只处理调度队列、不推渲染帧，等到目标出现再开始采样
                var deadline = DateTime.UtcNow.AddSeconds(5);
                while (!waitFor())
                {
                    if (DateTime.UtcNow > deadline) throw new TimeoutException($"等待「{step}」目标出现超时");
                    await Task.Delay(5);
                    Dispatcher.UIThread.RunJobs();
                }
            }
            // 第 0 帧不推渲染、同步读取：元素出现的那一刻是否已经处于起始态（而不是先闪现终态再开始动画）；之后每 intervalMs 推一帧再读
            for (var i = 0; i <= frames; i++)
            {
                if (i > 0)
                {
                    await Task.Delay(intervalMs);
                    Tick();
                }
                var elapsed = i * intervalMs;
                list.Add(new Sample(step, elapsed, targets.Select(State.From).ToList()));
                if (_frameDir is null) continue;
                using var bitmap = window.CaptureRenderedFrame();
                bitmap?.Save(Path.Combine(_frameDir, $"{_scenario}-{_frame++:00}-{step}+{elapsed}ms.png"));
            }
        }
    }

    /// <summary>跑一帧：处理绑定与布局 → 推进动画时钟 → 渲染。</summary>
    public static void Tick()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>等所有进行中的动效结束，再推一帧。</summary>
    public static async Task SettleAsync()
    {
        await Task.Delay(500);
        Tick();
    }

    /// <summary>创建无头主窗口并等启动遮罩淡出；overlay 若不为 null，则逐帧记录启动遮罩的显示值。</summary>
    public static async Task<MainWindow> CreateWindowAsync(List<State>? overlay = null)
    {
        {
            var dataDir = Path.Combine(Path.GetTempPath(), "tinypost-motion", Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("TINYPOST_DATA_DIR", dataDir);
            var window = new MainWindow();
            window.Show();
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (true)
            {
                Tick();
                overlay?.Add(State.From(window.StartupOverlay));
                if (window.ViewModel.IsInitialized && !window.StartupOverlay.IsVisible) break;
                if (DateTime.UtcNow > deadline) throw new TimeoutException("窗口未在 20 秒内完成启动");
                await Task.Delay(15);
            }
            return window;
        }
    }

    public static async Task<Recorder> PagesAsync(MainWindow window, string? frameDir = null)
    {
        var rec = new Recorder("pages", frameDir);
        var workspace = window.WorkspacePage;
        var settings = window.SettingsPage;
        var about = window.AboutPage;
        // 页面切换总时长 150 + 300 = 450ms，14 帧 × 40ms 覆盖完整过渡
        window.ViewModel.OpenSettingsCommand.Execute(null);
        await rec.RecordAsync(window, "workspace-to-settings", 14, 40, null, workspace, settings);
        window.ViewModel.OpenAboutCommand.Execute(null);
        await rec.RecordAsync(window, "settings-to-about", 14, 40, null, settings, about);
        window.ViewModel.BackToWorkspaceCommand.Execute(null);
        await rec.RecordAsync(window, "about-to-workspace", 14, 40, null, about, workspace);
        return rec;
    }

    public static async Task<Recorder> PagesInterruptedAsync(MainWindow window, string? frameDir = null)
    {
        var rec = new Recorder("pages-interrupted", frameDir);
        var workspace = window.WorkspacePage;
        var settings = window.SettingsPage;
        var about = window.AboutPage;

        // 设置页淡出旧页途中直接返回：新目标（工作台）回到候场位重新进场。
        // 轮询到旧页明显在半透明途中（不靠固定延时）再打断，慢机器上也不会错过中途。
        window.ViewModel.OpenSettingsCommand.Execute(null);
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (window.WorkspacePage.Opacity > 0.9 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(3);
            Tick();
        }
        if (window.WorkspacePage.Opacity is <= 0.01 or >= 0.99) throw new TimeoutException("旧页淡出未观察到中途状态");
        window.ViewModel.BackToWorkspaceCommand.Execute(null);
        await rec.RecordAsync(window, "interrupted-back", 14, 40, null, settings, workspace);

        // 同一轮调度里连跳三次，只有最后一跳的目的页可见
        window.ViewModel.OpenAboutCommand.Execute(null);
        Tick();
        window.ViewModel.BackToWorkspaceCommand.Execute(null);
        Tick();
        window.ViewModel.OpenSettingsCommand.Execute(null);
        await rec.RecordAsync(window, "rapid", 14, 40, null, workspace, settings, about);
        return rec;
    }

    public static async Task<Recorder> ToastAsync(MainWindow window, string? frameDir = null)
    {
        var rec = new Recorder("toast", frameDir);
        var toast = window.ToastHost;
        window.ViewModel.ShowToast("已复制项目链接", UiTone.Success);
        await rec.RecordAsync(window, "toast-in", 6, 40, null, toast);
        window.ViewModel.DismissToastCommand.Execute(null);
        await rec.RecordAsync(window, "toast-out", 6, 40, null, toast);
        return rec;
    }

    public static async Task<Recorder> ModalAsync(MainWindow window, string? frameDir = null)
    {
        var rec = new Recorder("modal", frameDir);
        window.ViewModel.EditActiveEnvironmentCommand.Execute(null);
        await rec.RecordAsync(window, "modal-in", 8, 40, () => window.ModalBackdrop.IsVisible, window.ModalBackdrop, window.ModalCard);
        window.ViewModel.EnvEditor.CloseCommand.Execute(null);
        await rec.RecordAsync(window, "modal-close", 5, 40, null, window.ModalBackdrop, window.ModalCard);
        return rec;
    }

    public static async Task<Recorder> BannerAsync(MainWindow window, string? frameDir = null)
    {
        var rec = new Recorder("banner", frameDir);
        var banner = window.InsecureBanner;
        window.ViewModel.Insecure = true;
        await rec.RecordAsync(window, "banner-in", 8, 40, () => banner.IsVisible, banner);
        window.ViewModel.Insecure = false;
        await rec.RecordAsync(window, "banner-out", 4, 40, () => !banner.IsVisible, banner);
        return rec;
    }

    public static async Task<Recorder> ResponseAsync(MainWindow window, string? frameDir = null)
    {
        var rec = new Recorder("response", frameDir);
        window.ViewModel.Response.ShowResponse(new HttpResponsePayload
        {
            Status = 200,
            StatusText = "OK",
            Body = "{\"ok\":true,\"source\":\"motion-probe\"}",
            DurationMs = 12,
            Url = "http://127.0.0.1:18080/probe",
            SizeBytes = 34,
            ContentType = "application/json",
        });
        await rec.RecordAsync(window, "response-in", 7, 40, null, window.ResponseContent);
        return rec;
    }

    public static async Task<Recorder> TabsAsync(MainWindow window, string? frameDir = null)
    {
        var rec = new Recorder("tabs", frameDir);
        var content = NextEditorTabContent(window);
        SwitchEditorTab(window);
        await rec.RecordAsync(window, "tab-switch", 6, 40, null, content);
        return rec;
    }

    /// <summary>切到编辑器的下一个标签并返回新标签的内容元素（编辑器启动时默认停在 Headers，固定切到某一页等于没切）。</summary>
    public static Control NextEditorTabContent(MainWindow window)
    {
        var tabs = window.EditorTabs;
        var index = (window.ViewModel.Editor.SelectedTabIndex + 1) % tabs.Items.Count;
        return (Control)((TabItem)tabs.Items[index]!).Content!;
    }

    public static void SwitchEditorTab(MainWindow window) =>
        window.ViewModel.Editor.SelectedTabIndex = (window.ViewModel.Editor.SelectedTabIndex + 1) % window.EditorTabs.Items.Count;

    public static async Task<Recorder> ReducedMotionAsync(MainWindow window, string? frameDir = null)
    {
        var rec = new Recorder("reduced", frameDir);
        var workspace = window.WorkspacePage;
        var settings = window.SettingsPage;
        window.ViewModel.OpenSettingsCommand.Execute(null);
        await rec.RecordAsync(window, "pages", 1, 40, null, workspace, settings);
        window.ViewModel.BackToWorkspaceCommand.Execute(null);
        window.ViewModel.ShowToast("已复制项目链接", UiTone.Success);
        await rec.RecordAsync(window, "toast-in", 1, 40, null, window.ToastHost);
        window.ViewModel.DismissToastCommand.Execute(null);
        window.ViewModel.EditActiveEnvironmentCommand.Execute(null);
        await rec.RecordAsync(window, "modal-in", 1, 40, () => window.ModalBackdrop.IsVisible, window.ModalBackdrop, window.ModalCard);
        window.ViewModel.EnvEditor.CloseCommand.Execute(null);
        window.ViewModel.Insecure = true;
        await rec.RecordAsync(window, "banner-in", 1, 40, () => window.InsecureBanner.IsVisible, window.InsecureBanner);
        window.ViewModel.Insecure = false;
        return rec;
    }

    /// <summary>dotnet run 入口：跑全部场景，输出每帧 PNG 与 samples.json。</summary>
    public static async Task<Dictionary<string, Recorder>> RunAllAsync(string outputDir)
    {
        var overlay = new List<State>();
        var window = await CreateWindowAsync(overlay);
        // 静止态整窗：和 Windows 端截图对比主题（TINYPOST_MOTION_THEME=Dark|Light 可指定主题）
        await SettleAsync();
        using (var ready = window.CaptureRenderedFrame()) ready?.Save(Path.Combine(outputDir, "00-ready.png"));
        var results = new Dictionary<string, Recorder>
        {
            ["pages"] = await PagesAsync(window, outputDir),
            ["pages-interrupted"] = await PagesInterruptedAsync(window, outputDir),
            ["toast"] = await ToastAsync(window, outputDir),
            ["modal"] = await ModalAsync(window, outputDir),
            ["banner"] = await BannerAsync(window, outputDir),
            ["response"] = await ResponseAsync(window, outputDir),
            ["tabs"] = await TabsAsync(window, outputDir),
        };
        window.Close();
        await File.WriteAllTextAsync(Path.Combine(outputDir, "samples.json"), JsonSerializer.Serialize(new
        {
            startupOverlay = overlay.Select(s => new { s.Opacity, s.IsVisible }),
            scenarios = results.ToDictionary(pair => pair.Key, pair => pair.Value.Steps.ToDictionary(step => step.Key, step => step.Value)),
        }, new JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));
        return results;
    }

}
