using Microsoft.UI.Xaml.Media;
using TinyPost.App.Shared.Display;
using Windows.UI;

namespace TinyPost.WinUI;

/// <summary>当前系统明暗状态（由窗体按系统主题更新；供语义色转换器取色）。</summary>
public static class ThemeState
{
    public static bool IsDark { get; set; }
}

/// <summary>双端共用的语义色调 → 墨水与纸令牌颜色（WinUI 实现）。</summary>
public static class TonePalette
{
    private static readonly Dictionary<(UiTone Tone, bool Dark), (Color Fg, Color Bg, Color Border)> Map = new()
    {
        [(UiTone.Neutral, false)] = (Color.FromArgb(255, 0x5f, 0x6b, 0x63), Color.FromArgb(255, 0xeb, 0xe6, 0xdc), Color.FromArgb(255, 0xd7, 0xd0, 0xc3)),
        [(UiTone.Accent, false)] = (Color.FromArgb(255, 0x0f, 0x6b, 0x4c), Color.FromArgb(255, 0xd8, 0xef, 0xe4), Color.FromArgb(255, 0x9d, 0xce, 0xb8)),
        [(UiTone.Success, false)] = (Color.FromArgb(255, 0x0f, 0x6b, 0x4c), Color.FromArgb(255, 0xe6, 0xf5, 0xee), Color.FromArgb(255, 0x9d, 0xce, 0xb8)),
        [(UiTone.Redirect, false)] = (Color.FromArgb(255, 0x1d, 0x5c, 0x9e), Color.FromArgb(255, 0xe8, 0xf1, 0xfb), Color.FromArgb(255, 0xb5, 0xcf, 0xe8)),
        [(UiTone.Warning, false)] = (Color.FromArgb(255, 0xb4, 0x53, 0x09), Color.FromArgb(255, 0xff, 0xf4, 0xe5), Color.FromArgb(255, 0xf0, 0xd0, 0xa0)),
        [(UiTone.Danger, false)] = (Color.FromArgb(255, 0x9b, 0x2c, 0x2c), Color.FromArgb(255, 0xff, 0xf1, 0xf1), Color.FromArgb(255, 0xf0, 0xc2, 0xc2)),
        [(UiTone.Violet, false)] = (Color.FromArgb(255, 0x7c, 0x4d, 0xbd), Color.FromArgb(255, 0xf3, 0xee, 0xfb), Color.FromArgb(255, 0xd9, 0xc7, 0xf2)),

        [(UiTone.Neutral, true)] = (Color.FromArgb(255, 0x9a, 0xab, 0xa1), Color.FromArgb(255, 0x23, 0x2c, 0x27), Color.FromArgb(255, 0x2e, 0x3a, 0x34)),
        [(UiTone.Accent, true)] = (Color.FromArgb(255, 0x3d, 0xa8, 0x7a), Color.FromArgb(255, 0x1c, 0x32, 0x29), Color.FromArgb(255, 0x2f, 0x7a, 0x58)),
        [(UiTone.Success, true)] = (Color.FromArgb(255, 0x3d, 0xa8, 0x7a), Color.FromArgb(255, 0x1b, 0x30, 0x28), Color.FromArgb(255, 0x2f, 0x7a, 0x58)),
        [(UiTone.Redirect, true)] = (Color.FromArgb(255, 0x7e, 0xb6, 0xf0), Color.FromArgb(255, 0x1b, 0x2a, 0x3a), Color.FromArgb(255, 0x33, 0x50, 0x6e)),
        [(UiTone.Warning, true)] = (Color.FromArgb(255, 0xf0, 0xb4, 0x29), Color.FromArgb(255, 0x33, 0x29, 0x0f), Color.FromArgb(255, 0x6b, 0x56, 0x20)),
        [(UiTone.Danger, true)] = (Color.FromArgb(255, 0xf0, 0x71, 0x78), Color.FromArgb(255, 0x3a, 0x1f, 0x20), Color.FromArgb(255, 0x6e, 0x32, 0x38)),
        [(UiTone.Violet, true)] = (Color.FromArgb(255, 0xc3, 0xa5, 0xf0), Color.FromArgb(255, 0x2c, 0x23, 0x38), Color.FromArgb(255, 0x4d, 0x3d, 0x66)),
    };

    public static Color ForegroundColor(UiTone tone) => Map[(tone, ThemeState.IsDark)].Fg;

    public static Color BackgroundColor(UiTone tone) => Map[(tone, ThemeState.IsDark)].Bg;

    public static Color BorderColor(UiTone tone) => Map[(tone, ThemeState.IsDark)].Border;

    public static SolidColorBrush Foreground(UiTone tone) => new(ForegroundColor(tone));

    public static SolidColorBrush Background(UiTone tone) => new(BackgroundColor(tone));

    public static SolidColorBrush Border(UiTone tone) => new(BorderColor(tone));
}
