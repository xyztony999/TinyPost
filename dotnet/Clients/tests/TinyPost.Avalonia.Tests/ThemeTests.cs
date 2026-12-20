using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using TinyPost.Avalonia;
using Xunit;
using Xunit.Abstractions;

namespace TinyPost.Avalonia.Tests;

/// <summary>
/// 主题像素回归：断言强调色和按钮状态「画出来」的颜色。
/// Fluent 主题自带的 Button.accent 类和派生画刷不读 Application.Resources 里的 SystemAccentColor 覆写，
/// 属性值是对的、像素却是系统蓝——这类问题只有读像素才守得住。
/// </summary>
public sealed class ThemeTests
{
    private static readonly PixelProbe.Rgb LightAccent = new(0x0f, 0x6b, 0x4c);
    private static readonly PixelProbe.Rgb LightAccentHover = new(0x0b, 0x56, 0x3e);
    private static readonly PixelProbe.Rgb LightAccentPressed = new(0x08, 0x3f, 0x2e);
    private static readonly PixelProbe.Rgb DarkAccent = new(0x3d, 0xa8, 0x7a);
    private static readonly PixelProbe.Rgb DarkAccentHover = new(0x55, 0xbd, 0x90);
    private static readonly PixelProbe.Rgb OnAccentLight = new(0xff, 0xff, 0xff);
    private static readonly PixelProbe.Rgb OnAccentDark = new(0x0c, 0x15, 0x12);
    private static readonly PixelProbe.Rgb LightDanger = new(0x9b, 0x2c, 0x2c);
    private static readonly PixelProbe.Rgb LightDangerHover = new(0x86, 0x24, 0x24);

    private readonly ITestOutputHelper _output;

    public ThemeTests(ITestOutputHelper output) => _output = output;

    /// <summary>按钮左侧内边距里的一条，避开字形和圆角：accent / danger 的文字从 Padding 14 开始，ghost 从 10 开始。</summary>
    private static PixelRect FillStrip(Control button, int width = 8) =>
        new(4, 8, width, Math.Max(1, (int)button.Bounds.Height - 16));

    /// <summary>整个按钮，四边各缩 3 像素避开圆角：用来统计文字像素。</summary>
    private static PixelRect Inside(Control button) =>
        new(3, 3, (int)button.Bounds.Width - 6, (int)button.Bounds.Height - 6);

    /// <summary>强调色之上的文字必须只用 on-accent 色：目标色至少有像素，相反色一个都不能有。</summary>
    private static void AssertOnAccentText(MainWindow window, Button button, PixelProbe.Rgb onAccent, string what)
    {
        var opposite = onAccent == OnAccentLight ? OnAccentDark : OnAccentLight;
        Assert.True(PixelProbe.CountNear(window, button, Inside(button), onAccent) > 0, $"{what}：没有画出 on-accent 色 {onAccent} 的文字");
        Assert.Equal(0, PixelProbe.CountNear(window, button, Inside(button), opposite));
    }

