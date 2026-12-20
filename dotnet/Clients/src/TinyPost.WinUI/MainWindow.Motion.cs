using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using TinyPost.App.Shared;
using TinyPost.App.Shared.ViewModels;
using Windows.Foundation;

namespace TinyPost.WinUI;

/// <summary>
/// 主窗口的命令式动效（Storyboard）：页面切换 / Toast / 启动遮罩 / insecure 警示条 / 运行面板 / 标签页内容 / 响应到达。
/// 触发源统一是 ViewModel 属性，节拍取自共享的 Motion 令牌，与 Linux（Avalonia）端一致。
/// 动画期间属性的基值保持「起始态」，Storyboard 一停（播完或被取消）基值立刻写成「终态」——
/// 所以首帧到来前不会闪现终态，最后一帧之后也不会跳回起始态。
/// 列表项增删用 ItemsControl.ItemContainerTransitions（AddDeleteThemeTransition），弹层用 ContentDialog 自带的进出动画。
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>元素上正在进行的动效。每个元素同一时刻至多一个；接管元素时先停掉旧的，新的从当前显示值出发。</summary>
    private sealed record Running(Storyboard Storyboard, TaskCompletionSource Completion);

    private readonly Dictionary<UIElement, Running> _motion = new();
    private readonly List<ItemsControl> _motionLists = new();
    private CancellationTokenSource? _pageMotion;
    private UIElement? _shownPage;
    private DateTimeOffset _motionCheckedAt = DateTimeOffset.MinValue;

    private readonly record struct MotionState(double Opacity, double OffsetY);

    private UIElement PageFor(AppPage page) => page switch
    {
        AppPage.Settings => SettingsPage,
        AppPage.About => AboutPage,
        _ => WorkspacePage,
    };

    private UIElement[] Pages => new UIElement[] { WorkspacePage, SettingsPage, AboutPage };

    private void InitializeMotion()
    {
        Motion.ReducedMotionChanged -= OnReducedMotionChanged;
        Motion.ReducedMotionChanged += OnReducedMotionChanged;
        Motion.SetReducedMotion(Motion.ReducedMotionOverride ?? !_uiSettings.AnimationsEnabled);
        OnCurrentPageChanged();
    }

    /// <summary>窗口重新激活时复查系统设置（用户可能刚在系统里关掉动画）；至少间隔 3 秒。</summary>
    private void OnWindowActivatedForMotion(object sender, WindowActivatedEventArgs args)
    {
        if (Motion.ReducedMotionOverride is not null) return;
        if (DateTimeOffset.UtcNow - _motionCheckedAt < TimeSpan.FromSeconds(3)) return;
        _motionCheckedAt = DateTimeOffset.UtcNow;
        Motion.SetReducedMotion(!_uiSettings.AnimationsEnabled);
    }

    private void OnReducedMotionChanged(object? sender, EventArgs e)
    {
        if (!Motion.ReducedMotion) return;
        // 关闭动效：停掉进行中的动画，各动画的收尾逻辑会把状态直接落到终态
        _pageMotion?.Cancel();
        foreach (var target in _motion.Keys.ToList()) Stop(target);
        foreach (var list in _motionLists) list.ItemContainerTransitions = null;
    }

    /// <summary>列表增删过渡写在 XAML 里；系统关闭动效时在列表加载后移除（模板内的列表拿不到字段，只能走事件）。</summary>
    private void OnMotionListLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not ItemsControl items) return;
        if (!_motionLists.Contains(items)) _motionLists.Add(items);
        if (Motion.ReducedMotion) items.ItemContainerTransitions = null;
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
                page.Visibility = ReferenceEquals(page, to) ? Visibility.Visible : Visibility.Collapsed;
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

    /// <summary>把本次切换之外的第 3 页归位：连跳几次后它不参与收尾，会停在「透明但仍可命中」的状态盖住当前页。</summary>
    private void ParkOtherPages(UIElement? from, UIElement to)
    {
        foreach (var page in Pages)
        {
            if (ReferenceEquals(page, from) || ReferenceEquals(page, to)) continue;
            Stop(page);
            SetRest(page);
            page.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>
    /// 页面切换：同 WinUI Frame 的默认导航过渡（EntranceNavigationTransitionInfo，dev-toolbox 侧栏切换即此）。
    /// 同一个动画时钟起算：0–150ms 旧页原地淡出，新页同时在下方 PageSlidePx 处透明候场；
    /// 150ms 那一刻新页直接显现（离散关键帧，不渐显）并以 300ms 强减速样条滑到静止（150–450ms）。
    /// 两段首尾相接，没有空档，也没有两页同时半透明的发虚。
    /// </summary>
    private async Task TransitionPagesAsync(UIElement from, UIElement to, CancellationTokenSource motion)
    {
        SetBase(to, 0, Motion.PageSlidePx);
        to.Visibility = Visibility.Visible;
        await Task.WhenAll(
            FadeOutPageAsync(from, Motion.PageOutMs, Motion.PageOutEase),
            EnterPageAsync(to, Motion.PageOutMs, Motion.PageInMs, Motion.PageSlidePx, Motion.PageInEase));
        if (!ReferenceEquals(_pageMotion, motion)) return;
        _pageMotion = null;
        Stop(from);
        Stop(to);
        SetRest(from);
        SetRest(to);
        ParkOtherPages(from, to);
        from.Visibility = Visibility.Collapsed;
        to.Visibility = Visibility.Visible;
    }

    // ---------- Toast ----------

    private async void OnToastVisibilityChanged()
    {
        // 接管前先记下当前显示值：淡出途中来了新提示时，从半透明状态回升
        var wasVisible = ToastHost.Visibility == Visibility.Visible;
        var current = Capture(ToastHost);
        Stop(ToastHost);
        if (!ViewModel.IsToastVisible)
        {
            if (!Motion.ReducedMotion && wasVisible) await SlideAsync(ToastHost, 0, 0, Motion.ToastOutMs);
            if (ViewModel.IsToastVisible) return;
            SetRest(ToastHost);
            ToastHost.Visibility = Visibility.Collapsed;
            return;
        }
        SetBase(ToastHost, wasVisible ? current : new MotionState(0, Motion.ToastSlidePx));
        ToastHost.Visibility = Visibility.Visible;
        if (!Motion.ReducedMotion) await SlideAsync(ToastHost, 1, 0, Motion.ToastInMs);
        if (!ViewModel.IsToastVisible) return;
        SetRest(ToastHost);
    }

    // ---------- 启动加载遮罩 ----------

    private async void OnInitializedChanged()
    {
        Stop(StartupOverlay);
        if (!ViewModel.IsInitialized)
        {
            SetRest(StartupOverlay);
            StartupOverlay.Visibility = Visibility.Visible;
            return;
        }
        if (!Motion.ReducedMotion) await SlideAsync(StartupOverlay, 0, 0, Motion.OverlayOutMs);
        if (!ViewModel.IsInitialized) return;
        SetRest(StartupOverlay);
        StartupOverlay.Visibility = Visibility.Collapsed;
    }

    // ---------- insecure 警示条 / 运行面板 ----------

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
        if (e.PropertyName == nameof(RequestEditorViewModel.SelectedTabIndex)) PlayTabEnter(EditorTabs, ViewModel.Editor.SelectedTabIndex);
    }

    private void OnResponsePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ResponseViewModel.Version))
        {
            if (!Motion.ReducedMotion) _ = AppearAsync(ResponseContent, Motion.ItemSlidePx, Motion.ResponseInMs);
        }
        else if (e.PropertyName == nameof(ResponseViewModel.SelectedTabIndex))
        {
            PlayTabEnter(ResponseTabs, ViewModel.Response.SelectedTabIndex);
        }
    }

    private void PlayTabEnter(TabView tabs, int index)
    {
        if (Motion.ReducedMotion) return;
        if (tabs.ContainerFromIndex(index) is TabViewItem { Content: UIElement content })
        {
            _ = AppearAsync(content, Motion.ItemSlidePx, Motion.ItemInMs);
        }
    }

    // ---------- 动画原语 ----------

    private static MotionState Capture(UIElement target) => new(target.Opacity, CurrentOffsetY(target));

    private static double CurrentOffsetY(UIElement target) => (target.RenderTransform as CompositeTransform)?.TranslateY ?? 0;

    /// <summary>取元素上的位移变换；没有且需要位移时才创建。</summary>
    private static CompositeTransform TransformOf(UIElement target)
    {
        if (target.RenderTransform is CompositeTransform existing) return existing;
        var transform = new CompositeTransform();
        target.RenderTransform = transform;
        return transform;
    }

    private static void SetBase(UIElement target, double opacity, double offsetY) => SetBase(target, new MotionState(opacity, offsetY));

    private static void SetBase(UIElement target, MotionState state)
    {
        target.Opacity = state.Opacity;
        if (state.OffsetY == 0 && target.RenderTransform is null) return;
        TransformOf(target).TranslateY = state.OffsetY;
    }

    /// <summary>恢复静止态：完全不透明、无位移。只在元素没有进行中的动画时调用。</summary>
    private static void SetRest(UIElement target)
    {
        target.Opacity = 1;
        if (target.RenderTransform is CompositeTransform transform) transform.TranslateY = 0;
    }

    /// <summary>停止元素上的动效：Storyboard.Stop 释放动画值后把基值落到静止态。</summary>
    private void Stop(UIElement? target)
    {
        if (target is null || !_motion.Remove(target, out var running)) return;
        running.Storyboard.Stop();
        SetRest(target);
        running.Completion.TrySetResult();
    }

    private void ReleaseAll(params UIElement[] targets)
    {
        foreach (var target in targets)
        {
            Stop(target);
            SetRest(target);
        }
    }

    /// <summary>条件出现的元素进入：先置于起始态（透明 + 位移），再滑到静止态。可见性由调用方 / 绑定负责。</summary>
    private async Task AppearAsync(UIElement target, double fromOffsetY, int milliseconds)
    {
        Stop(target);
        SetBase(target, 0, fromOffsetY);
        await SlideAsync(target, 1, 0, milliseconds);
    }

    /// <summary>
    /// 从元素当前显示值滑向目标值；Storyboard 一停（播完或被取消）基值就是静止态。
    /// 调用前元素应处于起始值（必要时先 Capture / SetBase），这样首帧到来前显示的就是起始态。
    /// </summary>
    private async Task SlideAsync(UIElement target, double toOpacity, double toOffsetY, int milliseconds)
    {
        var duration = new Duration(TimeSpan.FromMilliseconds(milliseconds));
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var opacity = new DoubleAnimation { To = toOpacity, Duration = duration, EasingFunction = easing };
        Storyboard.SetTarget(opacity, target);
        Storyboard.SetTargetProperty(opacity, "Opacity");
        var offset = new DoubleAnimation { To = toOffsetY, Duration = duration, EasingFunction = easing };
        Storyboard.SetTarget(offset, target);
        Storyboard.SetTargetProperty(offset, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");
        await RunStoryboardAsync(target, new Storyboard { Children = { opacity, offset } });
    }

    /// <summary>
    /// 页面切换用：旧页从当前值按给定样条淡到透明，结束后保持透明。
    /// 不能走普通动效的收尾——普通收尾会把透明度复位为静止值 1，旧页会在滑入期间从底层重新透出来（页面背景是透明的）。
    /// </summary>
    private async Task FadeOutPageAsync(UIElement target, int milliseconds, (double X1, double Y1, double X2, double Y2) ease)
    {
        var opacity = new DoubleAnimationUsingKeyFrames();
        opacity.KeyFrames.Add(SplineKeyFrame(0, milliseconds, ease));
        Storyboard.SetTarget(opacity, target);
        Storyboard.SetTargetProperty(opacity, "Opacity");
        var storyboard = new Storyboard { Children = { opacity } };
        var running = new Running(storyboard, new TaskCompletionSource());
        storyboard.Completed += (_, _) =>
        {
            // 先把基值写成 0 再停：Stop 会回退到属性基值，顺序反了旧页会闪回不透明
            target.Opacity = 0;
            storyboard.Stop();
            if (_motion.TryGetValue(target, out var current) && ReferenceEquals(current, running)) _motion.Remove(target);
            running.Completion.TrySetResult();
        };
        try
        {
            _motion[target] = running;
            storyboard.Begin();
            await running.Completion.Task;
        }
        catch (Exception)
        {
            // 目标不在可视树等情况下 Begin 会失败：动效不成不影响功能，直接收尾
            target.Opacity = 0;
            Stop(target);
        }
    }

    /// <summary>
    /// 页面切换用新页入场：与 WinUI 导航过渡同一条时间轴——0..waitMs 透明候在 fromOffsetY，waitMs 处显现，
    /// 随后从 fromOffsetY 滑到 0（waitMs..waitMs+slideMs）。两段用同一个故事板的关键帧，保证显现在旧页淡完那一帧。
    /// </summary>
    private Task EnterPageAsync(UIElement target, int waitMs, int slideMs, double fromOffsetY, (double X1, double Y1, double X2, double Y2) ease)
    {
        var wait = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(waitMs));
        var opacity = new DoubleAnimationUsingKeyFrames();
        opacity.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero), Value = 0 });
        opacity.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = wait, Value = 1 });
        Storyboard.SetTarget(opacity, target);
        Storyboard.SetTargetProperty(opacity, "Opacity");
        var offset = new DoubleAnimationUsingKeyFrames();
        offset.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero), Value = fromOffsetY });
        offset.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = wait, Value = fromOffsetY });
        offset.KeyFrames.Add(SplineKeyFrame(0, waitMs + slideMs, ease));
        Storyboard.SetTarget(offset, target);
        Storyboard.SetTargetProperty(offset, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");
        return RunStoryboardAsync(target, new Storyboard { Children = { opacity, offset } });
    }

    /// <summary>单段样条关键帧：没有 t=0 关键帧时从元素当前基值开始插值（与 WinUI 导航过渡的写法一致）。</summary>
    private static SplineDoubleKeyFrame SplineKeyFrame(double value, int milliseconds, (double X1, double Y1, double X2, double Y2) ease) => new()
    {
        KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(milliseconds)),
        Value = value,
        KeySpline = new KeySpline { ControlPoint1 = new Point(ease.X1, ease.Y1), ControlPoint2 = new Point(ease.X2, ease.Y2) },
    };

    /// <summary>播放一个 Storyboard 并等到它结束（播完或被 Stop 接管）；收尾时元素恢复静止态。</summary>
    private async Task RunStoryboardAsync(UIElement target, Storyboard storyboard)
    {
        var running = new Running(storyboard, new TaskCompletionSource());
        storyboard.Completed += (_, _) =>
        {
            storyboard.Stop();
            SetRest(target);
            running.Completion.TrySetResult();
        };
        try
        {
            // 动画期间保持同一个 CompositeTransform 实例：位移值写在它的 TranslateY 上
            TransformOf(target);
            _motion[target] = running;
            storyboard.Begin();
            await running.Completion.Task;
        }
        catch (Exception)
        {
            // 目标不在可视树等情况下 Begin 会失败：动效不成不影响功能，直接落到终态
            Stop(target);
        }
    }
}
