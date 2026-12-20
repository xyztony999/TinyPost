using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using TinyPost.Avalonia.Services;
using TinyPost.App.Shared;
using TinyPost.App.Shared.ViewModels;

namespace TinyPost.Avalonia;

/// <summary>
/// 主窗口的命令式动效：页面切换 / Toast / 启动遮罩 / 弹层 / 警示条 / 运行面板 / 标签页内容 / 响应到达。
/// 触发源统一是 ViewModel 属性，节拍取自共享的 Motion 令牌，与 Windows 端一致。
/// 动画期间属性的基值保持「起始态」，动画一停（播完或被取消）基值立刻写成「终态」——
/// 所以首帧到来前不会闪现终态，最后一帧之后也不会跳回起始态，且不依赖动画时钟与渲染的先后顺序。
/// 位移动的是元素上 TranslateTransform 的 Y：Avalonia 11 的关键帧动画不支持直接动 RenderTransform。
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>每个元素同一时刻至多一个动效；接管元素时先取消旧的，新的从当前显示值出发。</summary>
    private readonly Dictionary<Control, CancellationTokenSource> _motion = new();

    private CancellationTokenSource? _pageMotion;
    private Control? _shownPage;
    private bool _wasModalOpen;
    private DateTimeOffset _motionCheckedAt = DateTimeOffset.MinValue;

    private Control PageFor(AppPage page) => page switch
    {
        AppPage.Settings => SettingsPage,
        AppPage.About => AboutPage,
        _ => WorkspacePage,
    };

    private Control[] Pages => new Control[] { WorkspacePage, SettingsPage, AboutPage };

    /// <summary>把本次切换之外的第 3 页归位：连跳几次后它不参与收尾，会停在「透明但仍可命中」的状态盖住当前页。</summary>
    private void ParkOtherPages(Control? from, Control to)
    {
        foreach (var page in Pages)
        {
            if (ReferenceEquals(page, from) || ReferenceEquals(page, to)) continue;
            Stop(page);
            SetRest(page);
            page.IsVisible = false;
        }
    }

    private void InitializeMotion()
    {
        Motion.ReducedMotionChanged -= OnReducedMotionChanged;
        Motion.ReducedMotionChanged += OnReducedMotionChanged;
        var forced = Motion.ReducedMotionOverride;
        if (forced is not null || OperatingSystem.IsWindows())
        {
            Motion.SetReducedMotion(forced ?? MotionPreferences.DetectReducedMotion());
        }
        else
        {
            // Linux 检测要起子进程：先按默认值（允许动画），结果回来再更正
            Motion.SetReducedMotion(forced ?? false);
            _ = RefreshMotionPreferenceAsync();
        }
        ApplyMotionClass();
        OnCurrentPageChanged();
    }

    /// <summary>窗口重新激活时复查系统设置（用户可能刚在系统里关掉动画）；至少间隔 3 秒，避免频繁起子进程。</summary>
    private void OnWindowActivatedForMotion(object? sender, EventArgs e)
    {
        if (Motion.ReducedMotionOverride is not null) return;
        if (DateTimeOffset.UtcNow - _motionCheckedAt < TimeSpan.FromSeconds(3)) return;
        _motionCheckedAt = DateTimeOffset.UtcNow;
        _ = RefreshMotionPreferenceAsync();
    }

    private async Task RefreshMotionPreferenceAsync()
    {
        try
        {
            Motion.SetReducedMotion(await MotionPreferences.DetectReducedMotionAsync());
        }
        catch
        {
            // 检测失败保持现状
        }
    }

    private void OnReducedMotionChanged(object? sender, EventArgs e)
    {
        ApplyMotionClass();
        if (!Motion.ReducedMotion) return;
        // 关闭动效：中断进行中的动画，各动画的收尾逻辑会把状态直接落到终态
        _pageMotion?.Cancel();
        foreach (var motion in _motion.Values) motion.Cancel();
    }

    private void ApplyMotionClass()
    {
        // 列表项的样式进入动画（App.axaml）只在根窗口带 motion 类时生效
        Classes.Set("motion", !Motion.ReducedMotion);
    }

    // ---------- 页面切换 ----------

    private void OnCurrentPageChanged()
    {
        var to = PageFor(ViewModel.CurrentPage);
        var from = _shownPage;
        _shownPage = to;
        // 先记下两页当前显示值，再取消旧动画：被打断的切换正处在半透明途中，新动画要从这里接着走
        var fromState = from is null ? default : Capture(from);
        var toState = Capture(to);
        var previous = _pageMotion;
        _pageMotion = null;
        previous?.Cancel();
        if (from is null || ReferenceEquals(from, to) || Motion.ReducedMotion)
        {
            foreach (var page in Pages)
            {
                Stop(page);
                SetRest(page);
                page.IsVisible = ReferenceEquals(page, to);
            }
            return;
        }

        var motion = _pageMotion = new CancellationTokenSource();
        Stop(from);
        Stop(to);
        ParkOtherPages(from, to);
        SetBase(from, fromState);
        SetBase(to, toState);
        _ = TransitionPagesAsync(from, to, motion);
    }

    /// <summary>
    /// 页面切换：同 Windows 端（WinUI Frame 默认导航过渡，EntranceNavigationTransitionInfo）。
    /// 旧页在 150ms 内原地淡出；新页同时在下方 PageSlidePx 处透明候场，旧页淡出结束那一刻显现（不渐显），
    /// 再以 300ms 强减速样条滑到静止。两段首尾相接，没有空档，也没有两页同时半透明的发虚。
    /// </summary>
    private async Task TransitionPagesAsync(Control from, Control to, CancellationTokenSource motion)
    {
        var token = motion.Token;
        try
        {
            SetBase(to, 0, Motion.PageSlidePx);
            to.IsVisible = true;
            // 等旧页真正淡完（以动画时钟为准）再让新页显现：用固定延时会在旧页还半透明时就把新页盖上来
            await SlideOpacityAsync(from, 0, Motion.PageOutMs, Motion.PageOutEase, token);
            token.ThrowIfCancellationRequested();
            to.Opacity = 1;
            await SlideOffsetAsync(to, 0, Motion.PageInMs, Motion.PageInEase, token);
            token.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            // 关闭动效：下方直接落到终态
        }
        if (!ReferenceEquals(_pageMotion, motion)) return;
        _pageMotion = null;
        Stop(from);
        Stop(to);
        SetRest(from);
        SetRest(to);
        ParkOtherPages(from, to);
        from.IsVisible = false;
        to.IsVisible = true;
    }

    // ---------- Toast ----------

    private void OnToastVisibilityChanged()
    {
        // 接管前先记下当前显示值：淡出途中来了新提示时，从半透明状态回升
        var current = Capture(ToastHost);
        var motion = TakeOver(ToastHost);
        if (ViewModel.IsToastVisible)
        {
            _ = ShowToastAsync(motion, ToastHost.IsVisible ? current : new MotionState(0, Motion.ToastSlidePx));
        }
        else
        {
            _ = HideToastAsync(motion);
        }
    }

    private async Task ShowToastAsync(CancellationTokenSource motion, MotionState start)
    {
        SetBase(ToastHost, start);
        ToastHost.IsVisible = true;
        if (!Motion.ReducedMotion) await SlideAsync(ToastHost, 1, 0, Motion.ToastInMs, motion.Token);
        if (!Release(ToastHost, motion)) return;
        SetRest(ToastHost);
        ToastHost.IsVisible = true;
    }

    private async Task HideToastAsync(CancellationTokenSource motion)
    {
        if (!Motion.ReducedMotion && ToastHost.IsVisible) await SlideAsync(ToastHost, 0, 0, Motion.ToastOutMs, motion.Token);
        if (!Release(ToastHost, motion)) return;
        SetRest(ToastHost);
        ToastHost.IsVisible = false;
    }

    // ---------- 启动加载遮罩 ----------

    private async void OnInitializedChanged()
    {
        var motion = TakeOver(StartupOverlay);
        if (!ViewModel.IsInitialized)
        {
            SetRest(StartupOverlay);
            StartupOverlay.IsVisible = true;
            return;
        }
        if (!Motion.ReducedMotion) await SlideAsync(StartupOverlay, 0, 0, Motion.OverlayOutMs, motion.Token);
        if (!Release(StartupOverlay, motion)) return;
        SetRest(StartupOverlay);
        StartupOverlay.IsVisible = false;
    }

    // ---------- 弹层 / insecure 警示条 / 运行面板 ----------

    private void OnModalChanged()
    {
        var open = ViewModel.IsAnyModalOpen;
        var opening = open && !_wasModalOpen;
        var closing = !open && _wasModalOpen;
        _wasModalOpen = open;
        ModalBackdrop.IsHitTestVisible = true;
        if (Motion.ReducedMotion)
        {
            // 关掉动效：随状态即时显示 / 隐藏
            ReleaseAll(ModalBackdrop, ModalCard);
            ModalBackdrop.IsVisible = open;
            return;
        }
        if (opening)
        {
            // 遮罩淡入，卡片上浮进入。淡出途中又打开时从当时的显示值回升，不先掉回全隐
            var fadingOut = ModalBackdrop.IsVisible;
            ModalBackdrop.IsVisible = true;
            _ = AppearFromAsync(ModalBackdrop, fadingOut ? Capture(ModalBackdrop) : new MotionState(0, 0), Motion.BackdropInMs);
            _ = AppearFromAsync(ModalCard, fadingOut ? Capture(ModalCard) : new MotionState(0, Motion.DialogSlidePx), Motion.DialogInMs);
            return;
        }
        if (closing)
        {
            _ = HideModalAsync();
            return;
        }
        // 切换到另一个弹层：保持可见，只换内容，不播动画
        ReleaseAll(ModalBackdrop, ModalCard);
        ModalBackdrop.IsVisible = open;
    }

    /// <summary>弹层关闭：遮罩淡出，卡片在遮罩里随之一同淡出；淡出途中不再拦截点击，底下的页面已经可以操作。</summary>
    private async Task HideModalAsync()
    {
        // 接管前先记下当前显示值：进入动画还没播完就关闭时，从半透明状态接着淡出，不闪到全显
        var current = Capture(ModalBackdrop);
        var motion = TakeOver(ModalBackdrop);
        SetBase(ModalBackdrop, current);
        ModalBackdrop.IsHitTestVisible = false;
        await SlideAsync(ModalBackdrop, 0, 0, Motion.DialogOutMs, motion.Token);
        if (!Release(ModalBackdrop, motion)) return; // 被新的动效接管（淡出途中又打开）：由它收尾
        ModalBackdrop.IsVisible = false;
        ModalBackdrop.IsHitTestVisible = true;
    }

    private void OnInsecureWarningChanged()
    {
        if (ViewModel.IsInsecureWarningVisible && !Motion.ReducedMotion)
        {
            // 警示条贴在工具栏下方：自上方落下
            _ = AppearAsync(InsecureBanner, -Motion.BannerSlidePx, Motion.BannerInMs);
            return;
        }
        ReleaseAll(InsecureBanner);
    }

    private void OnRunPanelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(RunPanelViewModel.IsVisible)) return;
        if (ViewModel.RunPanel.IsVisible && !Motion.ReducedMotion)
        {
            _ = AppearAsync(RunPanelCard, Motion.ItemSlidePx, Motion.ItemInMs);
            return;
        }
        ReleaseAll(RunPanelCard);
    }

    // ---------- 标签页内容 / 响应到达 ----------

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RequestEditorViewModel.SelectedTabIndex))
        {
            PlayTabEnter(EditorTabs, ViewModel.Editor.SelectedTabIndex);
        }
    }

    private void OnResponsePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ResponseViewModel.Version))
        {
            _ = AppearAsync(ResponseContent, Motion.ItemSlidePx, Motion.ResponseInMs);
        }
        else if (e.PropertyName == nameof(ResponseViewModel.SelectedTabIndex))
        {
            PlayTabEnter(ResponseTabs, ViewModel.Response.SelectedTabIndex);
        }
    }

    private void PlayTabEnter(TabControl tabs, int index)
    {
        if (Motion.ReducedMotion) return;
        if (index < 0 || index >= tabs.Items.Count || tabs.Items[index] is not TabItem { Content: Control content }) return;
        _ = AppearAsync(content, Motion.ItemSlidePx, Motion.ItemInMs);
    }

    // ---------- 动画原语 ----------

    private readonly record struct MotionState(double Opacity, double OffsetY);

    private static MotionState Capture(Control target) => new(target.Opacity, CurrentOffsetY(target));

    private static double CurrentOffsetY(Control target) => (target.RenderTransform as TranslateTransform)?.Y ?? 0;

    /// <summary>取元素上的位移变换；没有且需要位移时才创建。</summary>
    private static TranslateTransform TransformOf(Control target)
    {
        if (target.RenderTransform is TranslateTransform existing) return existing;
        var transform = new TranslateTransform();
        target.RenderTransform = transform;
        return transform;
    }

    private static void SetBase(Control target, double opacity, double offsetY) => SetBase(target, new MotionState(opacity, offsetY));

    private static void SetBase(Control target, MotionState state)
    {
        target.Opacity = state.Opacity;
        if (state.OffsetY == 0 && target.RenderTransform is null) return;
        TransformOf(target).Y = state.OffsetY;
    }

    /// <summary>恢复静止态：完全不透明、无位移变换。只在元素没有进行中的动画时调用。</summary>
    private static void SetRest(Control target)
    {
        target.Opacity = 1;
        target.RenderTransform = null;
    }

    /// <summary>接管元素上的动效：取消旧的（其收尾会把基值落到终态），登记新的。</summary>
    private CancellationTokenSource TakeOver(Control target)
    {
        Stop(target);
        var motion = new CancellationTokenSource();
        _motion[target] = motion;
        return motion;
    }

    /// <summary>停止元素上的动效。元素须已由调用方置于起始态时，应先 Capture 再 Stop。</summary>
    private void Stop(Control? target)
    {
        if (target is not null && _motion.Remove(target, out var motion)) motion.Cancel();
    }

    /// <summary>动效收尾：仍是该动效在接管才恢复静止态，返回是否由它收尾。</summary>
    private bool Release(Control target, CancellationTokenSource motion)
    {
        if (!_motion.TryGetValue(target, out var current) || !ReferenceEquals(current, motion)) return false;
        _motion.Remove(target);
        SetRest(target);
        return true;
    }

    private void ReleaseAll(params Control[] targets)
    {
        foreach (var target in targets)
        {
            Stop(target);
            SetRest(target);
        }
    }

    /// <summary>条件出现的元素进入：先置于起始态（透明 + 位移），再滑到静止态。可见性由调用方 / 绑定负责。</summary>
    private Task AppearAsync(Control target, double fromOffsetY, int milliseconds) =>
        AppearFromAsync(target, new MotionState(0, fromOffsetY), milliseconds);

    /// <summary>从指定起始显示值滑到静止态；start 应在接管之前取好（见 Capture）。</summary>
    private async Task AppearFromAsync(Control target, MotionState start, int milliseconds)
    {
        var motion = TakeOver(target);
        SetBase(target, start);
        await SlideAsync(target, 1, 0, milliseconds, motion.Token);
        Release(target, motion);
    }

    /// <summary>
    /// 从元素当前显示值滑向目标值；动画一停（播完或被取消）就把基值写成目标值。
    /// 调用前元素应处于起始值（必要时先 Capture / SetBase），这样首帧到来前显示的就是起始态。
    /// </summary>
    private static async Task SlideAsync(Control target, double toOpacity, double toOffsetY, int milliseconds, CancellationToken token)
    {
        // 动画期间保持同一个 TranslateTransform 实例：关键帧值写在它的 Y 上
        var transform = TransformOf(target);
        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(milliseconds),
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0),
                    Setters =
                    {
                        new Setter(Visual.OpacityProperty, target.Opacity),
                        new Setter(TranslateTransform.YProperty, transform.Y),
                    },
                },
                new KeyFrame
                {
                    Cue = new Cue(1),
                    Setters =
                    {
                        new Setter(Visual.OpacityProperty, toOpacity),
                        new Setter(TranslateTransform.YProperty, toOffsetY),
                    },
                },
            },
        };
        try
        {
            await animation.RunAsync(target, token);
        }
        catch (OperationCanceledException)
        {
            // 取消：同样落到终态
        }
        target.Opacity = toOpacity;
        transform.Y = toOffsetY;
    }

    /// <summary>把透明度从当前值按给定样条淡到目标值（只动透明度，不动位移）。</summary>
    private static async Task SlideOpacityAsync(Control target, double toOpacity, int milliseconds, (double X1, double Y1, double X2, double Y2) ease, CancellationToken token)
    {
        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(milliseconds),
            Easing = SplineEasingOf(ease),
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0),
                    Setters = { new Setter(Visual.OpacityProperty, target.Opacity) },
                },
                new KeyFrame
                {
                    Cue = new Cue(1),
                    Setters = { new Setter(Visual.OpacityProperty, toOpacity) },
                },
            },
        };
        try
        {
            await animation.RunAsync(target, token);
        }
        catch (OperationCanceledException)
        {
            // 取消：同样落到终态
        }
        target.Opacity = toOpacity;
    }

    /// <summary>把 TranslateY 从当前值按给定样条滑到目标值（只动位移，不动透明度）。</summary>
    private static async Task SlideOffsetAsync(Control target, double toOffsetY, int milliseconds, (double X1, double Y1, double X2, double Y2) ease, CancellationToken token)
    {
        // 动画期间保持同一个 TranslateTransform 实例：关键帧值写在它的 Y 上
        var transform = TransformOf(target);
        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(milliseconds),
            Easing = SplineEasingOf(ease),
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0),
                    Setters = { new Setter(TranslateTransform.YProperty, transform.Y) },
                },
                new KeyFrame
                {
                    Cue = new Cue(1),
                    Setters = { new Setter(TranslateTransform.YProperty, toOffsetY) },
                },
            },
        };
        try
        {
            await animation.RunAsync(target, token);
        }
        catch (OperationCanceledException)
        {
            // 取消：同样落到终态
        }
        transform.Y = toOffsetY;
    }

    /// <summary>三次贝塞尔缓动（SplineEasing 的四参构造有赋值笔误，逐项设置属性）。</summary>
    private static SplineEasing SplineEasingOf((double X1, double Y1, double X2, double Y2) ease) => new()
    {
        X1 = ease.X1,
        Y1 = ease.Y1,
        X2 = ease.X2,
        Y2 = ease.Y2,
    };
}
