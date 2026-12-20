using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using TinyPost.Avalonia;

namespace TinyPost.Avalonia.Tests;

/// <summary>
/// 像素探针：读元素「真实画出来」的颜色。无头窗口用 Skia 软件渲染，结果不依赖显卡和运行机器。
/// 主题层的问题会表现为属性值是对的、像素却是错的，强调色和按钮状态的用例因此断言在像素上。
/// </summary>
public static class PixelProbe
{
    public readonly record struct Rgb(byte R, byte G, byte B)
    {
        public override string ToString() => $"#{R:x2}{G:x2}{B:x2}";

        /// <summary>每通道差值都不超过 tolerance；文字抗锯齿和圆角边缘会带来 1~2 级抖动。</summary>
        public bool Near(Rgb other, int tolerance = 2) =>
            Math.Abs(R - other.R) <= tolerance && Math.Abs(G - other.G) <= tolerance && Math.Abs(B - other.B) <= tolerance;

        public static Rgb From(Color color) => new(color.R, color.G, color.B);
    }

    /// <summary>元素内指定区域（相对元素左上角，逻辑像素，可以为负）里出现最多的颜色。</summary>
    public static Rgb DominantColor(MainWindow window, Control control, PixelRect region) =>
        Pixels(window, control, region).GroupBy(color => color)
            .OrderByDescending(group => group.Count()).Select(group => group.Key).FirstOrDefault();

    /// <summary>元素内指定区域里落在目标色容差范围内的像素数：用来确认文字 / 对勾确实画成了这个颜色。</summary>
    public static int CountNear(MainWindow window, Control control, PixelRect region, Rgb target, int tolerance = 8) =>
        Pixels(window, control, region).Count(color => color.Near(target, tolerance));

    private static IEnumerable<Rgb> Pixels(MainWindow window, Control control, PixelRect region)
    {
        MotionProbe.Tick();
        var origin = control.TranslatePoint(new Point(0, 0), window)
            ?? throw new InvalidOperationException($"「{control.GetType().Name}」不在窗口的可视树里");
        using var bitmap = window.CaptureRenderedFrame()
            ?? throw new InvalidOperationException("无头平台没有真实渲染：测试宿主需要 UseHeadlessDrawing=false + UseSkia()");
        using var frame = bitmap.Lock();

        var scale = window.RenderScaling;
        var bgra = bitmap.Format == PixelFormat.Bgra8888;
        for (var y = 0; y < region.Height; y++)
        {
            for (var x = 0; x < region.Width; x++)
            {
                var px = (int)Math.Floor((origin.X + region.X + x + 0.5) * scale);
                var py = (int)Math.Floor((origin.Y + region.Y + y + 0.5) * scale);
                var offset = new IntPtr(frame.Address.ToInt64() + py * frame.RowBytes + px * 4);
                var pixel = new byte[4];
                Marshal.Copy(offset, pixel, 0, 4);
                // 帧缓冲按格式排列通道；预乘 alpha 对不透明像素没有影响
                yield return bgra ? new Rgb(pixel[2], pixel[1], pixel[0]) : new Rgb(pixel[0], pixel[1], pixel[2]);
            }
        }
    }
}
