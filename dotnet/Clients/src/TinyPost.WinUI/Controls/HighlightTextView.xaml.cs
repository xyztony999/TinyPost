using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;
using Windows.UI;

namespace TinyPost.WinUI.Controls;

/// <summary>带搜索命中高亮的只读文本（使用 Core 的 TextSearch.FindSpans 计算命中区间）。</summary>
public sealed partial class HighlightTextView : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(HighlightTextView), new PropertyMetadata("", OnChanged));

    public static readonly DependencyProperty QueryProperty = DependencyProperty.Register(
        nameof(Query), typeof(string), typeof(HighlightTextView), new PropertyMetadata("", OnChanged));

    public static readonly DependencyProperty CurrentIndexProperty = DependencyProperty.Register(
        nameof(CurrentIndex), typeof(int), typeof(HighlightTextView), new PropertyMetadata(-1, OnChanged));

    public HighlightTextView()
    {
        InitializeComponent();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value ?? "");
    }

    public string Query
    {
        get => (string)GetValue(QueryProperty);
        set => SetValue(QueryProperty, value ?? "");
    }

    public int CurrentIndex
    {
        get => (int)GetValue(CurrentIndexProperty);
        set => SetValue(CurrentIndexProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((HighlightTextView)d).Render();

    private void Render()
    {
        var text = Text ?? "";
        Inner.Text = text;
        Inner.TextHighlighters.Clear();
        var query = Query ?? "";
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

        var dark = ThemeState.IsDark;
        var match = new TextHighlighter
        {
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                dark ? Color.FromArgb(255, 0x2f, 0x7a, 0x58) : Color.FromArgb(255, 0xd8, 0xef, 0xe4)),
        };
        var current = new TextHighlighter
        {
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                dark ? Color.FromArgb(255, 0x3d, 0xa8, 0x7a) : Color.FromArgb(255, 0x0f, 0x6b, 0x4c)),
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Color.FromArgb(255, 0xff, 0xff, 0xff)),
        };

        var currentIndex = CurrentIndex;
        for (var i = 0; i < spans.Count; i++)
        {
            var span = spans[i];
            var length = span.To - span.From;
            if (length <= 0) continue;
            var range = new TextRange { StartIndex = span.From, Length = length };
            if (i == currentIndex)
            {
                current.Ranges.Add(range);
            }
            else
            {
                match.Ranges.Add(range);
            }
        }
        if (match.Ranges.Count > 0) Inner.TextHighlighters.Add(match);
        if (current.Ranges.Count > 0) Inner.TextHighlighters.Add(current);
    }
}