    private static Button ButtonWith(MainWindow window, string content) =>
        window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && Equals(b.Content, content));

    private static Point Center(Control control, Window window) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

    /// <summary>创建无头窗口跑用例，结束后关窗。</summary>
    private static async Task WithWindowAsync(Func<MainWindow, Task> body)
    {
        Environment.SetEnvironmentVariable("TINYPOST_REDUCED_MOTION", "0");
        var window = await MotionProbe.CreateWindowAsync();
        try
        {
            await body(window);
        }
        finally
        {
            Application.Current!.RequestedThemeVariant = ThemeVariant.Default;
            window.Close();
        }
    }

    private static void AssertColor(string what, PixelProbe.Rgb expected, PixelProbe.Rgb actual)
    {
        Assert.True(actual.Near(expected), $"{what}：期望 {expected}，实际 {actual}");
    }

    [AvaloniaFact]
    public async Task Accent_RendersBrandGreenInsteadOfSystemBlue()
    {
        await WithWindowAsync(async window =>
        {
            // 系统默认强调色（Avalonia 的 #0078D7）：曾经就是这样漏到像素上的
            var send = ButtonWith(window, "发送");
            var accent = PixelProbe.DominantColor(window, send, FillStrip(send));
            Assert.NotEqual(new PixelProbe.Rgb(0, 120, 215), accent);
            AssertColor("发送按钮底色", LightAccent, accent);
            AssertOnAccentText(window, send, OnAccentLight, "浅色主题发送按钮文字");

            // 复选框勾选后的底色同属调色板派生：取勾选框左上角，避开对勾
            var checkbox = window.GetVisualDescendants().OfType<CheckBox>().First(c => c.IsChecked == true && c.IsEffectivelyVisible);
            var box = checkbox.GetVisualDescendants().OfType<Border>().First(r => r.Name == "NormalRectangle");
            AssertColor("勾选框底色", LightAccent, PixelProbe.DominantColor(window, box, new PixelRect(2, 2, 6, 6)));
        });
    }

    [AvaloniaFact]
    public async Task Accent_FollowsTheDarkPalette()
    {
        await WithWindowAsync(async window =>
        {
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
            var send = ButtonWith(window, "发送");
            AssertColor("深色主题发送按钮底色", DarkAccent, PixelProbe.DominantColor(window, send, FillStrip(send)));
            // 深色主题强调色是浅绿：字要用深色（白字对比度只有约 3:1）
            AssertOnAccentText(window, send, OnAccentDark, "深色主题发送按钮文字");

            // 对勾同理：主题默认白勾，这里应当是深色
            var checkbox = window.GetVisualDescendants().OfType<CheckBox>().First(c => c.IsChecked == true && c.IsEffectivelyVisible);
            var box = checkbox.GetVisualDescendants().OfType<Border>().First(r => r.Name == "NormalRectangle");
            var inside = new PixelRect(2, 2, 16, 16);
            Assert.True(PixelProbe.CountNear(window, box, inside, OnAccentDark) > 0, "深色主题勾选框对勾没有画成深色");
            Assert.Equal(0, PixelProbe.CountNear(window, box, inside, OnAccentLight));

            window.MouseMove(Center(send, window));
            AssertColor("深色主题发送按钮悬停", DarkAccentHover, PixelProbe.DominantColor(window, send, FillStrip(send)));
        });
    }

    [AvaloniaFact]
    public async Task Buttons_KeepTheirBrandColorsOnHoverAndPress()
    {
        await WithWindowAsync(async window =>
        {
            var send = ButtonWith(window, "发送");
            var center = Center(send, window);
            window.MouseMove(center);
            AssertColor("发送按钮悬停", LightAccentHover, PixelProbe.DominantColor(window, send, FillStrip(send)));
            window.MouseDown(center, MouseButton.Left);
            AssertColor("发送按钮按下", LightAccentPressed, PixelProbe.DominantColor(window, send, FillStrip(send)));
            // 不在按钮上松开：松开会真的发出请求
            var away = new Point(2, 2);
            window.MouseMove(away);
            window.MouseUp(away, MouseButton.Left);
            AssertColor("发送按钮移开后", LightAccent, PixelProbe.DominantColor(window, send, FillStrip(send)));

            // danger 按钮在环境编辑器里；主题默认会把悬停态换成浅灰底
            window.ViewModel.EditActiveEnvironmentCommand.Execute(null);
            await MotionProbe.SettleAsync();
            Assert.True(window.ModalCard.IsVisible, "环境编辑器未打开");
            var delete = ButtonWith(window, "删除环境");
            // 弹窗内容可滚动，底部按钮起初在视口外（在可视树里、但没有画出来）
            delete.BringIntoView();
            AssertColor("danger 按钮底色", LightDanger, PixelProbe.DominantColor(window, delete, FillStrip(delete)));
            window.MouseMove(Center(delete, window));
            AssertColor("danger 按钮悬停", LightDangerHover, PixelProbe.DominantColor(window, delete, FillStrip(delete)));
            window.MouseMove(away);
            window.ViewModel.EnvEditor.CloseCommand.Execute(null);
        });
    }

    [AvaloniaFact]
    public async Task DisabledGhostButtons_StayTransparent()
    {
        await WithWindowAsync(async window =>
        {
            var checkedAny = false;
            // 请求卡片工具栏上启动即禁用的 ghost 按钮：主题默认给所有禁用按钮铺灰底
            foreach (var label in new[] { "保存", "另存为", "复制 cURL", "导入 cURL", "提取到变量" })
            {
                var button = ButtonWith(window, label);
                if (button.IsEffectivelyEnabled)
                {
                    _output.WriteLine($"「{label}」当前可用，跳过");
                    continue;
                }
                var own = PixelProbe.DominantColor(window, button, FillStrip(button, 5));
                var above = PixelProbe.DominantColor(window, button, new PixelRect((int)button.Bounds.Width / 2 - 2, -10, 4, 5));
                AssertColor($"禁用的「{label}」应当透明（与上方卡片底色一致）", above, own);
                checkedAny = true;
            }
            Assert.True(checkedAny, "没有找到禁用态的 ghost 按钮");
        });
    }
}
