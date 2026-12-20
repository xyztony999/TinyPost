using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;

namespace TinyPost.WinUI.E2E;

/// <summary>WinUI 3 客户端 UIA 驱动：启动隔离数据目录的进程，封装查找/点击/输入/等待/截图。</summary>
public sealed class WinUiE2ESession : IDisposable
{
    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    static WinUiE2ESession()
    {
        try
        {
            // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2：让 GetWindowRect/PrintWindow 使用物理像素，避免 150% 缩放下截图被裁剪
            if (!SetProcessDpiAwarenessContext(new IntPtr(-4)))
            {
                SetProcessDPIAware();
            }
        }
        catch
        {
            try
            {
                SetProcessDPIAware();
            }
            catch
            {
                // 忽略
            }
        }
    }

    private readonly UIA3Automation _automation = new();
    private readonly IReadOnlyDictionary<string, string>? _environment;
    private Application? _app;
    private Process? _process;
    private Window? _window;

    public WinUiE2ESession(string dataDir, string outputDir, IReadOnlyDictionary<string, string>? environment = null)
    {
        DataDir = dataDir;
        OutputDir = outputDir;
        _environment = environment;
        ExePath = FindExe();
    }

    public string DataDir { get; }

    public string OutputDir { get; }

    public string ExePath { get; }

    public Window Window => _window ?? throw new InvalidOperationException("应用尚未启动");

    public void Start()
    {
        Directory.CreateDirectory(DataDir);
        var psi = new ProcessStartInfo
        {
            FileName = ExePath,
            WorkingDirectory = Path.GetDirectoryName(ExePath)!,
            UseShellExecute = false,
        };
        psi.Environment["TINYPOST_DATA_DIR"] = DataDir;
        if (_environment is not null)
        {
            foreach (var pair in _environment) psi.Environment[pair.Key] = pair.Value;
        }
        _process = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 TinyPost.WinUI.exe");
        _app = Application.Attach(_process);
        _window = _app.GetMainWindow(_automation, TimeSpan.FromSeconds(30))
            ?? throw new InvalidOperationException("未找到 TinyPost 主窗口");
        _window.SetForeground();
        WaitUntil(() => TryFind(Window, ControlType.Button, "发送") is { IsEnabled: true }, TimeSpan.FromSeconds(30), "主窗口初始化完成（发送按钮可用）");
    }

    public void Stop()
    {
        if (_app is null) return;
        try
        {
            Window.SetForeground();
            Window.Patterns.Window.Pattern.Close();
        }
        catch
        {
            try
            {
                _app.Close();
            }
            catch
            {
                // 忽略
            }
        }
        try
        {
            _process?.WaitForExit(8000);
        }
        catch
        {
            // 忽略
        }
        try
        {
            if (_process is { HasExited: false })
            {
                _process.Kill(true);
                _process.WaitForExit(3000);
            }
        }
        catch
        {
            // 忽略
        }
        _window = null;
        _app = null;
        _process = null;
    }

    public void Dispose()
    {
        Stop();
        _automation.Dispose();
    }

    public static string SafeName(AutomationElement element)
    {
        try
        {
            return element.Name ?? "";
        }
        catch
        {
            return "";
        }
    }

    public static void WaitUntil(Func<bool> condition, TimeSpan timeout, string what)
    {
        var sw = Stopwatch.StartNew();
        Exception? last = null;
        while (sw.Elapsed < timeout)
        {
            try
            {
                if (condition()) return;
            }
            catch (Exception ex)
            {
                last = ex;
            }
            Thread.Sleep(120);
        }
        throw new TimeoutException($"等待超时：{what}" + (last is null ? "" : $"（{last.Message}）"));
    }

