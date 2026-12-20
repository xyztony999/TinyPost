using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using TinyPost.Avalonia;
using TinyPost.App.Shared;
using TinyPost.App.Shared.ViewModels;
using Xunit;

namespace TinyPost.Avalonia.Tests;

/// <summary>
/// Linux 端动效回归：逐帧采样透明度 / 位移 / 可见性，断言三件事——元素出现那一刻即处于起始态（不闪现）、
/// 确有过渡、被打断或关闭动效后落点正确（静止态）。
/// 断言动效的用例通过 TINYPOST_REDUCED_MOTION=0 显式开启，不依赖运行机器的系统设置。
/// </summary>
public sealed class MotionTests
{
    private const string ReducedMotionOff = "0";
    private const string ReducedMotionOn = "1";

    /// <summary>创建无头窗口跑用例，结束后关窗。</summary>
    private static async Task WithWindowAsync(
        Func<MainWindow, Task> body,
        string reducedMotion = ReducedMotionOff,
        List<MotionProbe.State>? startupOverlay = null)
    {
        Environment.SetEnvironmentVariable("TINYPOST_REDUCED_MOTION", reducedMotion);
        var window = await MotionProbe.CreateWindowAsync(startupOverlay);
        try
        {
            await body(window);
        }
        finally
        {
            window.Close();
        }
    }

    private static void AssertVisibleAtRest(MotionProbe.State state, string what) =>
        Assert.True(state.IsVisible && state.AtRest, $"{what} 应可见且静止，实际 {state}");

    private static void AssertHiddenAtRest(MotionProbe.State state, string what) =>
        Assert.True(!state.IsVisible && state.AtRest, $"{what} 应隐藏且静止，实际 {state}");

    /// <summary>第 0 帧（元素出现的那一刻、尚未推渲染帧）就是起始态。</summary>
    private static void AssertStartsAt(MotionProbe.State state, double opacity, double offsetY, string what) =>
        Assert.True(state.Opacity == opacity && state.OffsetY == offsetY, $"{what} 起始态应为 o={opacity} y={offsetY}，实际 {state}");

    /// <summary>某一帧是新页滑入中的状态：已显现（完全不透明）且位移在 (0, PageSlidePx) 之间。</summary>
    private static bool IsSlidingIn(MotionProbe.State state) => state.Opacity == 1 && state.OffsetY is > 0 and < Motion.PageSlidePx;

    /// <summary>某一帧是新页候场状态：透明且停在下方 PageSlidePx 处。</summary>
    private static bool IsWaiting(MotionProbe.State state) => state.Opacity == 0 && state.OffsetY == Motion.PageSlidePx;

    [AvaloniaFact]
    public async Task StartupOverlay_FadesOutInsteadOfDisappearing()
    {
        var overlay = new List<MotionProbe.State>();
        await WithWindowAsync(window =>
        {
            Assert.True(window.ViewModel.IsInitialized);
            AssertHiddenAtRest(MotionProbe.State.From(window.StartupOverlay), "启动遮罩");
            // 淡出途中确有半透明帧
            Assert.Contains(overlay, state => state.Opacity is > 0.01 and < 0.99);
            return Task.CompletedTask;
        }, ReducedMotionOff, overlay);
    }

