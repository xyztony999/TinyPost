using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using TinyPost.App.Shared.Display;

namespace TinyPost.WinUI.Converters;

/// <summary>bool → Visibility；ConverterParameter="Invert" 取反。</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var flag = value is bool b && b;
        if (parameter is string s && s.Equals("Invert", StringComparison.OrdinalIgnoreCase)) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        value is Visibility v && v == Visibility.Visible;
}

/// <summary>语义色调 → 设计令牌画刷；ConverterParameter = fg（默认）/ bg / border。</summary>
public sealed class ToneToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var tone = value is UiTone t ? t : UiTone.Neutral;
        var kind = parameter as string ?? "fg";
        return kind switch
        {
            "bg" => TonePalette.Background(tone),
            "border" => TonePalette.Border(tone),
            _ => TonePalette.Foreground(tone),
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
