using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using TinyPost.App.Shared.Display;

namespace TinyPost.Avalonia;

/// <summary>双端共用的语义色调 → 墨水与纸令牌颜色（Avalonia 实现；跟随系统明暗主题）。</summary>
public static class TonePalette
{
    private static readonly Dictionary<(UiTone Tone, bool Dark), (Color Fg, Color Bg, Color Border)> Map = new()
    {
        [(UiTone.Neutral, false)] = (Color.Parse("#5f6b63"), Color.Parse("#ebe6dc"), Color.Parse("#d7d0c3")),
        [(UiTone.Accent, false)] = (Color.Parse("#0f6b4c"), Color.Parse("#d8efe4"), Color.Parse("#9dceb8")),
        [(UiTone.Success, false)] = (Color.Parse("#0f6b4c"), Color.Parse("#e6f5ee"), Color.Parse("#9dceb8")),
        [(UiTone.Redirect, false)] = (Color.Parse("#1d5c9e"), Color.Parse("#e8f1fb"), Color.Parse("#b5cfe8")),
        [(UiTone.Warning, false)] = (Color.Parse("#b45309"), Color.Parse("#fff4e5"), Color.Parse("#f0d0a0")),
        [(UiTone.Danger, false)] = (Color.Parse("#9b2c2c"), Color.Parse("#fff1f1"), Color.Parse("#f0c2c2")),
        [(UiTone.Violet, false)] = (Color.Parse("#7c4dbd"), Color.Parse("#f3eefb"), Color.Parse("#d9c7f2")),

        [(UiTone.Neutral, true)] = (Color.Parse("#9aaba1"), Color.Parse("#232c27"), Color.Parse("#2e3a34")),
        [(UiTone.Accent, true)] = (Color.Parse("#3da87a"), Color.Parse("#1c3229"), Color.Parse("#2f7a58")),
        [(UiTone.Success, true)] = (Color.Parse("#3da87a"), Color.Parse("#1b3028"), Color.Parse("#2f7a58")),
        [(UiTone.Redirect, true)] = (Color.Parse("#7eb6f0"), Color.Parse("#1b2a3a"), Color.Parse("#33506e")),
        [(UiTone.Warning, true)] = (Color.Parse("#f0b429"), Color.Parse("#33290f"), Color.Parse("#6b5620")),
        [(UiTone.Danger, true)] = (Color.Parse("#f07178"), Color.Parse("#3a1f20"), Color.Parse("#6e3238")),
        [(UiTone.Violet, true)] = (Color.Parse("#c3a5f0"), Color.Parse("#2c2338"), Color.Parse("#4d3d66")),
    };

    public static bool IsDark => Application.Current?.ActualThemeVariant == ThemeVariant.Dark;

    public static IBrush Brush(UiTone tone, string kind)
    {
        var entry = Map[(tone, IsDark)];
        return new SolidColorBrush(kind switch
        {
            "bg" => entry.Bg,
            "border" => entry.Border,
            _ => entry.Fg,
        });
    }
}