    [AvaloniaFact]
    public async Task Pages_FadeOutThenSlideUpLikeFrameNavigationAndSettleAtRest()
    {
        await WithWindowAsync(async window =>
        {
            var rec = await MotionProbe.PagesAsync(window);

            // 前进：工作台 → 设置（同 WinUI Frame 默认导航过渡）
            // 第 1 段：旧页原地淡出；与此同时新页在下方 PageSlidePx 处透明候场
            var start = rec.First("workspace-to-settings");
            AssertStartsAt(start.States[0], 1, 0, "旧页");
            AssertStartsAt(start.States[1], 0, Motion.PageSlidePx, "候场的新页");
            Assert.True(start.States[1].IsVisible);
            Assert.NotNull(rec.PeakMidOpacity("workspace-to-settings", 0));
            Assert.All(rec["workspace-to-settings"], sample => Assert.Equal(0, sample.States[0].OffsetY));
            Assert.All(rec["workspace-to-settings"].Where(sample => sample.States[0].Opacity is > 0.01 and < 0.99),
                sample => Assert.True(IsWaiting(sample.States[1]), $"旧页淡出时新页应在候场，实际 {sample.States[1]}"));

            // 第 2 段：旧页淡完后新页直接显现（不渐显），自下方滑到静止
            Assert.Contains(rec["workspace-to-settings"], sample => IsSlidingIn(sample.States[1]));
            Assert.All(rec["workspace-to-settings"], sample =>
                Assert.True(sample.States[1].Opacity is 0 or 1, $"新页不应渐显：{sample.States[1]}"));
            // 新页显现后旧页必须保持透明（不能复位成不透明从透明背景的页面底层透出来），直到收起
            Assert.All(rec["workspace-to-settings"].Where(sample => sample.States[1].Opacity == 1),
                sample => Assert.True(!sample.States[0].IsVisible || sample.States[0].Opacity < 0.001, $"新页显现后旧页不应仍可见：{sample.States[0]}"));

            // 子页之间切换：同样先旧页淡出、再新页自下方滑入
            var next = rec.First("settings-to-about");
            AssertStartsAt(next.States[0], 1, 0, "旧页");
            AssertStartsAt(next.States[1], 0, Motion.PageSlidePx, "候场的新页");
            Assert.NotNull(rec.PeakMidOpacity("settings-to-about", 0));
            Assert.Contains(rec["settings-to-about"], sample => IsSlidingIn(sample.States[1]));

            // 返回：关于 → 工作台
            var back = rec.First("about-to-workspace");
            AssertStartsAt(back.States[0], 1, 0, "旧页");
            AssertStartsAt(back.States[1], 0, Motion.PageSlidePx, "候场的工作台");
            Assert.NotNull(rec.PeakMidOpacity("about-to-workspace", 0));
            Assert.Contains(rec["about-to-workspace"], sample => IsSlidingIn(sample.States[1]));

            await MotionProbe.SettleAsync();
            AssertVisibleAtRest(MotionProbe.State.From(window.WorkspacePage), "工作台");
            AssertHiddenAtRest(MotionProbe.State.From(window.SettingsPage), "设置页");
            AssertHiddenAtRest(MotionProbe.State.From(window.AboutPage), "关于页");
        });
    }

    [AvaloniaFact]
    public async Task Pages_InterruptedNavigationSettlesOnTheLatestTarget()
    {
        await WithWindowAsync(async window =>
        {
            var rec = await MotionProbe.PagesInterruptedAsync(window);

            // 候场期（旧页淡出中途）直接返回：新目标（工作台）回到候场位重新进场，被打断的设置页尚未显现，不会留下残留
            var reversed = rec.First("interrupted-back");
            AssertStartsAt(reversed.States[0], 0, Motion.PageSlidePx, "被打断的设置页");
            AssertStartsAt(reversed.States[1], 0, Motion.PageSlidePx, "回到候场位的工作台");
            Assert.True(reversed.States[1].IsVisible);
            // 被打断的设置页要么还处于候场透明态，要么已收起（收尾后隐藏并回到静止值）
            Assert.All(rec["interrupted-back"], sample => Assert.True(!sample.States[0].IsVisible || sample.States[0].Opacity < 0.001, $"设置页在 {sample.ElapsedMs}ms 应保持透明，实际 {sample.States[0]}"));
            Assert.Contains(rec["interrupted-back"], sample => IsSlidingIn(sample.States[1]));
            Assert.All(rec["interrupted-back"], sample => Assert.True(sample.States[1].Opacity is 0 or 1, $"工作台不应渐显：{sample.States[1]}"));
            // 14 帧（560ms）录制结束时本次重进场的过渡已落定：工作台复位到静止态，设置页收起
            AssertVisibleAtRest(rec.Last("interrupted-back").States[1], "打断后落定的工作台");
            AssertHiddenAtRest(rec.Last("interrupted-back").States[0], "打断后的设置页");

            // 同一轮调度里连跳三次：只有最后一跳的目的页可见，第 3 页不能停在「透明但仍可命中」的状态
            await MotionProbe.SettleAsync();
            Assert.Equal(AppPage.Settings, window.ViewModel.CurrentPage);
            AssertHiddenAtRest(MotionProbe.State.From(window.WorkspacePage), "工作台");
            AssertVisibleAtRest(MotionProbe.State.From(window.SettingsPage), "设置页");
            AssertHiddenAtRest(MotionProbe.State.From(window.AboutPage), "关于页");
        });
    }