    private static string FindExe()
    {
        var fromEnv = Environment.GetEnvironmentVariable("TINYPOST_WINUI_EXE");
        if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(fromEnv)) return Path.GetFullPath(fromEnv);

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "dotnet", "Clients", "src", "TinyPost.WinUI")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException("未找到仓库根（dotnet/Clients/src/TinyPost.WinUI）");

        var candidates = new[]
        {
            Path.Combine(dir.FullName, "dotnet", "Clients", "src", "TinyPost.WinUI", "bin", "x64", "Debug", "net8.0-windows10.0.19041.0", "TinyPost.WinUI.exe"),
            Path.Combine(dir.FullName, "dotnet", "Clients", "src", "TinyPost.WinUI", "bin", "x64", "Release", "net8.0-windows10.0.19041.0", "TinyPost.WinUI.exe"),
        };
        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException("未找到 TinyPost.WinUI.exe，请先运行 dotnet build dotnet/Clients/TinyPost.Clients.sln 或设置 TINYPOST_WINUI_EXE");
    }

    public AutomationElement? TryFind(AutomationElement scope, ControlType type, string name)
    {
        return scope.FindFirstDescendant(cf => cf.ByControlType(type).And(cf.ByName(name)));
    }

    public AutomationElement Find(AutomationElement scope, ControlType type, string name, TimeSpan? timeout = null)
    {
        AutomationElement? found = null;
        WaitUntil(() =>
        {
            found = TryFind(scope, type, name);
            return found is not null;
        }, timeout ?? TimeSpan.FromSeconds(12), $"{type}「{name}」");
        return found!;
    }

    public string ClickButton(string name, AutomationElement? scope = null)
    {
        var root = scope ?? Window;
        AutomationElement? button = null;
        WaitUntil(() =>
        {
            button = TryFind(root, ControlType.Button, name);
            return button is { IsEnabled: true };
        }, TimeSpan.FromSeconds(15), $"按钮「{name}」可用");
        button!.AsButton().Invoke();
        return name;
    }

    public bool HasText(string needle, AutomationElement? scope = null)
    {
        var root = scope ?? Window;
        foreach (var element in root.FindAllDescendants())
        {
            try
            {
                var name = element.Name ?? "";
                if (name.Contains(needle, StringComparison.Ordinal)) return true;
                if (element.ControlType is ControlType.Edit or ControlType.Document)
                {
                    var text = element.AsTextBox().Text ?? "";
                    if (text.Contains(needle, StringComparison.Ordinal)) return true;
                }
            }
            catch
            {
                // 元素可能刚被销毁，继续扫描
            }
        }
        return false;
    }

    public void WaitText(string needle, bool present = true, TimeSpan? timeout = null, AutomationElement? scope = null)
    {
        WaitUntil(() => HasText(needle, scope) == present, timeout ?? TimeSpan.FromSeconds(15),
            present ? $"出现文本「{needle}」" : $"文本「{needle}」消失");
    }

    public List<AutomationElement> FindEdits(AutomationElement? scope = null)
    {
        return (scope ?? Window).FindAllDescendants(cf => cf.ByControlType(ControlType.Edit)).ToList();
    }

    public AutomationElement FindEditByPlaceholder(string placeholderPart, AutomationElement? scope = null, int ordinal = 0)
    {
        var root = scope ?? Window;
        AutomationElement? found = null;
        WaitUntil(() =>
        {
            var matches = FindEdits(root)
                .Where(e => SafeName(e).Contains(placeholderPart, StringComparison.Ordinal))
                .ToList();
            if (matches.Count > ordinal)
            {
                found = matches[ordinal];
                return true;
            }
            return false;
        }, TimeSpan.FromSeconds(12), $"输入框（占位符含「{placeholderPart}」）");
        return found!;
    }

    public void SetEditText(AutomationElement edit, string value)
    {
        try
        {
            edit.AsTextBox().Text = value;
        }
        catch
        {
            edit.Patterns.Value.Pattern.SetValue(value);
        }
        WaitUntil(() => (edit.AsTextBox().Text ?? "") == value, TimeSpan.FromSeconds(5), $"文本框值设为「{value}」");
    }

    public void SelectMethod(string method)
    {
        WaitUntil(() =>
        {
            var combos = Window.FindAllDescendants(cf => cf.ByControlType(ControlType.ComboBox)).ToList();
            foreach (var element in combos)
            {
                var combo = element.AsComboBox();
                string selected;
                try
                {
                    selected = combo.SelectedItem?.Text ?? combo.Value ?? "";
                }
                catch
                {
                    continue;
                }
                if (selected is "GET" or "POST" or "PUT" or "PATCH" or "DELETE" or "HEAD" or "OPTIONS")
                {
                    combo.Select(method);
                    return true;
                }
            }
            return false;
        }, TimeSpan.FromSeconds(12), $"方法下拉选择「{method}」");
    }

    public void SelectTab(string tabName, AutomationElement? scope = null)
    {
        var root = scope ?? Window;
        AutomationElement? tab = null;
        WaitUntil(() =>
        {
            tab = root.FindFirstDescendant(cf => cf.ByControlType(ControlType.TabItem).And(cf.ByName(tabName)));
            return tab is not null;
        }, TimeSpan.FromSeconds(12), $"标签「{tabName}」");
        try
        {
            tab!.Patterns.SelectionItem.Pattern.Select();
        }
        catch
        {
            tab!.Click();
        }
        Thread.Sleep(180);
    }

    public AutomationElement WaitDialog(string title, TimeSpan? timeout = null)
    {
        AutomationElement? dialog = null;
        WaitUntil(() =>
        {
            dialog = Window.FindFirstDescendant(cf => cf.ByControlType(ControlType.Window).And(cf.ByName(title)));
            return dialog is not null;
        }, timeout ?? TimeSpan.FromSeconds(15), $"对话框「{title}」");
        return dialog!;
    }

    public void WaitDialogGone(string title, TimeSpan? timeout = null)
    {
        WaitUntil(() => Window.FindFirstDescendant(cf => cf.ByControlType(ControlType.Window).And(cf.ByName(title))) is null,
            timeout ?? TimeSpan.FromSeconds(15), $"对话框「{title}」关闭");
    }

    public void SetCheckBox(string name, bool value, AutomationElement? scope = null)
    {
        var root = scope ?? Window;
        var element = Find(root, ControlType.CheckBox, name);
        var checkBox = element.AsCheckBox();
        if (checkBox.IsChecked != value)
        {
            checkBox.Toggle();
        }
        WaitUntil(() => checkBox.IsChecked == value, TimeSpan.FromSeconds(5), $"复选框「{name}」={(value ? "勾选" : "取消")}");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint flags);

    /// <summary>
    /// 动效走查用：触发后立刻连拍若干帧（不等前台切换、不睡眠），缩放到一半存到 motion/ 子目录。
    /// 返回每一帧抓取完成时距触发过去的毫秒数，供判断帧落在动画的哪个阶段。
    /// </summary>
    public List<long> CaptureBurst(string prefix, int frames)
    {
        var times = new List<long>(frames);
        var stopwatch = Stopwatch.StartNew();
        for (var i = 0; i < frames; i++)
        {
            CaptureTo(Path.Combine(OutputDir, "motion", $"{prefix}-{i}.png"), 0.5);
            times.Add(stopwatch.ElapsedMilliseconds);
        }
        return times;
    }

    /// <summary>
    /// 动效走查用（屏幕实拍）：页面切换这类滑入 + 淡出的过渡由合成器驱动，PrintWindow 拿到的不是屏幕上的真实合成结果
    /// （会出现两页叠在一起的错帧），所以这类过渡用 CopyFromScreen 抓窗口所在的屏幕区域，按间隔连拍并缩放到一半。
    /// 窗口须在最前面（Start 与 Capture 都会 SetForeground）。
    /// </summary>
    public List<long> CaptureBurstScreen(string prefix, int frames, int intervalMs = 40)
    {
        var times = new List<long>(frames);
        var hwnd = Window.FrameworkAutomationElement.NativeWindowHandle;
        GetWindowRect(hwnd, out var rect);
        var width = Math.Max(1, rect.Right - rect.Left);
        var height = Math.Max(1, rect.Bottom - rect.Top);
        var stopwatch = Stopwatch.StartNew();
        for (var i = 0; i < frames; i++)
        {
            using var full = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(full))
            {
                graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(width, height));
            }
            times.Add(stopwatch.ElapsedMilliseconds);
            SaveScaled(full, Path.Combine(OutputDir, "motion", $"{prefix}-{i}.png"), 0.5);
            if (i < frames - 1) Thread.Sleep(intervalMs);
        }
        return times;
    }

    /// <summary>用 PrintWindow(PW_RENDERFULLCONTENT) 直接抓窗口自身像素，后台/被遮挡也能拿到真实 UI。</summary>
    public string Capture(string fileName)
    {
        Directory.CreateDirectory(OutputDir);
        var path = Path.Combine(OutputDir, fileName);
        Window.SetForeground();
        Thread.Sleep(250);
        CaptureTo(path, 1.0);
        return path;
    }

    private void CaptureTo(string path, double scale)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        IntPtr hwnd;
        try
        {
            hwnd = Window.FrameworkAutomationElement.NativeWindowHandle;
        }
        catch
        {
            hwnd = IntPtr.Zero;
        }
        if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out var rect))
        {
            var width = Math.Max(1, rect.Right - rect.Left);
            var height = Math.Max(1, rect.Bottom - rect.Top);
            using var full = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(full))
            {
                var hdc = graphics.GetHdc();
                try
                {
                    PrintWindow(hwnd, hdc, 2);
                }
                finally
                {
                    graphics.ReleaseHdc(hdc);
                }
            }
            SaveScaled(full, path, scale);
            return;
        }
        using var fallback = Window.Capture();
        SaveScaled(fallback, path, scale);
    }

    private static void SaveScaled(Bitmap source, string path, double scale)
    {
        if (scale >= 1.0)
        {
            source.Save(path, ImageFormat.Png);
            return;
        }
        using var scaled = new Bitmap((int)Math.Round(source.Width * scale), (int)Math.Round(source.Height * scale), PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(scaled);
        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(source, 0, 0, scaled.Width, scaled.Height);
        scaled.Save(path, ImageFormat.Png);
    }
}
