using System.Globalization;
using Avalonia.Data.Converters;
using TinyPost.App.Shared.Display;

namespace TinyPost.Avalonia.Converters;

/// <summary>语义色调 → 设计令牌画刷；ConverterParameter = fg（默认）/ bg / border。</summary>
public sealed class ToneToBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var tone = value is UiTone t ? t : UiTone.Neutral;
        return TonePalette.Brush(tone, parameter as string ?? "fg");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