    [AvaloniaFact]
    public async Task Toast_RisesInAndFadesOut()
    {
        await WithWindowAsync(async window =>
        {
            var rec = await MotionProbe.ToastAsync(window);

            AssertStartsAt(rec.First("toast-in").States[0], 0, Motion.ToastSlidePx, "提示条");
            Assert.True(rec.First("toast-in").States[0].IsVisible);
            Assert.NotNull(rec.PeakMidOpacity("toast-in", 0));
            Assert.True(rec.Last("toast-in").States[0].Opacity > 0.999);

            Assert.NotNull(rec.PeakMidOpacity("toast-out", 0));
            AssertHiddenAtRest(rec.Last("toast-out").States[0], "提示条");
        });
    }

    [AvaloniaFact]
    public async Task Modal_BackdropFadesInAndCardRisesWithoutFlash()
    {
        await WithWindowAsync(async window =>
        {
            var rec = await MotionProbe.ModalAsync(window);

            var first = rec.First("modal-in");
            AssertStartsAt(first.States[0], 0, 0, "弹层遮罩");
            AssertStartsAt(first.States[1], 0, Motion.DialogSlidePx, "弹层卡片");
            Assert.NotNull(rec.PeakMidOpacity("modal-in", 0));
            Assert.NotNull(rec.PeakMidOpacity("modal-in", 1));
            Assert.True(rec["modal-in"].All(sample => sample.States[0].IsVisible));

            // 关闭：遮罩从全显接着淡出（不先闪一下），卡片随遮罩一同淡出；结束后收起、回到静止态，点击穿透也恢复
            AssertStartsAt(rec.First("modal-close").States[0], 1, 0, "关闭时的弹层遮罩");
            Assert.NotNull(rec.PeakMidOpacity("modal-close", 0));
            AssertHiddenAtRest(rec.Last("modal-close").States[0], "关闭后的弹层遮罩");
            Assert.True(rec.Last("modal-close").States[1].AtRest);
            Assert.True(window.ModalBackdrop.IsHitTestVisible, "关闭后遮罩应恢复命中测试");
        });
    }

    [AvaloniaFact]
    public async Task Modal_ReopenedWhileFadingOutRisesFromMidOpacity()
    {
        await WithWindowAsync(async window =>
        {
            var backdrop = window.ModalBackdrop;
            window.ViewModel.EditActiveEnvironmentCommand.Execute(null);
            await MotionProbe.SettleAsync();

            // 淡出途中重新打开：从当时的半透明值回升，不闪到全显或全隐，落点是可见的静止态
            window.ViewModel.EnvEditor.CloseCommand.Execute(null);
            await Task.Delay(40);
            MotionProbe.Tick();
            var mid = MotionProbe.State.From(backdrop);
            Assert.True(mid.IsVisible && mid.Opacity is > 0.01 and < 0.99, $"淡出途中应为半透明，实际 {mid}");
            window.ViewModel.EditActiveEnvironmentCommand.Execute(null);
            Assert.Equal(mid.Opacity, MotionProbe.State.From(backdrop).Opacity);
            await MotionProbe.SettleAsync();
            AssertVisibleAtRest(MotionProbe.State.From(backdrop), "重新打开后的弹层遮罩");
            Assert.True(backdrop.IsHitTestVisible, "重新打开后遮罩应恢复命中测试");

            // 进入动画没播完就关闭：同样从当前值接着淡出
            window.ViewModel.EnvEditor.CloseCommand.Execute(null);
            await Task.Delay(40);
            MotionProbe.Tick();
            var closing = MotionProbe.State.From(backdrop);
            Assert.True(closing.IsVisible && closing.Opacity is > 0.01 and < 0.99, $"关闭途中应为半透明，实际 {closing}");
            await MotionProbe.SettleAsync();
            AssertHiddenAtRest(MotionProbe.State.From(backdrop), "再次关闭后的弹层遮罩");
        });
    }

    [AvaloniaFact]
    public async Task Banner_DropsInWhenInsecureIsEnabled()
    {
        await WithWindowAsync(async window =>
        {
            var rec = await MotionProbe.BannerAsync(window);

            AssertStartsAt(rec.First("banner-in").States[0], 0, -Motion.BannerSlidePx, "insecure 警示条");
            Assert.NotNull(rec.PeakMidOpacity("banner-in", 0));
            Assert.True(rec["banner-in"].All(sample => sample.States[0].IsVisible));

            // 关闭即时完成
            AssertHiddenAtRest(rec.Last("banner-out").States[0], "关闭后的警示条");
        });
    }

