namespace TinyPost.App.Shared;

/// <summary>
/// 双端共用的动效节拍（「墨水与纸」动效语言：短、快出、不弹跳）。
/// Windows（WinUI 3）与 Linux（Avalonia）壳层按同一组时长播放，保证两端观感一致。
/// </summary>
public static class Motion
{
    /// <summary>页面切换：旧页原地淡出时长（毫秒）。同 WinUI Frame 默认导航过渡（dev-toolbox 侧栏切换即此）。</summary>
    public const int PageOutMs = 150;

    /// <summary>页面切换：新页自下方滑入时长（毫秒）。滑入前新页在下方候场（与旧页淡出同时进行）。</summary>
    public const int PageInMs = 300;

    /// <summary>页面切换：新页入场起始位移（逻辑像素，自下方滑到 0）。</summary>
    public const double PageSlidePx = 140;

    /// <summary>页面切换缓动：旧页淡出 cubic-bezier(0.7, 0, 1, 0.5)；新页滑入 cubic-bezier(0.1, 0.9, 0.2, 1.0)。</summary>
    public static readonly (double X1, double Y1, double X2, double Y2) PageOutEase = (0.7, 0.0, 1.0, 0.5);

    public static readonly (double X1, double Y1, double X2, double Y2) PageInEase = (0.1, 0.9, 0.2, 1.0);

    /// <summary>弹层遮罩淡入时长。</summary>
    public const int BackdropInMs = 160;

    /// <summary>弹层卡片淡入 + 上浮时长。</summary>
    public const int DialogInMs = 220;

    public const double DialogSlidePx = 12;

    /// <summary>弹层关闭：遮罩淡出时长，卡片随遮罩一同淡出（Windows 端由 ContentDialog 自带的关闭动画承担）。</summary>
    public const int DialogOutMs = 160;

    /// <summary>insecure 警示条 / 运行结果面板等横幅进入时长。</summary>
    public const int BannerInMs = 200;

    public const double BannerSlidePx = 6;

    public const int ToastInMs = 180;

    public const int ToastOutMs = 140;

    public const double ToastSlidePx = 8;

    /// <summary>启动加载遮罩淡出时长。</summary>
    public const int OverlayOutMs = 220;

    /// <summary>响应到达：响应内容淡入时长。</summary>
    public const int ResponseInMs = 200;

    /// <summary>标签页内容切换 / 列表项进入时长。</summary>
    public const int ItemInMs = 160;

    public const double ItemSlidePx = 4;

    private static bool _reducedMotion;

    /// <summary>系统开启「减少动态效果」时为 true：所有壳层动效即时完成，只保留状态变化。</summary>
    public static bool ReducedMotion => _reducedMotion;

    /// <summary>减少动态效果状态变化（启动时检测或窗口重新激活时复查）。</summary>
    public static event EventHandler? ReducedMotionChanged;

    public static void SetReducedMotion(bool reduced)
    {
        if (_reducedMotion == reduced) return;
        _reducedMotion = reduced;
        ReducedMotionChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>
    /// 测试 / 无障碍兜底开关：环境变量 TINYPOST_REDUCED_MOTION=1 强制关闭动效、=0 强制开启；
    /// 未设置时返回 null，由壳层按系统设置决定。
    /// </summary>
    public static bool? ReducedMotionOverride
    {
        get
        {
            var raw = Environment.GetEnvironmentVariable("TINYPOST_REDUCED_MOTION")?.Trim();
            if (raw is "1" or "true") return true;
            if (raw is "0" or "false") return false;
            return null;
        }
    }
}
