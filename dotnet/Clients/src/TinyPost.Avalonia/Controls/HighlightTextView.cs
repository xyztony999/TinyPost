using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.Avalonia.Controls;

/// <summary>带搜索命中高亮的只读文本（使用 Core 的 TextSearch.FindSpans 计算命中区间）。</summary>
public sealed class HighlightTextView : UserControl
{
    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<HighlightTextView, string>(nameof(Text), "");

    public static readonly StyledProperty<string> QueryProperty =
        AvaloniaProperty.Register<HighlightTextView, string>(nameof(Query), "");

    public static readonly StyledProperty<int> CurrentIndexProperty =
        AvaloniaProperty.Register<HighlightTextView, int>(nameof(CurrentIndex), -1);

    private readonly SelectableTextBlock _inner;

    static HighlightTextView()
    {
        TextProperty.Changed.AddClassHandler<HighlightTextView>((control, _) => control.Render());
        QueryProperty.Changed.AddClassHandler<HighlightTextView>((control, _) => control.Render());
        CurrentIndexProperty.Changed.AddClassHandler<HighlightTextView>((control, _) => control.Render());
    }

    public HighlightTextView()
    {
        _inner = new SelectableTextBlock
        {
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Content = _inner;
    }

    public string Text
    {
        get => GetValue(TextProperty) ?? "";
        set => SetValue(TextProperty, value ?? "");
    }

    public string Query
    {
        get => GetValue(QueryProperty) ?? "";
        set => SetValue(QueryProperty, value ?? "");
    }

    public int CurrentIndex
    {
        get => GetValue(CurrentIndexProperty);
        set => SetValue(CurrentIndexProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FontFamilyProperty && change.NewValue is FontFamily family)
        {
            _inner.FontFamily = family;
        }
        else if (change.Property == FontSizeProperty)
        {
            _inner.FontSize = FontSize;
        }
        else if (change.Property == ForegroundProperty && change.NewValue is IBrush brush)
        {
            _inner.Foreground = brush;
        }
    }

    private void Render()
    {
        var text = Text ?? "";
        var query = Query ?? "";
        _inner.Text = text;
        if (text.Length == 0 || query.Length == 0) return;

        IReadOnlyList<TextSpan> spans;
        try
        {
            spans = TextSearch.FindSpans(text, query);
        }
        catch
        {
            return;
        }
        if (spans.Count == 0) return;

        var dark = ThemePalette.IsDark();
        var matchBackground = new SolidColorBrush(dark ? Color.Parse("#2f7a58") : Color.Parse("#d8efe4"));
        var currentBackground = new SolidColorBrush(dark ? Color.Parse("#3da87a") : Color.Parse("#0f6b4c"));
        var currentForeground = new SolidColorBrush(Colors.White);

        _inner.Text = null;
        var inlines = new InlineCollection();
        var position = 0;
        var currentIndex = CurrentIndex;
        for (var i = 0; i < spans.Count; i++)
        {
            var span = spans[i];
            if (span.From < position || span.To > text.Length || span.To <= span.From) continue;
            if (span.From > position)
            {
                inlines.Add(new Run(text[position..span.From]));
            }
            var run = new Run(text[span.From..span.To]);
            if (i == currentIndex)
            {
                run.Background = currentBackground;
                run.Foreground = currentForeground;
            }
            else
            {
                run.Background = matchBackground;
            }
            inlines.Add(run);
            position = span.To;
        }
        if (position < text.Length)
        {
            inlines.Add(new Run(text[position..]));
        }
        _inner.Inlines = inlines;
    }
}

internal static class ThemePalette
{
    public static bool IsDark() => TonePalette.IsDark;
}