    [AvaloniaFact]
    public async Task ResponseAndTabs_ContentFadesIn()
    {
        await WithWindowAsync(async window =>
        {
            var response = await MotionProbe.ResponseAsync(window);
            AssertStartsAt(response.First("response-in").States[0], 0, Motion.ItemSlidePx, "响应内容");
            Assert.NotNull(response.PeakMidOpacity("response-in", 0));
            await MotionProbe.SettleAsync();
            AssertVisibleAtRest(MotionProbe.State.From(window.ResponseContent), "响应内容");

            var tabContent = MotionProbe.NextEditorTabContent(window);
            var tabs = await MotionProbe.TabsAsync(window);
            AssertStartsAt(tabs.First("tab-switch").States[0], 0, Motion.ItemSlidePx, "标签页内容");
            Assert.NotNull(tabs.PeakMidOpacity("tab-switch", 0));
            await MotionProbe.SettleAsync();
            AssertVisibleAtRest(MotionProbe.State.From(tabContent), "标签页内容");
        });
    }

    [AvaloniaFact]
    public async Task ReducedMotion_SkipsEveryTransition()
    {
        await WithWindowAsync(async window =>
        {
            await Task.CompletedTask;
            Assert.DoesNotContain("motion", window.Classes);

            var rec = await MotionProbe.ReducedMotionAsync(window);

            var pages = rec.First("pages");
            AssertHiddenAtRest(pages.States[0], "减少动态效果下的工作台");
            AssertVisibleAtRest(pages.States[1], "减少动态效果下的设置页");
            AssertVisibleAtRest(rec.First("toast-in").States[0], "提示条");
            AssertVisibleAtRest(rec.First("modal-in").States[0], "弹层遮罩");
            AssertVisibleAtRest(rec.First("modal-in").States[1], "弹层卡片");
            AssertVisibleAtRest(rec.First("banner-in").States[0], "警示条");
        }, ReducedMotionOn);
    }

    [AvaloniaFact]
    public async Task ReducedMotion_TogglingMidFlightLandsOnTheTargetState()
    {
        await WithWindowAsync(async window =>
        {
            window.ViewModel.OpenSettingsCommand.Execute(null);
            // 轮询到旧页明显在半透明途中（不靠固定延时），此时新页还在下方候场（透明）
            var deadline = DateTime.UtcNow.AddSeconds(3);
            while (window.WorkspacePage.Opacity > 0.9 && DateTime.UtcNow < deadline)
            {
                await Task.Delay(3);
                MotionProbe.Tick();
            }
            MotionProbe.Tick();
            Assert.InRange(window.WorkspacePage.Opacity, 0.01, 0.99);
            Assert.Equal(0, window.SettingsPage.Opacity);

            // 动画途中系统关闭动效：进行中的动画被打断，页面直接落到终态
            Motion.SetReducedMotion(true);
            await MotionProbe.SettleAsync();
            Assert.DoesNotContain("motion", window.Classes);
            AssertHiddenAtRest(MotionProbe.State.From(window.WorkspacePage), "工作台");
            AssertVisibleAtRest(MotionProbe.State.From(window.SettingsPage), "设置页");
        });
    }

    [AvaloniaFact]
    public void StyleAnimations_UseTheSharedMotionTokensAndSitUnderTheMotionClass()
    {
        var motionStyles = Application.Current!.Styles
            .OfType<Style>()
            .Where(style => style.Animations.Count > 0)
            .ToList();

        // 样式动画只在元素挂载时触发，仅用于列表项 / 运行步骤
        Assert.Equal(3, motionStyles.Count);
        foreach (var style in motionStyles)
        {
            Assert.Equal(TimeSpan.FromMilliseconds(Motion.ItemInMs), style.Animations.OfType<Animation>().Single().Duration);
            // 必须挂在 motion 类下，否则系统「减少动态效果」时关不掉
            Assert.StartsWith("Window.motion ", style.Selector?.ToString(), StringComparison.Ordinal);
            Assert.EndsWith(".riseIn", style.Selector?.ToString(), StringComparison.Ordinal);
        }
    }
}
