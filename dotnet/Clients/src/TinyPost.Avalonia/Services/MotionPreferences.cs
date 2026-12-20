using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TinyPost.Avalonia.Services;

/// <summary>
/// 读取系统「减少动态效果 / 动画」设置。Avalonia 11 没有跨平台的动画开关 API，需按平台自行读取：
/// Windows 查 SPI_GETCLIENTAREAANIMATION；Linux 先读 GNOME 的 enable-animations，再读 KDE 的 AnimationDurationFactor；
/// 都读不到时按「允许动画」处理。
/// </summary>
internal static class MotionPreferences
{
    public static bool DetectReducedMotion()
    {
        if (OperatingSystem.IsWindows()) return !WindowsAnimationsEnabled();
        if (OperatingSystem.IsLinux()) return !LinuxAnimationsEnabled();
        return false;
    }

    /// <summary>Linux 检测需要起子进程，放到后台线程；Windows 的 P/Invoke 即时返回，直接同步完成。</summary>
    public static Task<bool> DetectReducedMotionAsync()
    {
        if (OperatingSystem.IsWindows()) return Task.FromResult(DetectReducedMotion());
        return Task.Run(DetectReducedMotion);
    }

    [SupportedOSPlatform("windows")]
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref bool pvParam, uint fWinIni);

    [SupportedOSPlatform("windows")]
    private static bool WindowsAnimationsEnabled()
    {
        const uint SPI_GETCLIENTAREAANIMATION = 0x1042;
        var enabled = true;
        try
        {
            SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref enabled, 0);
        }
        catch
        {
            // 读取失败按系统默认（允许动画）处理
        }
        return enabled;
    }

    private static bool LinuxAnimationsEnabled()
    {
        var gnome = Run("gsettings", "get org.gnome.desktop.interface enable-animations");
        if (gnome is "true" or "false") return gnome == "true";

        var kde = Run("kreadconfig6", "--file kdeglobals --group KDE --key AnimationDurationFactor")
            ?? Run("kreadconfig5", "--file kdeglobals --group KDE --key AnimationDurationFactor");
        if (kde is not null && decimal.TryParse(kde, NumberStyles.Number, CultureInfo.InvariantCulture, out var factor))
        {
            return factor > 0;
        }
        return true;
    }

    private static string? Run(string fileName, string arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            if (process is null) return null;
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(2000))
            {
                try
                {
                    process.Kill();
                }
                catch
                {
                    // 进程已退出
                }
                return null;
            }
            return output.Status == TaskStatus.RanToCompletion ? output.Result.Trim() : null;
        }
        catch
        {
            // 未安装 gsettings / kreadconfig 等：视为未配置
            return null;
        }
    }
}
